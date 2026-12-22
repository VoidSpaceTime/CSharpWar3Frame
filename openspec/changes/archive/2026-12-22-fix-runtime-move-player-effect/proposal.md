# 提案：补齐旧 backlog 中仍成立的移动任务、玩家名与特效模型缺陷

## 状态

- 状态：已实施并通过验证（2026-12-22 用户批准）
- 等级：`full`
- 复盘强度：`R2 Targeted`
- 提案日期：2026-12-21
- 实施门禁：用户明确批准前不修改实现代码

## Why

只读复核 `openspec/changes/framework-design-decisions/backlog.md` 的 2026-11-01 条目后，大部分旧 P2 已由后续归档变更修复，但仍有以下会真实挂起流程或造成每 tick 抛异常、阻断同批同步的残留：

- **F1 走位施法覆盖待决移动任务**：`CastRequestSystem` 在超距分支直接写入新的 `MoveCommand`/`MoveContinuation`，不结束已有的 `ExecuteTask` 后续；旧的 `MoveToTask` 永远等不到 `MoveTaskState` 终态。
- **F2 玩家名称可以为 null**：`PlayerHelper.SetName` 不拒绝 null，`PlayerNativeSyncSystem` 调 `JassApi.SetPlayerName` 抛 `ArgumentException` 后不会清除 `PlayerDirty`，每个 sync tick 重抛并中断其余玩家同步。
- **F3 无效特效模型**：`EffectHelper.CreatePosition/CreateAttached` 接受 null；`EffectNativeSystem.CreateNativeEffect` 将 null 传给 `JassApi.AddSpecialEffect*` 并抛异常，特效实体保留但没有 `EffectNative`，每个 0.02 秒重试并阻断该轮其余特效同步。
- **F4 旧移动任务状态残留**：已完成/取消的 `MoveTaskState` 不会在新一次 `MoveToTask` 开始时清除，新任务完成前消费者会读到旧终态。

## What Changes

1. `CastingSystem` 在超距施法写入新移动命令前调用 `UnitHelper` 取消已有的 `MoveContinuationKind.ExecuteTask`，写 `MoveTaskState { completed = false, cancelled = true }`。
2. `UnitHelper.MoveToTask` 开始新任务时移除旧 `MoveTaskState`，并保持既有 `MoveCommand`/`MoveContinuation` 写入。
3. `PlayerHelper.SetName` 拒绝 null 名称，不写入 ECS、不改镜像、不打 dirty；`PlayerNativeSyncSystem` 对已经存在的 null 名称跳过原生调用但继续清除 dirty 并同步其余字段/玩家。
4. `EffectHelper.CreatePosition/CreateAttached` 拒绝 null/空白模型；`EffectNativeSystem` 对缺失/空模型按零句柄走既有 `_toDelete` 回收路径，不调用原生、不阻断同批特效。
5. 增加运行时回归覆盖四条路径，并复跑 SDK 全量回归和 OpenSpec 校验。

## Capabilities

### New Capabilities

无。

### Modified Capabilities

- `cast-move-workflow`：走位施法覆盖待决 `MoveToTask` 时必须结束旧任务状态，不留下永久等待。
- `runtime-execution`：玩家名称入口与原生同步拒绝 null；特效模型入口与原生系统安全处理 invalid model；新移动任务清除旧 `MoveTaskState`。

## Impact

- `War3Frame/`：修改 `Src/Systems/Ability/CastingSystem.cs`、`Src/Systems/Unit/MoveSystem.cs`、`Src/Helpers/UnitHelper.cs`、`Src/Helpers/PlayerHelper.cs`、`Src/Systems/Native/PlayerNativeSystem.cs`、`Src/Helpers/EffectHelper.cs`、`Src/Systems/Native/EffectNativeSystem.cs`，行为均在现有分层内收口。
- `War3Frame.Generator/`：不受影响；无新系统/组件/生成输出变化。
- `FrameBuild/`：不受影响；不触及构建、打包、资源转换或 CLI 发布。
- `CSharpWar3Frame/`：不受影响；无参数或配置变化。
- `Projects/`：在 `Projects/Regression` 增加运行时回归，不修改 demo/test 资源或地图。
- `FastMDX/` / `ModelFormat/`：不受影响；不实现文本 `.mdl` 支持。

## 验收标准

1. 真实 ECS 回归：待决 `MoveToTask` 被超距 `CastRequest` 覆盖后得到 `MoveTaskState.cancelled == true`，且新 `CastState`/移动命令保留。
2. 新 `MoveToTask` 开始时不存在上一个任务的旧 `MoveTaskState`；完成任务后状态正常变为 `completed`。
3. `PlayerHelper.SetName(ref player, null!)` 抛 `ArgumentNullException` 且不产生 `PlayerDirty`/不改写 name；`PlayerNativeSyncSystem` 遇到 null 名称实体不抛异常、清除该玩家 dirty 并继续处理其他玩家。
4. `EffectHelper.CreatePosition/CreateAttached` 对 null/空白模型抛 `ArgumentException`；`EffectNativeSystem` 遇到 null/空模型不抛异常并删除该特效实体，处理其他有效/无效实体互不影响。
5. `dotnet build Projects/Regression/Regression.csproj -c Release`、全量 SDK 回归、`openspec validate fix-runtime-move-player-effect --strict` 通过。

## 风险与回滚

- F1 选择“超距新施法覆盖待决任务时取消旧任务”的语义；不会改变移动任务自身到达/替换既有 token 行为。
- F2 拒绝 null 是公共 helper 的输入契约收紧；调用方应传有效字符串，空字符串是否允许留给 War3 原生能力。
- F3 优先保持 `EffectNativeSystem` 对无效实体的回收语义，不把无效模型当作可重试状态；不改变 `""` 原先零句柄回收路径。
- F4 只清除 `MoveTaskState`，不清除正在使用的 `MoveCommand`/`MoveContinuation`，避免影响新任务发起。
- 若回归发现合法调用方依赖 null 名称或 null 模型，可回退对应单个入口校验，其他三项独立成立。


