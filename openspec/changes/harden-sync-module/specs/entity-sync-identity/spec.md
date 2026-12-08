## ADDED Requirements

### Requirement: 同步处理器注册与分发健壮性
`SyncHelper.Register` SHALL 校验前缀与处理器；同一前缀重复注册 SHALL 只更新处理器且 MUST NOT 重复注册原生同步事件。原生环境未 `Initialize` 时调用 `Register` MUST 抛 `InvalidOperationException`；非原生环境 SHALL 只登记处理器供 `Dispatch` 驱动。`Unregister(prefix)` SHALL 移除处理器并返回是否移除。`Dispatch` 调用处理器时 SHALL 捕获异常并记录 prefix 与发送者，MUST NOT 让异常穿透到原生同步回调。

#### Scenario: 重复注册
- **WHEN** 同一前缀连续注册两个处理器
- **THEN** 只有最后一个处理器生效，原生事件不重复注册

#### Scenario: 处理器异常
- **WHEN** 处理器抛异常
- **THEN** 异常被记录，后续同步消息仍能分发

#### Scenario: 反注册
- **WHEN** 调用 `Unregister`
- **THEN** 返回是否移除，后续同前缀消息不再分发

### Requirement: 同步数值提供非抛异常解析
同步模块 SHALL 提供 `TryDecodeFloat` 与 `TryBase36ToInt`，对无效输入返回 false 而不抛异常；`DecodeFloat` SHALL 在失败时抛 `FormatException`。解析 MUST 使用不变区域格式。

#### Scenario: 损坏数值
- **WHEN** 传入非法浮点/base36 文本
- **THEN** `TryDecode*` 返回 false，不抛异常

### Requirement: UI 同步请求携带发送者
`UISyncRequest` SHALL 记录发送者玩家；`UISyncBridge.Consume` SHALL 支持带 `JPlayer` 的处理器重载，旧签名保留为包装；`UISyncResolveSystem` SHALL 把发送者传给消费方。本地队列产生的请求发送者 SHALL 为 null。

#### Scenario: 消费方收到发送者
- **WHEN** 分发一条带发送者的同步请求
- **THEN** 消费处理器收到同一条请求的发送者与数据
