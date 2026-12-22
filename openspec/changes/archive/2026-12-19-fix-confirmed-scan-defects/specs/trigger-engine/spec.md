# Trigger Engine Delta

## MODIFIED Requirements

### Requirement: 触发器内置动作覆盖移除 Buff、驱散、击杀与打断

触发器动作注册表 SHALL 提供内置动作：`RemoveBuff`（移除目标指定 Buff）、`PurgeDebuffs`（清除目标全部减益 Buff）、`Kill`（把目标推进到死亡状态）、`InterruptCast`（给目标挂 `CastInterruptedTag`）。动作 MUST NOT 直接调用 War3 原生 API：`Kill` 只推进 ECS 生命周期并透传触发链深，原生移除由既有系统执行。注册时 MUST 校验 `RemoveBuff` 的 `paramS[0]`。动作在 `TriggerSystem` 扫描后产生的 `UnitDiedEvent` MUST 保留到默认事件系统组的下一次更新，不能被 order 132 的同轮清理删除。

#### Scenario: 触发器 Kill 的死亡事实
- **WHEN** order 131 的触发动作调用 Kill 并创建 UnitDiedEvent
- **THEN** order 132 的同 tick 清理不删除该事件
- **AND** 下一 tick 的 KillRewardSystem、AbilityPassiveDeathSystem 和 TriggerSystem 可以观察它
- **AND** 事件处理后被清理且不重复发奖或触发亡语

#### Scenario: 独立事件清理
- **WHEN** 手工系统树运行事件监听与清理系统，但未注册 TriggerSystem
- **THEN** 普通事件仍被回收，不在下一轮重放

#### Scenario: 击杀
- **WHEN** 触发命中并执行 `Kill()`
- **THEN** 事件目标进入死亡生命周期，死亡事件沿用触发链深

#### Scenario: 移除 Buff
- **WHEN** 触发命中并执行 `RemoveBuff(buffId)`
- **THEN** 事件目标身上的该 Buff 被移除

#### Scenario: 驱散减益
- **WHEN** 触发命中并执行 `PurgeDebuffs()`
- **THEN** 事件目标身上的减益 Buff 被清除

#### Scenario: 打断施法
- **WHEN** 触发命中并执行 `InterruptCast()`
- **THEN** 事件目标获得 `CastInterruptedTag`，由施法/吟唱系统收尾
