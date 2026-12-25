# sync-transport Specification

## Purpose

定义同步发送的批量入队、按 prefix 限流与长度上限，以及接收端多消息拆分规则；保证高频同步消息不触发原生发送限制，同时保持 `AsyncHelper` / `SyncHelper` 公开 API 不变。

## Requirements

### Requirement: 发送侧入队与批量 flush 调度

`AsyncHelper.Send(prefix, data)` SHALL 将消息写入按 prefix 的待发队列，MUST NOT 直接调用 `DzSyncData`。同步发送刷新系统 SHALL 在每个 Sync tick 执行一次（Immediate 调度），检查到期队列：同一 prefix 首次入队且无最近发送记录时，SHALL 在下一次系统更新发送；同一 prefix 的两次发送 MUST 间隔至少 0.07 秒。同一 prefix 内消息 MUST 保持入队顺序，不同 prefix MUST 相互独立。一次 flush 对每个 prefix MUST 最多执行一次 `DzSyncData`。队列清空后 SHALL 停止为该空队列生成载荷，但 MUST 保留该 prefix 的最近发送时间，使清空后 0.07 秒内重新入队的消息仍受最小发送间隔限制。

#### Scenario: 同帧合并

- **WHEN** 同一帧内对同一 prefix 调用多次 `AsyncHelper.Send`
- **THEN** 下一次同步刷新把这些消息合并为一条载荷发送

#### Scenario: 首次发送

- **WHEN** 队列此前为空且调用 `AsyncHelper.Send`
- **THEN** 下一次同步刷新立即发送，不受 0.07 秒间隔限制

#### Scenario: 限流

- **WHEN** 某 prefix 刚发送过
- **THEN** 0.07 秒内后续调度不发送该 prefix，即使中途队列曾清空后再次入队；满足间隔后再续发

### Requirement: 单次发送长度上限与续发

系统 SHALL 将同一 prefix 的待发消息拼接为批量载荷。单次发送载荷 MUST NOT 超过 512 字符；放不下的消息 MUST 留在队列由后续 flush 续发，MUST NOT 丢失。单条消息自身超过 512 字符时，系统 MUST 将该条原样发送，MUST NOT 在消息内部截断。

#### Scenario: 超长批量续发

- **WHEN** 同一 prefix 的待发消息拼接后超过 512 字符
- **THEN** 系统只发送不超过 512 字符的部分，剩余消息保留并在下一轮 flush 续发

#### Scenario: 单条超过上限原样发送

- **WHEN** 单条待发消息自身长度超过 512 字符
- **THEN** 系统按该条原样发送，不改写其内部字段结构

### Requirement: 接收端多消息解析

`SyncHelper.OnSyncReceived` SHALL 先按 `||` 将同步数据拆分为多条消息，跳过空片段后写入同步入站队列，MUST NOT 在原生回调内直接执行业务处理器；Sync tick SHALL 按入站顺序逐条分发并保持既有 `|` 字段格式解析，处理器异常被隔离且不影响后续消息。对不含 `||` 的同步数据 MUST 视为单条消息，兼容既有行为。

#### Scenario: 批量数据逐条分发

- **WHEN** 接收到含 `||` 分隔的同步数据
- **THEN** 原生回调只将非空消息写入入站队列，下一 Sync tick 按顺序分发到该 prefix 的处理器
- **AND** 某条消息处理器异常被隔离，不影响后续消息

#### Scenario: 单条数据兼容

- **WHEN** 接收到不含 `||` 的同步数据
- **THEN** 视为单条消息入队并在 Sync tick 按既有格式解析分发

#### Scenario: 空片段跳过

- **WHEN** `||` 拆分结果包含空字符串片段
- **THEN** 系统跳过该片段，不产生入队与分发

### Requirement: 队列积压保护

系统 SHALL 对单 prefix 的待发队列设置 64 条上限。超过上限时，系统 SHALL 丢弃最旧消息并记录诊断，MUST NOT 让队列无限增长。

#### Scenario: 超过上限丢弃最旧消息

- **WHEN** 某 prefix 的待发队列已达上限后继续入队
- **THEN** 系统丢弃最旧消息并记录诊断，队列长度保持在上限

### Requirement: 公开 API 兼容

本变更 MUST NOT 改变 `AsyncHelper` 与 `SyncHelper` 既有公开方法签名。

#### Scenario: 既有调用方无感知

- **WHEN** 现有调用方按原签名调用 `AsyncHelper` / `SyncHelper` 公开 API
- **THEN** 调用保持可编译，语义按批量发送契约生效

### Requirement: 入站队列积压保护

系统 SHALL 对同步入站队列设置容量上限；超过上限时 SHALL 丢弃最旧消息并记录诊断，MUST NOT 让入站队列无限增长。

#### Scenario: 入站队列超限

- **WHEN** 入站队列已达上限后继续收到同步消息
- **THEN** 系统丢弃最旧消息并记录诊断，队列长度保持在上限

### Requirement: 同步前缀注册与原生订阅分离

`SyncHelper.Register` 与 `Unregister` SHALL 只维护 prefix 到业务处理器的映射，MUST NOT 把业务处理器表当作原生订阅状态。每个 prefix 的原生同步订阅 SHALL 单独记录且最多调用一次 `DzTriggerRegisterSyncData`；同一 prefix 重复注册 MUST 只替换处理器；注销后再次注册 MUST NOT 重复调用原生订阅；初始化前登记的前缀在原生接口可用后 SHALL 补订阅一次。`TryRegisterNative` SHALL 仅在当前具备原生注册能力且该 prefix 已成功记录原生订阅时返回 true。

#### Scenario: 重复注册只更新处理器

- **WHEN** 对同一 prefix 连续调用 `Register` 两次
- **THEN** 业务处理器更新为最新回调，原生订阅接口只被调用一次

#### Scenario: 注销后重新注册

- **WHEN** 对已注册 prefix 调用 `Unregister` 后再次 `Register`
- **THEN** 处理器恢复生效，原生同步订阅不重复调用

#### Scenario: 原生接口不可用

- **WHEN** 原生同步注册接口不可用或尚未初始化
- **THEN** 仍保留本地业务处理器记录，`TryRegisterNative` 返回 false 且不记入已原生订阅集合
