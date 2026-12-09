# 任务：add-ability-passive-damage-triggers

## 0. 提案

- [x] 0.1 确认 OnOwnerDamaged/OnOwnerDealDamage 无触发点
- [x] 0.2 用户要求做技能被动触发

## 1. 实施

- [x] 1.1 `AbilityBehaviorBuilder` 两个入口
- [x] 1.2 `AbilitySpecBuilder` 两个入口
- [x] 1.3 `AbilityPassiveTriggerSystem`（DamageEvent → 拥有者行为）
- [x] 1.4 回归 `ABILITY-passive-damage-triggers`

## 2. 验证

- [x] 2.1 `correctness` 77/77
- [x] 2.2 Debug/Release 全量 180/180
- [x] 2.3 `openspec validate add-ability-passive-damage-triggers --strict`
