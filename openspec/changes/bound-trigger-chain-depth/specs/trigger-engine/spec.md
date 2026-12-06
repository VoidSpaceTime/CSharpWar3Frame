## ADDED Requirements

### Requirement: 触发链深度有上限
触发器动作创建的请求实体 SHALL 携带 `TriggerChain.depth`，其值 MUST 为触发事件标记的 `chainDepth` 加 1。结算系统（伤害、治疗、Buff）创建下一跳事件时 SHALL 把请求的 `TriggerChain.depth` 写入事件标记的 `chainDepth`；系统或原生直接产生的事件 MUST 为 0。`TriggerSystem` SHALL 跳过 `chainDepth > TriggerChainRules.MaxDepth`（16）的事件，不匹配任何规则，该事件仍由 `EventCleanupSystem` 清理。规则级 `Count` / `Cooldown` 语义 MUST NOT 因本约束改变。

#### Scenario: 深度传递
- **WHEN** 深度为 3 的 `DamageEvent` 命中含 `Damage` 动作的规则
- **THEN** 动作创建的 `DamageRequest` 携带 `TriggerChain.depth = 4`；结算后产生的事件标记 `chainDepth = 4`

#### Scenario: 超过上限不再扩散
- **WHEN** 事件标记 `chainDepth` 大于 `MaxDepth`
- **THEN** 该事件不触发任何规则、不产生新请求，并在本轮清理后消失

#### Scenario: 正常玩法不受影响
- **WHEN** 连锁深度在 0–2 之间（常规技能与一次触发器追加效果）
- **THEN** 规则按原有策略与条件正常触发
