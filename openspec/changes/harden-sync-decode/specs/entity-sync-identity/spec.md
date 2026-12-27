## MODIFIED Requirements

### Requirement: 同步数值提供非抛异常解析
同步模块 SHALL 提供 `TryDecodeFloat`、`TryDecodeInt` 与 `TryBase36ToInt`，对无效输入返回 false 而不抛异常；`DecodeFloat` SHALL 在非法输入时记录诊断并返回 `0f`，MUST NOT 抛异常。解析与格式化 MUST 使用不变区域格式。

#### Scenario: 损坏数值
- **WHEN** 传入非法浮点/base36/整数文本
- **THEN** `TryDecode*` 返回 false，不抛异常；`DecodeFloat` 返回 0 并记录诊断

## ADDED Requirements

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
