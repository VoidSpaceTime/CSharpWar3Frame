## ADDED Requirements

### Requirement: 死亡或入池成员退出光环并回收永久 Buff
`AuraBinder` 在选择成员时 SHALL 跳过 `UnitHelper.IsDead` 为 true 的单位（含死亡与池内单位）。这些单位 MUST 从发射器成员集合移除；当没有其他同 `buffId` 发射器覆盖时，其永久 Buff SHALL 被删除。复活且仍在范围内时 SHALL 重新加入成员并重新获得 Buff。

#### Scenario: 成员死亡
- **WHEN** 光环/地面区域成员死亡
- **THEN** 成员关系与永久 Buff 被移除

#### Scenario: 池内单位
- **WHEN** 单位入池（isAlive=false）后仍处于区域范围
- **THEN** 同样退出成员集合并回收永久 Buff

#### Scenario: 复活仍在范围内
- **WHEN** 单位复活且仍在发射器范围内
- **THEN** 重新成为成员并获得 Buff
