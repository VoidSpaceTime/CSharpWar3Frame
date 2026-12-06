# item-lifecycle Specification

## Purpose

TBD - created by archiving change consume-item-on-cast. Update Purpose after archive.

## Requirements

### Requirement: 消耗品在施法生效点消耗
物品带有 `isConsumable` 时，其 companion ability 施法到达生效点（扣费后、触发 `OnEffect` 前）SHALL 创建受控销毁请求。施法在前摇阶段被打断或取消时 MUST NOT 消耗物品；已进入 `ItemDestroyPending` 的物品 MUST NOT 重复消耗。非消耗品 MUST NOT 因施法产生销毁请求。

#### Scenario: 生效点消耗
- **WHEN** 消耗品发起施法并到达生效点
- **THEN** 产生一条 `ItemDestroyRequest`，物品进入既有受控销毁流程

#### Scenario: 前摇打断不消耗
- **WHEN** 消耗品的施法在前摇阶段被打断
- **THEN** 不产生销毁请求，物品保留

#### Scenario: 非消耗品不消耗
- **WHEN** `isConsumable` 为 false 的物品完成施法
- **THEN** 不产生销毁请求
