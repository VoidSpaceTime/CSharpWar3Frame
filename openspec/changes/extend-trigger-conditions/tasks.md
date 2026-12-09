# 任务：extend-trigger-conditions

## 0. 提案

- [x] 0.1 内置条件只有 3 个、动作只有 5 个
- [x] 0.2 用户要求补齐条件/动作库

## 1. 实施

- [x] 1.1 条件 4–8：HasBuff / HealthBelow / HealthAbove / TargetIsDead / TargetIsAlive
- [x] 1.2 动作 6–9：RemoveBuff / PurgeDebuffs / Kill / InterruptCast
- [x] 1.3 `TriggerConditions` / `TriggerActions` 工厂
- [x] 1.4 注册校验补充
- [x] 1.5 `KillUnit` 透传触发链深
- [x] 1.6 回归 `TRIGGER-condition-library` / `TRIGGER-action-library`

## 2. 验证

- [x] 2.1 `correctness` 81/81
- [x] 2.2 Debug/Release 全量 184/184
- [x] 2.3 `openspec validate extend-trigger-conditions --strict`
