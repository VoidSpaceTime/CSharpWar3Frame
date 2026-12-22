# aura-domain Specification

## Purpose

统一"范围内持续施加 Buff"的领域模型：发射器实体用 `AuraAnchor`（中心）、`AuraShape`（半径）、`AuraFilter`（目标筛选）、`AuraPayload`（Buff 与数值/时长公式）、`AuraPolicy`（刷新节奏）描述作用范围与效果，由 `AuraBinder` 统一执行成员差分、每次刷新重算数值与时长、以及离开/结束时的清理。单位光环与地面区域共用这一实现，成员关系记在独立的 `AuraMemberLink` 链实体上，因此同一单位可同时属于多个发射器；同 `buffId` 的 Buff 只保留一个实例，重叠发射器不会互相删除。`duration > 0` 时离开后按剩余时间到期，`<= 0` 时离开即移除。

## Requirements

### Requirement: 光环与地面区域共用发射器模型

“范围内持续施加” SHALL 使用同一组发射器组件表达：`AuraAnchor`（中心）、`AuraShape`（半径）、`AuraFilter`（目标筛选）、`AuraPayload`（Buff 与数值/时长公式）、`AuraPolicy`（刷新节奏）。地面区域 SHALL 以自身 `Position` 作为几何中心，同时使用创建来源的施法者作为目标阵营关系 owner；单位光环 SHALL 继续以 owner 作为几何中心和关系 owner。成员关系 SHALL 记在独立的 `AuraMemberLink` 链实体上，同一单位 MUST 能同时属于多个发射器。发射器刷新 MUST 在系统查询循环之外执行。

#### Scenario: 地面区域影响敌方
- **WHEN** 地面区域由单位 A 创建，单位 B 位于区域内且与 A 敌对
- **THEN** `EnemyAlive` 筛选命中 B，区域建立成员链接并施加 Buff
- **AND** 区域中心仍取地面区域自身 Position

#### Scenario: 重复刷新
- **WHEN** 已为成员的发射器再次刷新
- **THEN** 成员链与 Buff 实例数量不变，数值按当前公式结果更新

#### Scenario: 单位进入范围
- **WHEN** 发射器首次刷新且单位位于半径内并带有 `UnitLifeState`
- **THEN** 建立成员链实体并施加对应 Buff

### Requirement: 刷新时重算数值与时长
每次刷新 SHALL 重新解析 `AuraPayload.value` 与 `AuraPayload.duration`（支持公式与兜底值），因此施法者升级或属性变化 MUST 在下一轮刷新生效。数值变化时 SHALL 更新 Buff 的 `ModifyValue` 并打 `AttrDirty`；数值未变化 MUST NOT 打脏。

#### Scenario: 施法者升级
- **WHEN** 发射器的数值公式依赖技能等级，施法者升级后再次刷新
- **THEN** 目标 Buff 的数值更新为新等级结果，且只存在一个 Buff 实例

### Requirement: 离开范围按 duration 语义处理

AuraPayload 的解析 duration 大于 0 时，单位离开范围 SHALL 移除成员关系，Buff SHALL 保留并由时长系统自然到期；原永久实例在离开时得到正时长 SHALL 启动倒计时。小于或等于 0 时，目标仍在发射器覆盖范围内 SHALL 将运行时 Buff 视为永久存活，离开且没有其它相同 `(buffId, attrTypeId)` 发射器覆盖时 SHALL 删除该实例并打 `AttrDirty`，MUST NOT 修改其它属性上的同名实例。

#### Scenario: 零时长区域 Buff 留在范围内
- **WHEN** 目标持续位于 duration 为 0 的区域内，并经过 Duration/Buff 生命周期系统
- **THEN** 成员链接和 Buff 仍存在
- **AND** 目标离开且无其它覆盖者后 Buff 被删除

#### Scenario: 永久 Buff 离开
- **WHEN** 单位为成员且 duration 解析为 0，随后离开半径
- **THEN** 成员关系被移除，Buff 被删除

#### Scenario: 有时长 Buff 离开
- **WHEN** duration 解析为 5 秒，单位离开半径
- **THEN** 成员关系被移除，Buff 保留并开始倒计时

#### Scenario: 重叠发射器
- **WHEN** 两个相同 `(buffId, attrTypeId)` 发射器同时覆盖一个单位，单位只离开其中一个
- **THEN** Buff 保留；直到最后一个覆盖者也不覆盖时才按 duration 语义处理

#### Scenario: 离开时公式变号
- **WHEN** 最后一个覆盖结束时，时长公式相对于前次刷新从正转为非正，或从非正转为正
- **THEN** 前者删除对应的限时 Buff，后者为原永久实例启动有限倒计时

### Requirement: Aura 成员进入与离开广播事件

当 `AuraPolicy.emitMembershipEvents` 为 true 时，`AuraBinder` SHALL 在单位成为成员、离开范围、以及发射器释放时分别创建 `AuraEnteredEvent` / `AuraExitedEvent` 事件实体，并挂 `TriggerEventMarker`（`source` = 发射器的关系 owner，无 owner 时为 `default`；`target` = 成员单位）。重复刷新 MUST NOT 重复广播。未开启该策略时 MUST NOT 产生事件。事件实体 SHALL 由 `EventCleanupSystem`（order 132）统一清理。

#### Scenario: 单位进入
- **WHEN** 开启成员事件的发射器首次把单位纳入范围
- **THEN** 产生一个 `AuraEnteredEvent`，携带发射器与单位

#### Scenario: 重复刷新
- **WHEN** 单位已在成员集合中
- **THEN** 重复刷新不产生新的进入事件

#### Scenario: 离开与释放
- **WHEN** 单位离开范围，或发射器被释放
- **THEN** 各产生一个 `AuraExitedEvent`，未开启事件时不产生任何事件

### Requirement: 死亡或入池成员退出光环并回收永久 Buff
`AuraBinder` 在选择成员时 SHALL 跳过 `UnitHelper.IsDead` 为 true 的单位（含死亡与池内单位）。这些单位 MUST 从发射器成员集合移除；当没有其他同 `buffId` 发射器覆盖时，其永久 Buff SHALL 被删除。复活且仍在范围内时 SHALL 重新加入成员并重新获得 Buff。

#### Scenario: 成员死亡
- **WHEN** 光环/地面区域成员死亡
- **THEN** 成员关系与永久 Buff 被移除

#### Scenario: 池内单位
- **WHEN** 单位入池（isAlive=false）后仍处于区域范围
- **THEN** 同样退出成员集合并回收永久 Buff

#### Scenario: 复活仍在范围内
- **WHEN** 单位复活且仍在发射器范围内
- **THEN** 重新成为成员并获得 Buff
