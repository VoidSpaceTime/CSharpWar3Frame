# execution-context Specification

## Purpose

定义 War3Frame 的 Sync/Async 双执行上下文与独立 AsyncTime：Sync tick 推进确定性游戏逻辑与同步消息链路，Async tick 只处理本地 UI/表现；Async 修改同步状态必须通过同步消息队列，并由上下文守卫阻止直接同步写入。

## Requirements

### Requirement: Sync/Async 双上下文与独立时钟

框架 SHALL 定义 Sync 与 Async 两个执行上下文：Sync 使用 `Game.TimeSpan`，Async 使用独立本地时钟 `Game.AsyncTime`。Sync tick SHALL 只推进同步游戏逻辑、同步入站消费与同步发送；Async tick SHALL 推进本地 UI 输入派发与 UI 投影。`AsyncTime` MUST NOT 影响同步逻辑。

#### Scenario: 两个 tick 职责分离

- **WHEN** 同步主 tick 执行
- **THEN** 只执行同步系统、同步消息消费与同步发送，不派发 UI 输入或执行 UI 投影

#### Scenario: 异步 tick 推进本地时间

- **WHEN** 异步 timer 触发
- **THEN** 推进 `AsyncTime`，派发本地 UI 输入并按 `AsyncTime` 执行 UI 投影

### Requirement: 上下文转换方向与通道

Sync 上下文 MAY 自由调用异步/UI 接口或写本地表现状态；Async 上下文 MUST NOT 直接修改同步游戏状态，只能通过 `UISyncBridge.Send`、`AsyncHelper.Send` 或同步请求/命令队列提交意图，由 Sync tick 统一消费。

#### Scenario: 异步 UI 意图入队

- **WHEN** UI 回调在 Async 上下文调用 `UISyncBridge.Send`
- **THEN** 只写入同步发送队列，不直接修改 `Game.Store`；下一次 Sync tick 消费并广播

#### Scenario: 同步更新异步表现

- **WHEN** Sync tick 中的同步系统写入本地 UI/表现状态
- **THEN** 调用允许，下一次 Async tick 将脏变化投影到本地 Frame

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

### Requirement: 异步入站同步消息在同步 tick 消费

原生同步接收回调 SHALL 只把拆分后的同步消息写入入站队列，MUST NOT 直接执行业务处理器或写 ECS；Sync tick SHALL 在游戏系统更新前按入站顺序消费并分发，处理器异常被隔离不影响后续消息。

#### Scenario: 原生回调只入队

- **WHEN** 原生同步事件触发
- **THEN** 只把消息追加到入站队列，不同步执行业务处理器

#### Scenario: 同步 tick 按序分发

- **WHEN** 下一 Sync tick 开始且入站队列有消息
- **THEN** 按接收顺序逐条分发，单条异常不影响后续消息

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
