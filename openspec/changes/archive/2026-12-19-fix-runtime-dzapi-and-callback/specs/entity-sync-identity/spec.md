# Entity Sync Identity Delta

## MODIFIED Requirements

### Requirement: 同步处理器注册与分发健壮性
`SyncHelper.Register` SHALL 校验前缀与处理器；同一前缀重复注册 SHALL 只更新处理器且 MUST NOT 重复注册原生同步事件。原生环境未 `Initialize` 时调用 `Register` MUST 抛 `InvalidOperationException`；非原生环境 SHALL 只登记处理器供 `Dispatch` 驱动。原生已初始化但 `DzTriggerRegisterSyncData` 不可用时，SHALL 保留处理器并输出警告，MUST NOT 调用无效原生指针或使初始化失败。`Unregister(prefix)` SHALL 移除处理器并返回是否移除。`Dispatch` 调用处理器时 SHALL 捕获异常并记录 prefix 与发送者，MUST NOT 让异常穿透到原生同步回调。

#### Scenario: 重复注册
- **WHEN** 同一前缀连续注册两个处理器
- **THEN** 只有最后一个处理器生效，原生事件不重复注册

#### Scenario: 无 DzAPI 原生注册
- **WHEN** 原生环境未注入 `DzTriggerRegisterSyncData`，在 `War3Init` 期间注册前缀
- **THEN** 不抛异常、调用方收到缺失能力警告，处理器仍在本地登记表中

#### Scenario: 无 DzAPI 发送
- **WHEN** 原生 DzAPI 同步发送函数 `DzSyncData` 缺失且存在待发送载荷
- **THEN** 发送被丢弃并记录警告，不调用无效函数指针，不中断 tick

#### Scenario: 处理器异常
- **WHEN** 处理器抛异常
- **THEN** 异常被记录，后续同步消息仍能分发

#### Scenario: 反注册
- **WHEN** 调用 `Unregister`
- **THEN** 返回是否移除，后续同前缀消息不再分发

### Requirement: 原生就绪后补注册同步前缀
`UISyncBridge.Consume` SHALL 在原生未就绪或 `SyncHelper` 未初始化时只保存处理器，MUST NOT 标记为已接入原生事件。`Activate()` SHALL 在原生就绪且 `SyncHelper` 已初始化后，为已登记的 prefix 各补注册一次；重复调用 MUST NOT 重复注册。`War3Init` SHALL 在完成 `SyncHelper.Initialize` 与 `NativeReady=true` 后调用 `Activate()`。原生同步接口缺失时，prefix MUST NOT 被标记为已接入原生事件。

#### Scenario: 原生就绪前注册
- **WHEN** 在 `War3Init` 之前调用 `Consume`
- **THEN** 只登记处理器，`IsPrefixRegistered` 仍为 false

#### Scenario: 原生就绪后补注册
- **WHEN** 随后执行 `Activate` 且 DzAPI 同步接口可用
- **THEN** 每个已登记 prefix 注册一次原生同步事件

#### Scenario: 原生同步接口缺失
- **WHEN** `Activate` 时 `DzTriggerRegisterSyncData` 不可用
- **THEN** `IsPrefixRegistered` 保持 false，输出警告，`War3Init` 继续启动主计时器

#### Scenario: 重复补注册
- **WHEN** 连续调用两次 `Activate`
- **THEN** 每个 prefix 只注册一次原生同步事件
