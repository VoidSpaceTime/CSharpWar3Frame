## ADDED Requirements

### Requirement: 技能被动触发点覆盖命中、死亡、装备、卸下与周期
`AbilityBehaviorTrigger` SHALL 支持 `OnHit`、`OnDeath`、`OnEquip`、`OnUnequip`、`Periodic`，Builder SHALL 提供对应入口。`OnHit` SHALL 在近战/远程伤害事实下触发伤害来源的技能，目标为被伤害单位；`OnDeath` SHALL 在 `UnitDiedEvent` 上触发死者技能，目标为击杀者（可能为空）；`OnEquip`/`OnUnequip` SHALL 在物品挂载/解除成功后触发拥有者技能，目标为拥有者；`Periodic` SHALL 按 `AbilityPeriodicState.interval` 周期触发。死亡拥有者 MUST NOT 触发任何被动行为。

#### Scenario: 攻击命中
- **WHEN** 拥有 `OnHit` 技能的单位以近战/远程造成伤害
- **THEN** 触发该技能行为，目标为被伤害单位

#### Scenario: 拥有者死亡
- **WHEN** 拥有 `OnDeath` 技能的单位死亡
- **THEN** 触发该技能行为，目标为击杀者

#### Scenario: 装备与卸下
- **WHEN** 物品成功挂载或解除
- **THEN** 拥有者技能分别触发 `OnEquip` / `OnUnequip`

#### Scenario: 周期触发
- **WHEN** 技能配置 `Periodic(interval)` 且时间达到间隔
- **THEN** 触发一次行为，未到间隔时不触发
