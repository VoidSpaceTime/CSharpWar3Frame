## ADDED Requirements

### Requirement: 同步数值编码与区域设置无关
同步载荷中的数值编解码 SHALL 使用不变区域格式（`CultureInfo.InvariantCulture`）；MUST NOT 依赖客户端当前区域设置。

#### Scenario: 不同区域的客户端交换负数
- **WHEN** sv-SE 区域的客户端编码 `-1.5`，zh-CN 区域的客户端解码
- **THEN** 解码结果为 `-1.5`，编码文本中的负号为 ASCII `-`
