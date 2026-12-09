# 提案：技能被动伤害触发（OnOwnerDamaged / OnOwnerDealDamage）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：技能模块 S2 被动触发

## Why

`AbilityBehaviorTrigger` 早已定义 `OnOwnerDamaged` / `OnOwnerDealDamage`，但没有任何系统触发它们，Builder 也没有入口，被动技能只能靠手写系统。

## What Changes

- `AbilityBehaviorBuilder` 增加 `OnOwnerDamaged()` / `OnOwnerDealDamage()`。
- `AbilitySpecBuilder` 增加同名效果链入口。
- 新增 `AbilityPassiveTriggerSystem`（order 130）：读取本 tick 的 `DamageEvent`，对伤害受体触发其技能 `OnOwnerDamaged`（效果目标 = 伤害来源），对伤害来源触发 `OnOwnerDealDamage`（效果目标 = 被伤害单位）；死亡拥有者不触发。
- 回归 `ABILITY-passive-damage-triggers`：两个被动分别生成治疗效果链，目标分别为攻击者与受害者。

## Non-Goals

- 不做 `OnHit` / `OnDeath` / `OnEquip` / `Periodic`（需要各自触发点）。
- 不做被动连锁护栏：被动行为产生的伤害会形成新的 `DamageEvent`，需要规则作者自行限制；后续可复用触发链深度机制。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | Builder 两个入口；新增被动触发系统 |
| `War3Frame.Generator/` | 自动注册新系统 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加伤害被动触发。

## 验收标准

1. 受伤单位拥有 `OnOwnerDamaged` 技能时生成效果，目标为攻击者。
2. 攻击者拥有 `OnOwnerDealDamage` 技能时生成效果，目标为受害者。
3. `correctness` 77/77；全量 180/180。
4. `openspec validate add-ability-passive-damage-triggers --strict` 通过。

## 风险与回滚

- 被动行为造成的伤害会再次进入 `DamageEvent`；当前无深度限制，规则需要 `Count` 类限制或后续补护栏。回滚删除系统与 Builder 入口即可。
