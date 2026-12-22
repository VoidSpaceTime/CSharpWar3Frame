# Runtime Execution Delta

## MODIFIED Requirements

### Requirement: 技能被动触发点覆盖命中、死亡、装备、卸下与周期

`AbilityBehaviorTrigger` SHALL 支持 `OnHit`、`OnDeath`、`OnEquip`、`OnUnequip`、`Periodic`，Builder SHALL 提供对应入口。`OnHit` SHALL 在近战/远程伤害事实下触发伤害来源的技能，目标为被伤害单位；`OnDeath` SHALL 在 `UnitHelper.KillUnit` 产生的 `UnitDiedEvent` 上触发死者技能，目标为击杀者（可能为空）；`OnEquip`/`OnUnequip` SHALL 在物品挂载/解除成功后触发拥有者技能，目标为拥有者；`Periodic` SHALL 按 `AbilityPeriodicState.interval` 周期触发。除该死亡事件上的 `OnDeath` 外，死亡拥有者 MUST NOT 触发被动行为。

#### Scenario: KillUnit 触发亡语
- **WHEN** 拥有 OnDeath 技能的 Alive 单位经 `KillUnit` 进入 Death 并广播 `UnitDiedEvent`
- **THEN** 产生该 OnDeath 行为的效果
- **AND** 不因此允许已死亡单位触发 OnHit、OnOwnerDamaged 或周期被动

#### Scenario: 攻击命中
- **WHEN** 拥有 OnHit 技能的单位以近战/远程造成伤害
- **THEN** 触发该技能行为，目标为被伤害单位

#### Scenario: 拥有者死亡
- **WHEN** 拥有 OnDeath 技能的单位死亡
- **THEN** 触发该技能行为，目标为击杀者

#### Scenario: 装备与卸下
- **WHEN** 物品成功挂载或解除
- **THEN** 拥有者技能分别触发 OnEquip / OnUnequip

#### Scenario: 周期触发
- **WHEN** 技能配置 Periodic(interval) 且时间达到间隔
- **THEN** 触发一次行为，未到间隔时不触发

### Requirement: 资源当前值夹紧容忍负的最终值

Health、Mana 等资源属性写入当前值时 SHALL 以 `0` 为下界、以 `max(0, finalValue)` 为上界；final 为负时 MUST NOT 抛异常，当前值写为 0。负法力回复或负最终法力值 MUST NOT 产生负的 ECS 当前法力。

#### Scenario: 负法力回复
- **WHEN** 存活单位的 ManaRegen 使当前法力低于 0
- **THEN** Mana.current 为 0

#### Scenario: 负法力最终值
- **WHEN** Mana.finalValue 小于 0 并执行恢复系统
- **THEN** Mana.current 为 0

#### Scenario: 生命上限被压到负数
- **WHEN** 修改器使 Health 的 final 小于 0，随后结算伤害或治疗
- **THEN** 请求被消费且不抛异常，Health 当前值为 0
