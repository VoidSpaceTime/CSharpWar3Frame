# gameplay-event-catalog Specification

## Purpose

TBD - created by archiving change add-core-gameplay-event-catalog. Update Purpose after archive.

## Requirements

### Requirement: 核心玩法事件统一登记、单次广播与清理

核心玩法生命周期事件 SHALL 由确定性 ECS 流程在权威状态变化点创建独立事件实体，登记到 `EventTypeRegistry`、挂 `TriggerEventMarker`，由 `EventCleanupSystem` 统一清理；事实 MUST 只广播一次，失败/被拒绝操作 MUST NOT 广播。`GameplayEvents.Emit` MUST 要求 Sync 上下文。触发驱动的施法/Buff/派生链路 MUST 透传递增 `chainDepth` 并使 `TriggerSystem` 的 `MaxDepth` 生效；同帧多次打断 MUST 保留较深链深。

#### Scenario: 事件进入触发器并清理
- **WHEN** 任一核心事件被产生且注册了对应 `TriggerSpec`
- **THEN** 事件实体携带正确 `eventTypeId/source/target/chainDepth`；普通事件当 tick 被 `TriggerSystem` 匹配，随后由 `EventCleanupSystem` 清理；触发扫描期间新产生的事件留待下一 tick 交付与清理（沿用既有 skipCurrentCleanup 契约）

#### Scenario: 失败操作不广播
- **WHEN** 无效施法请求、失败装备、无效物品使用或占用槽位技能挂载等被拒绝
- **THEN** 不创建对应事件实体

#### Scenario: 异步上下文拒绝公开广播
- **WHEN** 在 Async 上下文调用 `GameplayEvents.Emit`
- **THEN** 抛出 `InvalidOperationException`，Store 中不新增事件实体

#### Scenario: 触发链深上限生效
- **WHEN** `CastFinishedEvent` 的触发规则再次调用 `Cast` 动作形成循环，施法效果经 `OnEffect` 替换 Buff 触发 `BuffRemovedEvent` 再触发 `Cast`，或经 Buff 自然到期/DoT 周期伤害、弹道过期、地面区域周期伤害/区域反应、吸血或反射派生请求、触发打断/击杀/移动替换或施法替换、控制 Buff 眩晕打断、施法目标死亡、技能删除或 companion 清理、生命/物品消耗、致死伤害触发后续事件与规则
- **THEN** `CastRequest/CastState`、效果实体、子效果与请求实体透传递增 `chainDepth`，Buff 实体、弹道/区域/死亡事件、打断事件与 OnInterrupted 效果、派生治疗/伤害/物品事件继承来源链深（同帧多次打断/移动保留较深值）；事件深度超过 `TriggerChainRules.MaxDepth` 后规则与被动门禁不再匹配，链停止

### Requirement: 施法生命周期事件

系统 SHALL 在施法流程产生 `CastStartedEvent`、`CastCommittedEvent`、`CastFinishedEvent`、`CastInterruptedEvent`，字段包含 `caster`/`ability`/`targetUnit`/`targetX`/`targetY`。

#### Scenario: 正常施法与提交
- **WHEN** 单位接受有效 `CastRequest` 并完成前摇提交效果后正常结束
- **THEN** 依次产生一次 `CastStartedEvent`、`CastCommittedEvent`、`CastFinishedEvent`

#### Scenario: 打断与替换
- **WHEN** 施法在提交前被打断，或被另一技能的 `CastRequest` 替换
- **THEN** 产生一次 `CastInterruptedEvent`，且该次流程不再产生 `CastFinishedEvent`

### Requirement: 物品生命周期事件

系统 SHALL 产生 `ItemPickedEvent`、`ItemEquippedEvent`、`ItemUnequippedEvent`（含 `dropped` 标志）与 `ItemUsedEvent`，反映物品从地面到槽位、使用与离开装备/槽位的成功事实。`ItemUnequippedEvent` 覆盖 `Detach`（含转移/销毁/单位回收，`dropped=false` 除落地外）与 `UnequipToInventory`（`dropped=false`）。

#### Scenario: 地面拾取与装备
- **WHEN** 地面物品被成功拾取并挂载到单位槽位
- **THEN** 产生 `ItemPickedEvent` 与 `ItemEquippedEvent`，字段包含单位、物品与槽位

#### Scenario: 卸下/落地与使用
- **WHEN** 已装备物品调用 `UnequipToInventory`、随后卸下并落地，或物品使用请求校验通过
- **THEN** 分别产生 `ItemUnequippedEvent(dropped=false)`、`ItemUnequippedEvent(dropped=true)` 与 `ItemUsedEvent`

### Requirement: 单位、Buff 与槽位技能生命周期事件

系统 SHALL 产生 `UnitBornEvent`、`UnitRebornEvent`、`UnitPooledEvent`、`UnitUnpooledEvent`、`BuffRemovedEvent`（含移除原因）与槽位技能的 `AbilityGrantedEvent`/`AbilityRemovedEvent`，仅在对应状态转换成功时广播一次；阻塞失败挂载不发技能事件；非槽位 companion 技能不在本批事件范围。Buff 移除事件覆盖主动移除、替换、清除、到期、光环消失与单位销毁属性回收。

#### Scenario: 创建、复活与入池出池
- **WHEN** 框架成功创建原生单位、复活等待完成、成功入池或成功出池
- **THEN** 分别产生对应事件一次

#### Scenario: Buff 移除原因与槽位技能授予移除
- **WHEN** Buff 到期、被主动移除、被新 Buff 替换、被清除或在单位销毁属性回收时移除，或槽位技能成功挂载/移除
- **THEN** `BuffRemovedEvent` 携带正确 `reason` 与单位/ buffId；技能事件携带单位与技能实体；失败/占用槽位挂载不广播

### Requirement: 核心事件不照搬全量原生事件

核心事件目录 MUST 仅覆盖确定性 ECS 生命周期事实；玩家本地原生事件、UI 事件与对象字段变更事件 SHALL NOT 在本变更中广播。

#### Scenario: 不在本变更范围
- **WHEN** 玩家聊天/选择、UI 焦点、属性字段连续变化发生
- **THEN** 不产生本变更定义的事件
