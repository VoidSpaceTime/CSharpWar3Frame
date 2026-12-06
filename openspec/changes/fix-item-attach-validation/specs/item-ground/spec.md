## MODIFIED Requirements

### Requirement: 丢弃、直接装备与销毁都必须先清理地面视觉
从背包或装备丢到地面时，`Detach(dropToGround: true)` SHALL 补 `ItemGroundVisual` 与 `ItemCreateNativeRequest`。`Attach` / `EquipToUnit` / `BeginDestroy` / `ItemCompanionDeferredDeleteSystem` 在物品仍在地面且 `visual.effect` 有效时，MUST 先拆特效再继续。直接装备 SHALL 先校验目标槽位（Store 一致、有效 `ItemBase`、存在 `ItemSlotContainer`、槽位在 `[0, maxSlots)`、槽位空或已是该物品），校验通过后才拆特效；校验失败 MUST NOT 改动 `ItemGroundTag`、`ItemGroundVisual`、`ItemCreateNativeRequest` 或任何归属组件，MUST NOT 产生 `ItemAttachRequest`。

#### Scenario: 丢弃再落地
- **WHEN** 已装备物品调用 `ItemHelper.DropToGround(item, x, y, z)`
- **THEN** 物品回到 `ItemGroundTag` + `Position`，并再次产生 `ItemCreateNativeRequest`，特效重新创建

#### Scenario: 地面物品直接装备
- **WHEN** 地面物品带有效 `visual.effect`、目标槽位可用，并调用 `ItemHelper.EquipToUnit(item, unit, slot)` 或 `Attach`
- **THEN** 先销毁 `visual.effect` 并清引用，再进入装备状态，无句柄泄漏

#### Scenario: 槽位不可用时拒绝装备
- **WHEN** 地面物品的目标槽位越界或已被其他物品占用，并调用 `ItemHelper.EquipToUnit`
- **THEN** 返回 `false`，物品保持 `ItemGroundTag` 与未消费的 `ItemCreateNativeRequest`，视觉引用不变，且不产生 `ItemAttachRequest`

#### Scenario: 销毁地面物品
- **WHEN** 地面物品带有效 `visual.effect`，并调用 `ItemHelper.RequestDestroy(item)`，或进入 `BeginDestroy` / `ItemCompanionDeferredDeleteSystem`
- **THEN** 先销毁 `visual.effect` 并清引用，再删除物品实体，无孤儿特效

## ADDED Requirements

### Requirement: 无效挂载请求不中断同批处理
`ItemLifecycleOperations.Attach` 对状态性失败 SHALL 返回 `false` 而不抛异常：空实体、缺 `ItemBase`、带 `ItemDestroyPendingTag`、目标无 `ItemSlotContainer`、槽位越界、槽位被其他物品占用。跨 `EntityStore` 属调用方错误，SHALL 继续抛异常。`ItemAttachWorkflowSystem` SHALL 删除每条请求并继续处理同批后续请求，MUST NOT 因单条无效请求抛出异常或跳过其余请求。

#### Scenario: 同批先坏后好
- **WHEN** 同一轮存在两条 `ItemAttachRequest`，第一条指向已被占用的槽位，第二条指向另一单位的空槽
- **THEN** 第一条返回 `false` 且物品留在地面，第二条照常挂载，两条请求都被删除，整轮不抛异常
