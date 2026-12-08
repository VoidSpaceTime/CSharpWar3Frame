## ADDED Requirements

### Requirement: 单位入池清理临时状态
`UnitHelper.RequestPool` SHALL 在进入 Pooled 前删除单位身上剩余时长为非负的 Buff，并移除该单位拥有的光环实体。永久 Buff（剩余时长 -1）、装备、技能与属性贡献 MUST 保留。出池 SHALL NOT 重放 `OnGranted`。

#### Scenario: 带限时负面状态入池
- **WHEN** 带眩晕/减速/DoT 的单位进入单位池
- **THEN** 这些限时 Buff 被删除，出池后不再带旧状态

#### Scenario: 永久 Buff 与装备
- **WHEN** 带永久 Buff、装备或技能的单位入池再出池
- **THEN** 永久 Buff、装备与技能保持不变
