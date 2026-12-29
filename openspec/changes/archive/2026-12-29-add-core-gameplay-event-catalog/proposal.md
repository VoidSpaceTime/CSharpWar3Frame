# 提案：核心玩法生命周期事件目录

## 元信息

- **Change ID**：`add-core-gameplay-event-catalog`
- **提案等级**：`light`（新增公开事件契约 + 规格 delta + 回归）
- **状态**：待用户审核批准
- **创建**：2026-12-29
- **来源**：xlik 对比 P0-3（核心事件目录）；用户确认“先做核心的，后面有需求再补”，不照搬 xlik 118 个 eventKind

## Why

事件是跨域解耦（施法/物品/单位/Buff/技能 ↔ 触发器/UI/统计/任务）的必要通道。当前已有 11 个 ECS 事件（伤害/治疗/Buff 应用/控制状态/攻击/死亡/升级/技能升级/弹道过期/光环进入离开）+ `TriggerSpec`，但缺关键生命周期节点：施法阶段、物品生命周期、单位出生/复活/入池、Buff 移除、技能授予/移除。

只补**确定性 ECS 流程产生的核心离散事实**，不为每个字段变化广播，不桥接全部玩家的本地原生事件；每个新增事件都有明确产生点、只广播一次、进入 `EventTypeRegistry` 与 `TriggerEventMarker`，由 `EventCleanupSystem` 统一清理。

## What Changes

新增 15 个核心事件（定义在对应领域组件文件，`EventTypeRegistry.RegisterBuiltIn` 登记）：

| 领域 | 事件 | 字段 | 产生点（权威状态变化） |
|---|---|---|---|
| 施法 | `CastStartedEvent` | caster, ability, targetUnit, targetX, targetY | `CastRequestSystem` 接受有效请求并建立 `CastState`（直接施法或走位施法） |
| 施法 | `CastCommittedEvent` | caster, ability, targetUnit, targetX, targetY | 施法前摇完成且效果提交成功（`TryCommitEffect` / 零施法路径首次提交） |
| 施法 | `CastFinishedEvent` | caster, ability | 施法/引导正常结束（`FinishCast` 或引导完成进入正常收尾） |
| 施法 | `CastInterruptedEvent` | caster, ability | 施法/引导/走位施法被打断或取消（含新施法替换、死亡、控制、目标丢失等） |
| 物品 | `ItemPickedEvent` | unit, item, slotIndex | 地面物品拾取并成功挂载（`Attach` 前具 `ItemGroundTag` 的成功路径） |
| 物品 | `ItemEquippedEvent` | unit, item, slotIndex | 物品成功挂载/装备（`ItemLifecycleOperations.Attach` 首次装备成功） |
| 物品 | `ItemUnequippedEvent` | unit, item, slotIndex, dropped | 物品从槽位卸下（`Detach`，`dropped` 表示落地） |
| 物品 | `ItemUsedEvent` | unit, item | `ItemUseSystem` 校验通过并创建物品施法请求 |
| 单位 | `UnitBornEvent` | unit | 框架原生创建成功（`UnitCreateNativeSystem` 写回 `UnitNative`） |
| 单位 | `UnitRebornEvent` | unit | 死亡复活等待结束回到存活（`TimerTaskSystem` 复活完成） |
| 单位 | `UnitPooledEvent` | unit | `UnitHelper.RequestPool` 成功进入 Pooled |
| 单位 | `UnitUnpooledEvent` | unit | `UnitHelper.AcquirePooled` 成功从池取出为 Alive |
| Buff | `BuffRemovedEvent` | unit, buffId, reason | Buff 实体移除：`Expired` / `Removed` / `Replaced` / `Purged` |
| 技能 | `AbilityGrantedEvent` | unit, ability | 槽位技能成功装配到单位（`AbilitySlotHelper` 挂载成功） |
| 技能 | `AbilityRemovedEvent` | unit, ability | 槽位技能从单位移除（`AbilitySlotHelper` 移除成功路径） |

