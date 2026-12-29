# 总结：add-core-gameplay-event-catalog

## 结论

按“只补核心确定性生命周期事实”的范围新增 15 个 ECS 事件（总计 26 个），全部注册到 `EventTypeRegistry`、附带 `TriggerEventMarker`（eventTypeId/source/target/chainDepth）、由 `EventCleanupSystem` 统一清理，可被 `TriggerSpec` 条件/动作监听；不引入 xlik 全量 eventKind 与对象字段变更事件。

实施后经 reviewer（GPT）与 critic（GPT）多轮审查修复以下问题：施法/效果/Buff 全链路 `chainDepth` 透传与 `MaxDepth` 防循环（含 Buff 自然到期与 DoT 周期伤害、弹道过期、地面区域创建/周期伤害/反应及反应释放旧光环与保留的限时 Buff、吸血/反射派生请求、触发打断/击杀/移动替换/施法替换、控制 Buff（眩晕等）打断与施法目标死亡打断及 OnInterrupted 效果（同帧多次打断/移动保留最深）、技能删除与 companion 清理打断、生命/物品消耗派生请求、`OnUnequip` 被动门禁与被动 16/17 边界、致死伤害到死亡事件与 OnDeath 被动、光环成员事件）、`GameplayEvents.Emit` 同步上下文守卫、单位属性/来源批量回收与 `AbilityHelper.RemoveAbility` 槽位路径的 Buff/技能事件漏发、非槽位技能事件契约、`UnequipToInventory` 事件与 XML 注释、测试覆盖与规格时序说明。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Components/GameplayEvents.cs`（新增） | `GameplayEvents.Emit<T>` 统一创建事件实体并挂 `TriggerEventMarker`（透传 chainDepth，要求 Sync 上下文） |
| `War3Frame/Src/Components/Ability/AbilityEvents.cs`（新增） | `CastStartedEvent`/`CastCommittedEvent`/`CastFinishedEvent`/`CastInterruptedEvent`、`AbilityGrantedEvent`/`AbilityRemovedEvent` |
| `War3Frame/Src/Components/Item/ItemEvents.cs`（新增） | `ItemPickedEvent`/`ItemEquippedEvent`/`ItemUnequippedEvent`（含 `dropped`）/`ItemUsedEvent` |
| `War3Frame/Src/Components/BuffEvents.cs`（新增） | `BuffRemoveReason`（Expired/Removed/Replaced/Purged）、`BuffRemovedEvent` |
| `War3Frame/Src/Components/Unit/UnitLifecycle.cs` | `UnitBornEvent`/`UnitRebornEvent`/`UnitPooledEvent`/`UnitUnpooledEvent` |
| `War3Frame/Src/Components/Trigger/TriggerComponents.cs` | `EventTypeRegistry.RegisterBuiltIn` 登记全部新事件 |
| `War3Frame/Src/Components/Ability/CastState.cs`、`Systems/Ability/CastingSystem.cs`、`Helpers/Trigger/TriggerActionRegistry.cs`、`Systems/Item/ItemUseSystem.cs`、`Helpers/AbilityCostHelper.cs`、`Helpers/CostConditionRegistry.cs`、`Helpers/UnitHelper.cs`、`Helpers/ItemCompanionAbilityHelper.cs` | `CastRequest/CastState` 携带 `chainDepth`；施法事件与动作效果透传链深；Trigger `Cast`/`RemoveBuff`/`PurgeDebuffs`/`InterruptCast` 写入 `NextDepth`，`CastInterruptDepth` 合并取最大并传入打断事件与 OnInterrupted；`Kill`/`Move`/新施法替换/技能删除/companion 清理通过 `PendingCastInterrupt`（自身死亡）、`CastState.targetDeathDepth`（目标死亡写入施法者、最新死亡覆盖、复活重置，尸体回收不丢失）、`MoveChainDepth`（仅走位施法）、`UnbindOwner(chainDepth)` 与按打断类型 + 实际生效/正贡献筛选的控制属性修改器链深继承链深；打断/替换/走位/目标丢失/companion 清理单次发出 Interrupted；消耗扣除透传链深，生命消耗致死与物品消耗销毁继承链深 |
| `War3Frame/Src/Helpers/AbilityEffectHelper.cs`、`Systems/Ability/AbilityPassiveTriggerSystem.cs` | 施法动作效果透传链深；`CreateChildEffect`/`CreateArriveEffect` 继承父效果 `TriggerChain`；被动展开统一按 `MaxDepth` 门禁 |
| `War3Frame/Src/Systems/Item/ItemSystem.cs`、`ItemUseSystem.cs`、`Helpers/ItemHelper.cs` | 物品拾取/装备/卸下（含 `UnequipToInventory`）/使用事件（成功路径）；物品销毁请求透传链深，卸下事件与 OnUnequip 继承 |
| `War3Frame/Src/Systems/Native/UnitCreateNativeSystem.cs`、`Time/TimerTaskSystem.cs`、`Helpers/UnitHelper.cs` | 单位出生/复活/入池/出池事件 |
| `War3Frame/Src/Helpers/BuffHelper.cs`、`Systems/BuffSystem.cs`、`Systems/Ability/AbilityEffectSystems.cs`、`Helpers/AuraBinder.cs`、`Helpers/AttributeHelper.cs`、`Helpers/ModifyHelper.cs` | Buff 移除事件覆盖主动移除/替换/清除/到期/光环消失/单位销毁与来源回收，并透传触发链深；Buff 实体保存链深供自然到期/DoT 周期伤害继承；光环保留的限时 Buff 与成员事件继承发射器/反应链深；地面区域创建/周期伤害/反应链深继承；吸血/反射派生请求与 `DamageContext.chainDepth` 继承 |
| `War3Frame/Src/Helpers/AbilitySlotHelper.cs`、`AbilityHelper.cs` | 槽位技能授予/移除事件；公开 `AbilityHelper.RemoveAbility` 对槽位技能转入槽位移除流程 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 9 条回归（`EVENT-cast-lifecycle`、`EVENT-chain-depth-guard`、`EVENT-cross-domain-chain-depth`、`EVENT-chain-depth-expiry-loop`、`EVENT-chain-depth-derived-events`、`EVENT-chain-depth-tick-postprocess`、`EVENT-chain-depth-interrupt-cost`、`EVENT-item-buff-ability`、`EVENT-unit-lifecycle`，265→274） |
| `README.md` | 使用要点补充核心事件目录说明 |

## 验证

- SDK Debug/Release 全量回归 **274/274**。
- 回归覆盖：施法 Started/Committed/Finished/Interrupted 计数/字段/打断/替换、直接与跨域（Cast→Effect→Buff Replace→BuffRemoved→Trigger）链深递增与 `MaxDepth` 截止、Buff 自然到期循环链深截止、DoT 周期伤害与吸血/反射派生请求链深继承、弹道过期/地面区域周期伤害/区域反应替换与旧光环立即释放及限时保留到期/致死 `UnitDiedEvent` 与 OnDeath 门禁继承链深、触发打断与施法替换打断/同帧多次打断/移动取最大、眩晕 Buff 与控制打断（含走位阶段、只归因实际生效/有 ModifyValue 正贡献且实际打断的类型，免疫/缴械/PureTag/Tick/被拒绝的短时刷新/叠层已满/无贡献变化的永久刷新不归因）、Kill 目标死亡打断（多次死亡以最新为准、同一 CastingSystem 更新内刷新施法快照不覆盖刚写入的目标死亡深度、尸体回收/复活后仍正确）、替换 Move 抢先在到达前保留深度且普通前摇不受 Move 影响、技能删除/companion 解绑消费挂起打断与移动深度、生命消耗致死/费用复查失败清理残留、已死目标重复 Kill 不改写深度（含 Trigger 先于 Casting 的时序）、物品消耗卸下、OnUnequip 被动门禁与被动 16/17 边界链深继承、物品 Picked/Equipped/Used/Unequipped(`UnequipToInventory` 与落地)/失败不广播、Buff Removed/Replaced/Purged/Expired/单位销毁/来源回收、槽位技能 Granted/Removed 与占用槽位失败/公开 RemoveAbility/非槽位不广播、单位 Pooled/Unpooled/Reborn、`GameplayEvents.Emit` Async 拒绝；`TriggerSpec` 监听 `CastFinishedEvent` 同 tick 触发；`EventCleanupSystem` 清理事件实体；UnitBorn 以 `UnitCreateNativeSystem` 源断言 + 事件类型注册验证（SDK 无原生不可直接触发）。
- 审查代理复核（reviewer + critic）：High/Medium/Low 问题均已修复并复跑回归。
- `openspec validate add-core-gameplay-event-catalog --strict` 与 `--all --strict` 通过。

## 剩余风险

- `UnitBornEvent` 仅在框架原生创建成功时发出；WE 预置实体 adoption 不发 Born（保持“框架创建”语义一致）。
- 非槽位技能（如物品 companion）不广播 AbilityGranted/AbilityRemoved；槽位路径完整。
- 无触发上下文的系统/Helper 直发事件链深为 0；触发驱动的施法/Buff 链路已透传链深。`BuffHelper.ApplyBuff/RemoveBuff/PurgeDebuffs` 增加可选链深参数：普通调用源码兼容，但既有方法组绑定到固定参数数量委托（如 `Action<Entity, string> f = BuffHelper.RemoveBuff;`）需同步调整，且不承诺旧程序集二进制兼容（地图工程随框架重新编译）。
- 未执行真实客户端验证（本次为纯事件契约扩展，未改原生路径；可由后续地图/客户端场景覆盖）。
