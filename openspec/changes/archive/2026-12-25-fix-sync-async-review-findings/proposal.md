# 提案：修复同步/异步复盘确认的边界、初始化与 UI 批次问题

## 元信息

- **Change ID**：`fix-sync-async-review-findings`
- **提案等级**：`full`
- **复盘强度**：计划 `R2 Targeted`
- **状态**：已实施 / 已验证（2026-12-25）
- **创建**：2026-12-25

## Why

Sync/Async 双上下文落地后，GPT 复盘确认了若干仍可绕过边界或导致状态错乱的问题：

1. Async 上下文仍可经 `Game.Root`、`TimedSystemRoot.Update`、`SyncHelper.Store`/`Dispatch*`/`TryDecodeEntity`、`UISyncBridge.Flush` 直接触及同步状态。
2. `War3Init` 在可能抛异常的初始化前就置 `_war3Initialized=true`；失败后重试被误判为重复初始化，且同步/异步计时器分开启动，第二个失败时没有成对回滚。
3. `UIInput.Pump` 批次中回调销毁根或抛异常后会继续访问失效根或中断同批后续输入；松开回调异常时指针捕获可能残留；同批积压点击共用派发时间会误判双击。
4. 同步发送限流时间戳在队列清空时被删除，重新入队可绕过 0.07 秒限流；`SyncFlushSystem` 使用默认 interval 而非每个 Sync tick 执行。
5. `SyncHelper` 用 handler 表推断原生订阅状态，注销后重注册会重复调用原生同步订阅；`TryRegisterNative` 只看接口存在而非真实订阅成功。
6. 窗口 resize 仅标记默认根，其他 `UIContext` 根不会重算。
7. `Alpha`、`UIText.Text`、`UITextArea.Text` 的 setter 立即调用原生 Frame 接口，没有等待下一次异步 tick 投影。

## What Changes

1. 收紧 Async 守卫：`Game.Root`、`TimedSystemRoot.Update`、`SyncHelper.Store`/`Dispatch`/`DispatchPayload`/`DispatchInbox`/`Initialize`、`UISyncBridge.Flush` 统一经 `GameContext.RequireSync()`；`TryDecodeEntity` 等经 `Store` 的路径随之受保护。
2. 初始化可重试：`War3Init` 先校验 Sync 上下文再置标记；异常回滚标记；同步/异步计时器通过 `War3NativeBootstrap.StartTimers` 成对创建，失败时销毁已创建的计时器。
3. UI 输入批次健壮性：每次输入前检查根是否仍有效；单个回调异常不穿透、不丢弃后续输入；松开路径在 `finally` 清理捕获；`UIRawInput` 携带事件发生时间，双击间隔按事件时间判断。
4. 同步出站调度：每个 Sync tick 执行 `SyncFlushSystem`（`Immediate, order 250`）；`_lastFlush` 时间戳在队列清空后保留，重新入队仍受 0.07 秒限制。
5. 同步前缀注册与原生订阅分离：新增 `_nativeRegistered` 集合与 `TryRegisterNativePrefix`；重复注册只更新 handler；注销后重注册不重复原生订阅；`TryRegisterNative` 按真实订阅状态返回；初始化时补订阅已登记前缀。
6. Resize 覆盖全部活动 `UIContext` 根，`ProjectAll` 也会消费到期 resize 标记。
7. 视觉属性延迟投影：`Alpha`、`UIText.Text`、`UITextArea.Text` 只写 ECS 状态并排队；`Project` 在异步 tick 比较 `_projectedAlpha` / `_projectedText` 后调用原生 setter；新增 `ProjectVisual` 扩展点。
8. 增加对应 SDK 回归，覆盖 Async 入口拒绝、初始化源级约束、限流、注册幂等、输入批异常/销毁/双击时间、多上下文 resize、视觉属性延迟投影。

## Capabilities

### New Capabilities

- 无。

### Modified Capabilities

- `execution-context`：扩展 Async 边界覆盖 `Game.Root`/`SyncHelper`/`UISyncBridge.Flush`，增加初始化失败回滚与成对计时器约束。
- `sync-transport`：明确每个 Sync tick 刷新、限流时间戳保留、前缀 handler 与原生订阅分离。
- `ui-control`：明确输入批次异常/销毁安全、事件时间双击判定、多上下文 resize、Alpha/Text 延迟投影。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `ECSInit`、`War3Init`、`TimedSystemRoot`、`War3NativeBootstrap`、`SyncHelper`、`UISyncBridge`、`SyncFlushSystem`、`UIInput`、`UIInputQueue`、`UIComponent`、`UIContext`、`UIHitRegistry` |
| `War3Frame.Generator/` | 不修改；`SyncFlushSystem` 现有注册契约可直接声明 `Immediate, 250` |
| `FrameBuild/`、`CSharpWar3Frame/` | 不修改；构建流程与 CLI 无新增依赖 |
| `Projects/` | `Projects/Regression/BacklogRuntimeRegression.cs` 增加回归用例并更新计时器源级断言 |
| `Vendor/`、模型/资源 | 不受影响 |

## 边界与风险

- 单 Store 下 Async 持有已捕获的 `Entity`/`EntityStore` 直接修改仍是既有 residual risk，本变更不引入 Local Store/Analyzer。
- `StartTimers` 依赖原生 `DestroyTimer` 回滚；若运行时缺失该原生函数，只能避免重复启动标记，不能销毁已创建计时器（实际 War3 环境存在该函数）。
- `Alpha`/`Text` 改为下一次异步 tick 投影后，同步逻辑同 tick 读取原生 Frame 外观不再是契约；以 ECS 组件/属性为真相。

## 验证标准

1. `dotnet build Projects/Regression/Regression.csproj -c Release` 通过。
2. 全量 SDK 回归通过，至少覆盖新增的 8 个场景。
3. `openspec validate fix-sync-async-review-findings --strict` 与 `openspec validate --all --strict` 通过。
4. 不启动 War3/WE，不创建 Git commit。
