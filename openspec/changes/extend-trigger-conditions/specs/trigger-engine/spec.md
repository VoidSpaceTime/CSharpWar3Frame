## ADDED Requirements

### Requirement: 触发器内置条件覆盖 Buff、生命与生死状态
触发器条件注册表 SHALL 提供内置条件：`HasBuff`（目标存在指定 buffId）、`HealthBelow` / `HealthAbove`（目标生命百分比低于/高于阈值）、`TargetIsDead` / `TargetIsAlive`（目标死亡/存活）。注册时 MUST 校验必要参数：`HasBuff` 需要 `paramS[0]`，生命阈值需要 `paramF[0]`；缺参数 MUST 抛出 `ArgumentException`。

#### Scenario: 目标带指定 Buff
- **WHEN** 事件目标身上存在 `HasBuff` 指定的 buffId
- **THEN** 条件命中

#### Scenario: 生命阈值
- **WHEN** 事件目标生命百分比低于/高于配置阈值
- **THEN** 对应条件命中

#### Scenario: 生死状态
- **WHEN** 事件目标已死亡或仍存活
- **THEN** `TargetIsDead` 或 `TargetIsAlive` 命中

### Requirement: 触发器内置动作覆盖移除 Buff、驱散、击杀与打断
触发器动作注册表 SHALL 提供内置动作：`RemoveBuff`（移除目标指定 Buff）、`PurgeDebuffs`（清除目标全部减益 Buff）、`Kill`（把目标推进到死亡状态）、`InterruptCast`（给目标挂 `CastInterruptedTag`）。动作 MUST NOT 直接调用 War3 原生 API：`Kill` 只推进 ECS 生命周期并透传触发链深，原生移除由既有系统执行。注册时 MUST 校验 `RemoveBuff` 的 `paramS[0]`。

#### Scenario: 移除 Buff
- **WHEN** 触发命中并执行 `RemoveBuff(buffId)`
- **THEN** 事件目标身上的该 Buff 被移除

#### Scenario: 驱散减益
- **WHEN** 触发命中并执行 `PurgeDebuffs()`
- **THEN** 事件目标身上的减益 Buff 被清除

#### Scenario: 击杀
- **WHEN** 触发命中并执行 `Kill()`
- **THEN** 事件目标进入死亡生命周期，死亡事件沿用触发链深

#### Scenario: 打断施法
- **WHEN** 触发命中并执行 `InterruptCast()`
- **THEN** 事件目标获得 `CastInterruptedTag`，由施法/吟唱系统收尾
