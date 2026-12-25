# Tasks

## 1. Async 边界与初始化

- [x] 1.1 为 `Game.Root`、`TimedSystemRoot.Update`、`SyncHelper.Store`/`Dispatch`/`DispatchPayload`/`DispatchInbox`/`Initialize`、`UISyncBridge.Flush` 增加 `RequireSync` 守卫。
- [x] 1.2 `War3Init` 先校验 Sync 上下文再设置标记，异常时回滚 `_war3Initialized`。
- [x] 1.3 新增 `War3NativeBootstrap.StartTimers` 成对启动同步/异步计时器并在失败时销毁已创建计时器，`War3Init` 改用它。

## 2. 同步出站与注册

- [x] 2.1 `SyncFlushSystem` 改为 `Immediate, order 250`，每个 Sync tick 执行。
- [x] 2.2 队列清空后保留 `_lastFlush` 时间戳，保持 0.07 秒限流。
- [x] 2.3 新增 `_nativeRegistered` 与 `TryRegisterNativePrefix`，分离 handler 表与原生订阅；`Initialize` 补订阅、`TryRegisterNative` 按真实订阅状态返回。

## 3. UI 输入与投影

- [x] 3.1 `UIInput.Pump` 逐条重读根、检测销毁停止、捕获单条回调异常继续同批。
- [x] 3.2 `DispatchTo` 松开路径使用 `finally` 清理捕获；`UIRawInput` 增加事件时间并用于双击判定。
- [x] 3.3 Resize 刷新/标记所有活动 `UIContext` 根，`ProjectAll` 消费 resize 标记。
- [x] 3.4 `Alpha`、`UIText.Text`、`UITextArea.Text` 改为延迟投影，`Project`/`ProjectVisual` 按需调用原生。
- [x] 3.5 `UIContext.ResetForTests` 清理布局队列/命中表/输入状态，`UIHitRegistry.Reset` 复用。

## 4. 文档与验证

- [x] 4.1 补齐本 change 的 proposal/design/tasks 与 `execution-context`、`sync-transport`、`ui-control` spec delta。
- [x] 4.2 在 `Projects/Regression/BacklogRuntimeRegression.cs` 增加 8 个回归场景。
- [x] 4.3 构建与全量 SDK 回归通过。
- [x] 4.4 执行 `openspec validate` 并写 `summary.md`，归档（不创建 Git commit）。
