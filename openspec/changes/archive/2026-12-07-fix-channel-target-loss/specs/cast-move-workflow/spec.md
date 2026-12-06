## ADDED Requirements

### Requirement: 单位目标丢失必须结束施法与引导
施法开始时有单位目标的施法，SHALL 在吟唱完成点与引导推进时复查目标。目标实体已删除（`Entity.IsNull`）或 `UnitLifeState.isAlive` 为 false 时，前摇 SHALL 走打断且 MUST NOT 提交效果；引导 SHALL 结束引导状态、触发 `OnInterrupted` 并按既有规则进入冷却。点目标与无目标施法 MUST NOT 受该复查影响。是否带单位目标 SHALL 以施法开始时的快照为准，MUST NOT 用运行中的 `targetUnit.IsNull` 判断，因为目标实体删除后该引用会变成空值。

#### Scenario: 引导中目标死亡
- **WHEN** 单位正在对单位目标引导，且目标 `UnitLifeState.isAlive` 变为 false
- **THEN** 下一轮移除 `ChannelState` 与 `CastState`，技能按 `EnterCooldownOrReady` 收尾，不再触发 `OnChannelTick`

#### Scenario: 引导中目标被删除
- **WHEN** 单位正在对单位目标引导，且目标实体被 `DeleteEntity`
- **THEN** 下一轮同样结束引导与施法状态，行为与目标死亡一致

#### Scenario: 点目标引导不受影响
- **WHEN** 单位在对点施法（施法开始时无单位目标）并进入引导
- **THEN** 不存在目标可丢失，引导按原时长与 tick 继续
