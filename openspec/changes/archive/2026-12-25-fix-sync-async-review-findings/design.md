# Design：同步/异步复盘修复

## 1. Async 边界矩阵

| 入口 | 处理 | 原因 |
|---|---|---|
| `Game.Root` getter | `RequireSync()` | 防止 Async 取到 `TimedSystemRoot` 后直接 `Update` |
| `TimedSystemRoot.Update` | `RequireSync()` | 即使持有旧引用也拒绝推进 ECS 系统 |
| `SyncHelper.Store` getter/setter | `RequireSync()` | 阻断 `TryDecodeEntity`/`EncodeEntity` 等隐式访问 Store 的路径 |
| `SyncHelper.Initialize` | `RequireSync()`，先设 Store 再置 `_initialized` | 防止 Async 初始化留下半初始化状态 |
| `SyncHelper.Dispatch` / `DispatchPayload` / `DispatchInbox` | `RequireSync()` | 业务处理器与入站消费只能在 Sync tick 执行 |
| `UISyncBridge.Flush` | `RequireSync()` | 写入 `UISyncRequest` 属于同步状态修改 |

Neutral 上下文（测试/启动）继续允许，保持既有回归可用。

## 2. War3Init 失败与重试

- `War3Init` 第一行调用 `GameContext.RequireSync()`，随后检查 `_war3Initialized`。
- 初始化主体包在 `try/catch` 中；失败时将 `_war3Initialized` 复位再抛出。
- 计时器改为 `War3NativeBootstrap.StartTimers(syncRate, syncTick, asyncRate, asyncTick)`：先创建两个 timer，再分别 `TimerStart`；任一抛异常时用 `DestroyTimer` 销毁已创建 timer 后重抛，避免主计时器残留导致重试双启动。
- 保留 `StartMainTimer` / `StartAsyncTimer` 既有方法签名，避免破坏其他调用方。

## 3. 同步出站调度与注册状态

### 3.1 Flush 调度

- `SyncFlushSystem` 从默认 interval 改为 `[SystemRegister(SystemKind.Immediate, 250)]`，在每个 Sync tick 检查到期队列。
- `FlushPrefix` 发送载荷后记录 `_lastFlush[prefix] = now`；队列清空只移除 `_pending`，不再删除限流时间戳。这样同前缀在 0.07 秒内重新入队仍会被跳过。

### 3.2 Handler 与原生订阅分离

- `_handlers`：prefix → 业务处理器；`Register` 重复调用只替换值。
- `_nativeRegistered`：prefix 是否已向原生 `DzTriggerRegisterSyncData` 订阅。
- `TryRegisterNativePrefix(prefix)`：统一检查 trigger 存在与原生接口可用，用 `_nativeRegistered.Add(prefix)` 保证每 prefix 只调用一次原生注册；失败/不可用返回 false。
- `Unregister` 只移除 handler，不伪造原生取消；重注册同一 prefix 不会重复原生订阅。
- `Initialize` 在原生接口可用时遍历已登记 handler 补订阅；`TryRegisterNative` 返回 `HasNativeSyncRegistration && _nativeRegistered.Contains(prefix)`。
- 新增 internal `IsNativePrefixRegistered(prefix)` 供回归观察。

## 4. UI 输入批次

### 4.1 生命周期与异常

- `Pump` 每处理一条输入前重新读取 `_root`；根为 null 或已销毁时停止处理剩余批次。
- 单条输入经 `DispatchTo(root, input, time)` 包裹 `try/catch`，异常写日志后继续同批后续输入。
- `UIInput.DispatchTo` 松开路径用 `try/finally` 强制 `context.Capture = null`，即使 `Released`/`DragStop` 回调抛异常也不残留捕获。

### 4.2 事件时间

- `UIRawInput` 增加 `Time`（默认 0 表示由 `Pump` 参数补齐），原生回调入队时写入 `Game.AsyncTime`。
- `Pump` 优先使用 `input.Time > 0 ? input.Time : time` 作为派发时间，使同批跨越 0.3 秒的双击不会被误判。

### 4.3 Resize 多上下文

- `MarkAllRootsResize` 调用 `UIAdaptive.RefreshFromNative()` 并遍历 `UIContext.ActiveContexts` 标记根；若默认根未注册在活动上下文，则用 `UIInput.Root` 兜底标记。
- `Pump` 的 Resize 分支与 `ProjectAll` 的 `ConsumeResize` 都走该逻辑。

## 5. Alpha/Text 延迟投影

- `UIComponent.Alpha`：写 `_alpha` + `InvalidateVisual()`（`Context.EnqueueLayout(this)`），不直接调用原生。
- `Project`：若 `_alpha != _projectedAlpha` 才调用 `FrameHelper.SetAlpha` 并更新 `_projectedAlpha`。
- `UIText` / `UITextArea`：`Text` 同样只写字段并排队；新增 `ProjectVisual()` 覆写，比较 `_projectedText` 后调用 `FrameHelper.SetText`。
- 构造时原生创建仍直接设置初始文本，属于创建同步路径，不属于属性 setter。
- 测试复位增强：`UIContext.ResetForTests()` 清空命中表、布局队列、输入状态和焦点，`UIHitRegistry.Reset()` 调用它，避免跨用例残留布局节点污染后续控件 ID/命中表。

## 6. 回归设计

- `EXEC-sync-entry-guards-in-async`：Async 下 `Game.Root`、`Root.Update`、`SyncHelper.Dispatch`/`Store`/`TryDecodeEntity`、`UISyncBridge.Flush` 全部拒绝；源级确认 `War3Init` 先校验再置位并回滚。
- `SYNC-flush-rate-limit-persists`：发送后清空队列立即重新入队，0.04s 不发、0.08s 再发；反射确认 `SyncFlushSystem` 为 `Immediate, 250`。
- `SYNC-prefix-native-registration-deduped`：未原生环境下重复注册/注销重注册只保留最新 handler；源级确认原生订阅用 `_nativeRegistered` 独立记录。
- `UI-input-batch-survives-destroy` / `UI-input-batch-survives-throw`：批次中销毁根不抛异常且后续停止；回调抛异常不中断后续松开且捕获清空。
- `UI-resize-marks-all-contexts`：两个独立 `UIContext` 的根在 resize 后都重算且标记被消费。
- `UI-input-event-time-preserved`：同一批次内两次点击时间相差 0.4s 不触发 `DoublePressed`。
- `UI-visual-properties-deferred`：源级确认 setter 不直接调用原生；运行时确认文字/Alpha 修改都会标记延迟投影。

## 7. 不采用的方案

- 不在本变更引入 Local Store / Analyzer 强隔离（上一 change 已记录为 residual risk）。
- 不为同步限流引入按前缀定时器，仍由每个 Sync tick 的系统更新驱动。
- 不改变 `||` 批量分隔协议和 `AsyncHelper`/`SyncHelper` 既有公开方法签名。
