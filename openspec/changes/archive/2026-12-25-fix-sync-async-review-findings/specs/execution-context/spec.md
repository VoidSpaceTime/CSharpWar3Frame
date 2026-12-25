## MODIFIED Requirements

### Requirement: 异步上下文边界保护

Async 上下文中直接访问 `Game.Store`、`Game.Root`，推进 `TimedSystemRoot.Update`，访问 `SyncHelper.Store` 或调用 `SyncHelper.Initialize`/`Dispatch`/`DispatchPayload`/`DispatchInbox`/`TryDecodeEntity`，调用 `UISyncBridge.Flush` 或同步写 Helper MUST 被拒绝（抛出 `InvalidOperationException` 或等价的框架守卫）；UI/Frame 本地 API 与同步消息入队入口 SHALL 保持可用。Sync 上下文与 Neutral 上下文 MUST NOT 被该守卫限制。

#### Scenario: 异步直接访问同步 Store

- **WHEN** 处于 Async 上下文时访问 `Game.Store`
- **THEN** 被拒绝且不产生任何同步状态修改

#### Scenario: 异步经其他入口绕过 Store

- **WHEN** 处于 Async 上下文时访问 `Game.Root`、调用 `TimedSystemRoot.Update`、访问或赋值 `SyncHelper.Store`、调用 `SyncHelper.Initialize`/`Dispatch`/`DispatchPayload`/`DispatchInbox`/`TryDecodeEntity` 或调用 `UISyncBridge.Flush`
- **THEN** 每个入口都被拒绝，且不产生任何同步状态修改

#### Scenario: 同步上下文不受限

- **WHEN** 处于 Sync 上下文时访问 `Game.Store` 或同步 Helper
- **THEN** 正常执行

## ADDED Requirements

### Requirement: 初始化失败回滚与计时器成对启动

`Game.War3Init` SHALL 在设置“已初始化”标记前校验当前为 Sync/Neutral 上下文；Async 中误调用 MUST 被拒绝且 MUST NOT 污染初始化标记。初始化主体抛出异常时 SHALL 复位初始化标记，允许修正后重试。同步与异步周期计时器 SHALL 成对创建并启动：任一创建或启动失败时 MUST 销毁已创建的计时器后再抛出，MUST NOT 留下孤立计时器。

#### Scenario: 异步误调用 War3Init

- **WHEN** 处于 Async 上下文时调用 `Game.War3Init`
- **THEN** 在设置初始化标记前抛出异常，后续正确调用不被误判为重复初始化

#### Scenario: 初始化失败后重试

- **WHEN** `War3Init` 在设置标记后于任一初始化步骤失败
- **THEN** 初始化标记被复位，异常向调用方传播

#### Scenario: 第二计时器启动失败

- **WHEN** 同步计时器已启动而异步计时器创建或启动失败
- **THEN** 已创建的同步计时器被销毁，异常向调用方传播
