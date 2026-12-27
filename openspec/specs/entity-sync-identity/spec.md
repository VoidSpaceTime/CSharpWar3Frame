# entity-sync-identity Specification

## Purpose
定义当前游戏会话内的版本化实体 token、Store 与代次校验及协议迁移边界，防止被回收 ID 的旧消息命中新实体。

## Requirements

### Requirement: 代次安全的实体身份
同步 token SHALL 包含版本、ID 与 Friflo revision；编码只接受当前同步 Store 的存活实体，解码验证该 Store 内的 ID 与代次，不接受裸 ID 降级。token 仅用于当前会话，不作为跨 Store、跨会话或无限次 ID 复用后的永久身份。

#### Scenario: ID 回收
- **WHEN** A 编码后被删除，B 复用 A 的 ID
- **THEN** A 的旧 token 不得解码为 B

#### Scenario: 无效输入
- **WHEN** 输入旧格式、越界、畸形、已销毁 token 或无 Store
- **THEN** 安全拒绝，不投递给其他有效实体

### Requirement: 协议迁移明确

新协议 SHALL 要求发送接收同版本。同步传输 MAY 在单条消息之外增加批量外层；批量外层 SHALL 使用 `||` 作为消息分隔符。单条消息（动作 + `|` 分隔的字段）MUST NOT 包含空字段，且动作与字段 MUST NOT 包含 `|`，因此单条消息自身 MUST NOT 包含 `||`。`SyncHelper.Encode` SHALL 拒绝空动作、空参数与含 `|` 的参数；发送入口 SHALL 拒绝空消息、含 `||` 的消息与含 `|` 的前缀。

#### Scenario: 混合版本

- **WHEN** 旧客户端发送没有代次的消息
- **THEN** 接收侧拒绝旧身份格式，不恢复有碰撞风险的 ID 查找

#### Scenario: 批量外层

- **WHEN** 同步数据包含 `||` 分隔的多条消息
- **THEN** 接收侧先按外层拆分，再按 `|` 解析每条字段，不把 `||` 当作字段分隔

#### Scenario: 非法单条消息

- **WHEN** `Encode` 收到空动作、空参数或含 `|` 的参数
- **THEN** 抛出 `ArgumentException`，不生成可能污染批量拆分的数据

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

### Requirement: 同步数值提供非抛异常解析
同步模块 SHALL 提供 `TryDecodeFloat`、`TryDecodeInt` 与 `TryBase36ToInt`，对无效输入返回 false 而不抛异常；`DecodeFloat` SHALL 在非法输入时记录诊断并返回 `0f`，MUST NOT 抛异常。解析与格式化 MUST 使用不变区域格式。

#### Scenario: 损坏数值
- **WHEN** 传入非法浮点/base36/整数文本
- **THEN** `TryDecode*` 返回 false，不抛异常；`DecodeFloat` 返回 0 并记录诊断

### Requirement: UI 同步请求携带发送者
`UISyncRequest` SHALL 记录发送者玩家；`UISyncBridge.Consume` SHALL 支持带 `JPlayer` 的处理器重载，旧签名保留为包装；`UISyncResolveSystem` SHALL 把发送者传给消费方。本地队列产生的请求发送者 SHALL 为 null。

#### Scenario: 消费方收到发送者
- **WHEN** 分发一条带发送者的同步请求
- **THEN** 消费处理器收到同一条请求的发送者与数据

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

### Requirement: 同步数值编码与区域设置无关
同步载荷中的数值编解码 SHALL 使用不变区域格式（`CultureInfo.InvariantCulture`）；MUST NOT 依赖客户端当前区域设置。

#### Scenario: 不同区域的客户端交换负数
- **WHEN** sv-SE 区域的客户端编码 `-1.5`，zh-CN 区域的客户端解码
- **THEN** 解码结果为 `-1.5`，编码文本中的负号为 ASCII `-`

### Requirement: UI 同步处理器异常隔离

`UISyncBridge.Dispatch` SHALL 捕获消费处理器抛出的异常并记录 prefix 与发送者，MUST NOT 让异常穿透同步 tick 或中断后续 `UISyncResolveSystem` 请求处理。异常请求仍 MUST 被删除，后续请求 MUST 继续分发。

#### Scenario: 处理器抛异常

- **WHEN** UI 同步请求的消费处理器抛出异常
- **THEN** 异常被记录且不穿透 `Root.Update`
- **AND** 当前请求被删除，同批后续请求仍被处理

### Requirement: 同步文本解码与入站结构校验

同步模块 SHALL 提供 `TryDecode(string?, out string[])`：null、空串或按 `|` 拆分后存在任一空字段的文本 MUST 返回 false 且不抛异常；合法文本返回 true 与字段数组。`Decode(string)` 失败时 SHALL 记录诊断并返回空数组，MUST NOT 抛异常。入站路径的 `SyncHelper.Dispatch` 与 `EnqueuePayload` SHALL 用 `TryDecode` 校验单条消息结构；畸形消息 MUST 被丢弃并记录，不得进入入站队列或业务处理器。合法单字段消息与既有 `|` 多字段格式行为 MUST 保持不变。

#### Scenario: 合法字段解析

- **WHEN** 对 `"use|a3|b7"` 调用 `TryDecode` 或 `Decode`
- **THEN** 返回 true 与字段 `use`、`a3`、`b7`

#### Scenario: 畸形文本非抛

- **WHEN** 向 `TryDecode` 传入 null、空串、`"|"`、`"a|"`、`"|a"` 或 `"a||b"`
- **THEN** 返回 false 且不抛异常；`Decode` 返回空数组并记录诊断

#### Scenario: 入站畸形消息丢弃

- **WHEN** 分发或入队一条含空字段的单条消息
- **THEN** 该消息被丢弃并记录诊断，业务处理器不被调用；同批后续合法消息仍正常处理
