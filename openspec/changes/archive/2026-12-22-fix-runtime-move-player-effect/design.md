# 设计：补齐旧 backlog 中仍成立的移动任务、玩家名与特效模型缺陷

## Context

当前 `CastRequestSystem` 的超距分支写入新的 `MoveCommand` 与 `MoveContinuation(CastAbility)`，没有读取旧的 `MoveContinuation`；`MoveToTaskSystem` 只在收到 matching `MoveOutcome` 时写终态，因此待决的 `ExecuteTask` 会被覆盖后永久等待。`UnitHelper.MoveToTask` 也不清除旧的 `MoveTaskState`。

`PlayerNativeSyncSystem` 对每个 `PlayerNative` 顺序执行名称、颜色、联盟同步并最后清除 `PlayerDirty`；`PlayerHelper.SetName` 没有 null 参数检查，导致 null 进入原生 `JassApi.SetPlayerName` 抛异常，dirty 永不清除，并中断同轮后续玩家。`EffectNativeSystem` 的阶段 2 创建原生特效前没有检查 `EffectBase.model`，null 触发 `War3.CallNative` 的 null 字符串拒绝；阶段 3 及 `_toDelete` 不会执行，该实体在下一轮继续重试并阻断同轮后续特效。

## Goals / Non-Goals

**Goals:**

- 用最小的状态写入结束被施法移动覆盖的待决移动任务；新任务开始前清除旧 `MoveTaskState`。
- 在玩家名称和特效模型入口拒绝无效输入；同时让原生同步系统对已持久化或直接构造的无效实体不抛出循环异常。
- 保持现有 Move/ Cast token 规则、Effect 零句柄回收规则和 Player 同步的其余字段不变。

**Non-Goals:**

- 不调整移动任务的排队/取消策略，不允许两个 `MoveToTask` 同时挂在一个单位上。
- 不修改 `MoveSystem` 的 `Overridden` 结果 token 规则、施法/移动的常规流程。
- 不为玩家名称、特效模型增加新的业务默认值（不把 null 自动转为空串）。
- 不触及文本 `.mdl`、构建/CLI、Source Generator 或其他 backlog 条目。

## Decisions

### 1. F1：引入 `UnitHelper.CancelPendingMoveTask`

在 `UnitHelper` 增加内部入口：若单位存在 `MoveContinuation` 且 `kind == ExecuteTask`，写 `MoveTaskState { completed = false, cancelled = true }`。`CastRequestSystem` 在超距分支写入新的 `MoveCommand`/`MoveContinuation` 前调用它；随后原有的 `CastState`、`MoveCommand`、`MoveContinuation(CastAbility)` 写入顺序不变。

不把旧 token 的 `MoveOutcome` 写进新移动状态；`MoveSystem`/`MoveToTaskSystem` 既有的 token 过滤继续处理旧结果。

### 2. F4：新 `MoveToTask` 前显式清除旧状态

`UnitHelper.MoveToTask` 在写入新 `MoveCommand` 与 `MoveContinuation` 前执行 `unit.RemoveComponent<MoveTaskState>()`。只删终态标记，不触碰当前要写入的两件移动组件。

### 3. F2：入口校验 + 原生同步防御

- `PlayerHelper.SetName` 开头使用 `ArgumentNullException.ThrowIfNull(name)`；失败时不改 `PlayerNative`、`_players` 镜像，也不写 `PlayerDirty`。
- `PlayerNativeSyncSystem` 在 Name dirty 分支检查 `player.name is not null` 才调用 `JassApi.SetPlayerName`；为 null 时输出一次警告/直接跳过，但仍继续同步 Color/Alliance，并在循环末尾清除 `PlayerDirty`。这保证直接构造的畸形组件也不会破坏其他玩家同步。

### 4. F3：特效模型入口校验 + 原生零句柄回收

- `EffectHelper.CreatePosition/CreateAttached` 开头 `ArgumentException.ThrowIfNullOrEmpty(model)`；不创建无模型实体。
- `EffectNativeSystem.CreateNativeEffect` 在调用任何 `AddSpecialEffect*` 前检查 `string.IsNullOrEmpty(effect.model)` 并返回 `new JEffect()`（零句柄）；既有 `handle.Handle == 0` 分支将其加入 `_toDelete`，本轮或阶段末删除，不进入 `EffectNative`，不影响同轮的其它特效。
- 现有 `""` 模型路径与零句柄回收契约保持，null/空白都在进入 `War3.CallNative` 前处理。

### 5. 验证设计

- 新增独立运行时回归文件，覆盖 F1/F4 的 MoveOutcome/MoveTaskState 状态和 F2/F3 的无效输入不再导致原生调用异常/反复重试；避免把旧 backlog 结论只停留在静态说明。
- 复跑 SDK 全量回归；不启动 War3（本批是可由 ECS/SDK 回归证明的状态和入口校验问题）。
- 评估所有修改仅涉及 `War3Frame` 单项目，但跨移动/施法、玩家同步、特效原生边界，按 `full / R2` 记录验证。

## Risks / Trade-offs

- F1 写 `MoveTaskState.cancelled=true` 会影响同时存在 pending MoveToTask 的超距施法；这是安全的新终止信号，调用方应把它视为任务未完成。
- F2 对 `SetName(null)` 改为抛 `ArgumentNullException` 是行为收紧；如果第三方依赖旧的“允许 null 写入再失败”行为，需要调用方修正。
- F3 无效模型直接从世界回收而不持续重试；若未来模型异步补全，不适合用这种实体表示（当前没有该能力）。
- 只补齐静态复核确认的部分，不把旧 backlog 其他 P3 未确认项混入本变更。
