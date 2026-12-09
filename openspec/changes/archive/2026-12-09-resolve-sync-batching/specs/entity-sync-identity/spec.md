## MODIFIED Requirements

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
