# item-lifecycle Specification

## Purpose

规定物品生命周期中的状态转换与消耗语义：物品在背包/装备/地面/销毁流程之间的归属与 Tag 变化、消耗品在施法生效点消耗、以及销毁必须走受控请求链路。地面视觉与拾取细节见 `item-ground`，property/属性贡献与触发事件不在本能力范围。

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