同时：
- 新增枚举 `BuffRemoveReason`（Expired / Removed / Replaced / Purged）；物品事件字段用 `Entity`（道具/单位/槽位索引/bool）。`ItemUnequippedEvent.dropped=true` 表示落地；`UnequipToInventory` 发 `dropped=false`，销毁/转移/单位回收路径也发 `dropped=false`（表示离开装备/槽位/归属）。
- 触发链深度透传：`CastRequest`/`CastState` 携带 `chainDepth`（`TriggerActionRegistry.Cast` 写入 `NextDepth(ctx)`，`ItemUseSystem` 从请求实体链深传递）；`BuffHelper.ApplyBuff/RemoveBuff/PurgeDebuffs` 接受可选 `chainDepth`，触发动作传入 `NextDepth(ctx)`；因此 `TriggerSystem` 的 `MaxDepth` 保护对施法与 Buff 新事件生效。无触发上下文的系统/Helper 事件使用深度 0。
- 每个事件实体同时写入 `TriggerEventMarker`（`eventTypeId`、`source`、`target`、`chainDepth` 按现有规则从触发请求/链深度传递）；无来源的事件 source 为 default。
- Buff 移除事件覆盖主动移除、替换、清除、到期、光环消失与单位销毁时的属性清理回收。
- 不新增系统 order，不改变 `TriggerSystem`(131)/`EventCleanupSystem`(132) 边界；事件由现有领域系统在结构变更安全处创建。
- 回归：新增事件产生点、字段、失败不广播、`EventTypeRegistry`/`TriggerEventMarker` 可触发 `TriggerSpec`、清理、链深上限与不重复广播断言；SDK 全量通过。

## Non-Goals

- 不复制 xlik 的完整 eventKind 目录；不加入 `classBeforeChange/AfterChange`、仓库/货币、天气/时间、UI 焦点等事件。
- 不新增玩家本地原生事件桥（聊天/选择/命令/区域/可破坏物等）——后续按地图需要单独立项。
- 非槽位技能（如物品 companion ability）暂不广播 `AbilityGrantedEvent`/`AbilityRemovedEvent`，保持槽位技能事件契约。
- 不改触发器条件/动作/策略框架，不改事件清理边界与链深上限。
- 不把每帧连续状态变化做成事件（连续状态继续用组件查询/脏标记）。

## Impact

| 区域 | 影响 |
|---|---|
| 组件/事件定义文件（`Components/Ability`、`Item`、`Unit`、`Buff`、`Trigger`） | 新增事件结构与枚举 |
| 领域系统/Helper（`CastingSystem`、`ItemSystem/ItemUseSystem`、`UnitCreateNativeSystem`、`TimerTaskSystem`、`UnitHelper`、`BuffSystem/BuffHelper`、`AbilitySlotHelper`） | 在权威状态变化点发事件 |
| `EventTypeRegistry` | 登记 15 个新事件 |
| `Projects/Regression` | 新增事件回归断言 |
| `README.md`/规格 | 事件目录说明 |

## 验收标准

1. SDK Debug/Release 全量回归通过（274/274），覆盖每个新增事件的字段、单次广播、触发器监听、清理与直接/跨域/派生事件链深上限。
2. 被拒绝的请求/失败操作（无效 CastRequest、失败装备、无效物品使用、占用槽位技能挂载等）不产生对应事件；同一操作不重复广播。
3. 公开广播入口 `GameplayEvents.Emit` 在 Async 上下文拒绝；施法→效果→Buff→触发链路透传链深。
4. 现有 11 个事件行为与事件清理/触发器顺序不回归。
5. `openspec validate add-core-gameplay-event-catalog --strict` 通过。

## 风险与回滚

- 事件增加实体创建/回收开销：只覆盖离散生命周期，不覆盖字段变更；后续用性能基线观察。
- 施法中断/完成路径较多，实现时必须统一收口到共享函数，避免重复或漏发事件；回归覆盖直接施法、走位施法、引导、替换与打断。
- 回滚：移除新增事件、产生点、注册与回归。
