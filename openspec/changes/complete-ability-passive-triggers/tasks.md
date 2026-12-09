# 任务：complete-ability-passive-triggers

## 0. 提案

- [x] 0.1 上一轮只覆盖伤害被动
- [x] 0.2 用户要求补齐其余触发点

## 1. 实施

- [x] 1.1 `AbilityBehaviorTrigger` 增加 5 个值
- [x] 1.2 Builder 与 `Periodic` 入口
- [x] 1.3 `AbilityPeriodicState` 与周期系统
- [x] 1.4 `OnHit` / `OnDeath` 触发系统
- [x] 1.5 装备/卸下挂钩
- [x] 1.6 回归 `ABILITY-passive-other-triggers`

## 2. 验证

- [x] 2.1 `correctness` 78/78
- [x] 2.2 Debug/Release 全量 181/181
- [x] 2.3 `openspec validate complete-ability-passive-triggers --strict`
