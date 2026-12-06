# 任务：add-aura-membership-events

## 0. 提案

- [x] 0.1 用户要求继续阶段 4 后再进入 effect

## 1. 实施

- [x] 1.1 新增 `AuraEnteredEvent` / `AuraExitedEvent` 并登记 `EventTypeRegistry`
- [x] 1.2 `AuraPolicy.emitMembershipEvents`（默认关闭）
- [x] 1.3 `AuraBinder` 在进入/离开/释放时广播事件
- [x] 1.4 回归：`AURA-membership-events`

## 2. 验证

- [x] 2.1 Debug/Release 全量 152/152
- [x] 2.2 `openspec validate add-aura-membership-events --strict`
