## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: 入站队列积压保护

系统 SHALL 对同步入站队列设置容量上限；超过上限时 SHALL 丢弃最旧消息并记录诊断，MUST NOT 让入站队列无限增长。

#### Scenario: 入站队列超限

- **WHEN** 入站队列已达上限后继续收到同步消息
- **THEN** 系统丢弃最旧消息并记录诊断，队列长度保持在上限
