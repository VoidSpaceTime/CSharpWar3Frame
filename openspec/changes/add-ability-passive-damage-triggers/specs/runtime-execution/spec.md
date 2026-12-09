## ADDED Requirements

### Requirement: 伤害事实驱动拥有者被动行为
系统 SHALL 在本 tick 的 `DamageEvent` 上触发技能被动行为：对伤害受体，遍历其 `AbilityOwner` 链接的技能并触发 `OnOwnerDamaged`，效果目标为伤害来源；对伤害来源，遍历其技能并触发 `OnOwnerDealDamage`，效果目标为被伤害单位。死亡拥有者 MUST NOT 触发。行为只创建效果实体，结算仍由既有效果管线完成。

#### Scenario: 拥有者受到伤害
- **WHEN** 单位拥有 `OnOwnerDamaged` 技能并受到伤害
- **THEN** 生成该行为的效果链，目标为伤害来源

#### Scenario: 拥有者造成伤害
- **WHEN** 单位拥有 `OnOwnerDealDamage` 技能并造成伤害
- **THEN** 生成该行为的效果链，目标为被伤害单位

#### Scenario: 死亡拥有者
- **WHEN** 拥有者已死亡
- **THEN** 不触发被动行为
