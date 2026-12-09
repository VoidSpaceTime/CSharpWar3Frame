# 提案：补齐其余技能被动触发点

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：技能被动触发后续（OnHit / OnDeath / OnEquip / OnUnequip / Periodic）

## Why

上一轮只实现了伤害驱动的 `OnOwnerDamaged` / `OnOwnerDealDamage`；`AbilityBehaviorTrigger` 里没有 OnHit/OnDeath/OnEquip/OnUnequip/Periodic，Builder 也没有入口，这些被动无法配置。

## What Changes

- `AbilityBehaviorTrigger` 增加 `OnHit` / `OnDeath` / `OnEquip` / `OnUnequip` / `Periodic`。
- Builder 增加对应入口；`Periodic(interval, configure)` 同时写入 `AbilitySpec.periodicInterval`。
- `BuildTo` 在 `periodicInterval > 0` 时挂 `AbilityPeriodicState { interval, remaining }`。
- 触发点：
  - `OnHit`：`DamageEvent` 的来源为近战/远程攻击时触发攻击者技能，目标为被伤害单位。
  - `OnDeath`：`UnitDiedEvent` 触发死者技能，目标为击杀者（可能为空）。
  - `OnEquip` / `OnUnequip`：`ItemLifecycleOperations.Attach/Detach` 成功时触发拥有者技能。
  - `Periodic`：`AbilityPeriodicTriggerSystem` 按间隔推进 `AbilityPeriodicState`，到期触发一次。
- 共享触发逻辑抽到 `AbilityPassiveTriggers.Trigger`；死亡拥有者不触发。
- 回归 `ABILITY-passive-other-triggers`：命中、死亡、装备、卸下、周期五种触发各一条断言。

## Non-Goals

- 不做被动连锁深度护栏（被动造成的伤害会形成新的 DamageEvent，需规则作者限制或后续补）。
- 不做 OnEquip/OnUnequip 的"具体物品"目标参数（当前目标为拥有者自身）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 枚举与 Builder 扩展；新增周期状态与三个触发系统；物品装备/卸下挂钩 |
| `War3Frame.Generator/` | 自动注册新系统 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 补齐被动触发点。

## 验收标准

1. 近战/远程伤害触发 `OnHit`；死亡触发 `OnDeath`；装备/卸下触发 `OnEquip`/`OnUnequip`；周期按间隔触发。
2. `correctness` 78/78；全量 181/181。
3. `openspec validate complete-ability-passive-triggers --strict` 通过。

## 风险与回滚

- 装备/卸下会遍历拥有者全部技能触发行为；未配置行为的技能无额外开销。回滚删除触发调用与枚举值即可。
