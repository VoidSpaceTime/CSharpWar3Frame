## ADDED Requirements

### Requirement: 原生就绪后补注册同步前缀
`UISyncBridge.Consume` SHALL 在原生未就绪或 `SyncHelper` 未初始化时只保存处理器，MUST NOT 标记为已接入原生事件。`Activate()` SHALL 在原生就绪且 `SyncHelper` 已初始化后，为已登记的 prefix 各补注册一次；重复调用 MUST NOT 重复注册。`War3Init` SHALL 在完成 `SyncHelper.Initialize` 与 `NativeReady=true` 后调用 `Activate()`。

#### Scenario: 原生就绪前注册
- **WHEN** 在 `War3Init` 之前调用 `Consume`
- **THEN** 只登记处理器，`IsPrefixRegistered` 仍为 false

#### Scenario: 原生就绪后补注册
- **WHEN** 随后执行 `Activate`
- **THEN** 每个已登记 prefix 注册一次原生同步事件

#### Scenario: 重复补注册
- **WHEN** 多次调用 `Activate`
- **THEN** 已注册的 prefix 不会重复注册
