# 总结：add-ability-preset-library

## 结论

新增两个框架级静态预设库，组合现有 Builder/组件/属性，不调用原生 API、不内置资源路径；仅针对 Polymorph 模型覆盖补充独立 `UnitForm` effect 步骤/组件与 `UnitFormEffectSystem`（不进通用 Buff 数据集）：

- `War3Frame/Src/Helpers/AbilityPreset.cs`：`SingleTargetDamage`、`AreaDamage`、`ProjectileDamage`、`SingleTargetHeal`、`UnitControl`/`AreaControl`（`ControlKind`：Stun/Root/Silence/Disarm）、`Polymorph`（缴械 + 沉默承载模型覆盖 + 减速 + `UnitFormState`）、`ChainLightning`（跳数/衰减/半径/闪电代码/颜色/时长）、`DamageOverTime`、`SelfBuff`、`ChanneledDamage`、`PassiveAttribute`；全部返回 `AbilitySpecBuilder` 可继续链式扩展，核心数值用 `AbilityHelper.*` 属性 ID 与 `AbilityValue.AbilityStat(...)` 支持等级成长，非法参数在构建前抛 `ArgumentException`/`ArgumentOutOfRangeException`。
- `War3Frame/Src/Helpers/AttackPreset.cs`：`ApplyMelee`/`ApplyRanged`/`ApplyChain` 写入 `AttackTypeState`、`AttackChainConfig` 与 `AttackDamage`/`AttackRange`（可选 `AttackInterval`），重复调用幂等覆盖；近战/远程清除旧连锁配置。

## 为组合 Polymorph 补充的独立 ECS 步骤（方案 B）

- 通用 Buff 管线保持纯属性/生命周期语义：`BuffEffectStepSpec`/`ApplyBuffData`/`BuffApplyRequest` 不携带变形字段，`BuffApplyResolveSystem` 不写 `UnitFormState`。
- 新增独立 `EffectStepKind.UnitForm` + `UnitFormEffectStepSpec` + `UnitFormEffectData` + `EffectChainBuilder.UnitForm(attrTypeId, buffId, model, restoreModel)`；新增 `UnitFormEffectSystem`（order 129，位于 BuffApplyResolve 127 之后）消费该 payload；`BuffApplyResolveSystem` 仅在本次请求新建/替换 Buff 时写入 `BuffEffectOrigin.effect`，`UnitFormEffectSystem` 按 `(buffId, attrTypeId)` 查找并校验 `BuffEffectOrigin.effect == 当前效果实体` 后才调用 `UnitFormHelper.Apply`（`ReplaceIfLonger` 拒绝/刷新、同帧长短竞争、跨来源覆盖与同名异属性 Buff 均不会误绑），Buff 到期/驱散由既有 `UnitFormLifecycleSystem` 清理并由 Native 层恢复模型。Polymorph 步骤为 `Buff(disarm)` + `Buff(silence)` + `Buff(slow)` + `UnitForm(:form)`。
- 修复同一效果多个 Buff 步骤互相覆盖：`AbilityEffectHelper.ApplyEffectSpec` 将多个 Buff 步骤收拢进 `ApplyBuffData.buffSteps`，`BuffEffectSystem` 逐条生成 `BuffApplyRequest`（单 Buff 旧路径保持）；直接挂 `ApplyBuffData` 保留 `duration/value` 兜底。
- `AttributeHelper.ComputeAttrValue` 成为属性最终值唯一公式：`AttrCalculationSystem` 与 `AttackPreset` 共用，`AttackPreset` 不再复制公式。
- `ChainLightningEffectStepSpec`/`ChainLightningEffectData`/`EffectChainBuilder.ChainLightning` 增加颜色分量并透传到 `ChainLightningHelper.CreateVisual`/`LightningVisualRequest`。
- `AbilitySpec`/`AbilitySpecBuilder` 增加 `AttributeContribution(...)`，`BuildTo` 写入 `AttributeContributionEntry` 支撑 `PassiveAttribute`；`BuildTo` 对规格与行为列表快照隔离。
- `AbilityHelper.Stat.cs` 增加 `Duration` 属性 ID 供控制/变形/DoT 时长按等级成长。

## 新增回归

`Projects/Regression/AbilityPresetRegression.cs`（5 个用例）：

- 结构/参数校验：所有预设的属性值、目标类型、效果步骤（伤害/治疗/区域/弹道到达/控制属性映射/DoT/引导/被动贡献/变形组合/闪电链）、Builder 可扩展、20 项技能 + 5 项攻击非法参数拒绝。
- 端到端：单体伤害、区域伤害、弹道区域伤害、单体治疗；四种控制 Buff 与 Stun→Pause 原生请求关联；DoT 周期伤害；引导区域伤害；变形组合写入 `UnitFormState`（来源=Buff 实体）、减速生效、到期恢复；闪电链衰减与颜色；被动属性挂槽生效；近战/远程/闪电链攻击预设产出对应伤害与配置覆盖。
- 修复了两个由回归暴露的真实问题：多 Buff 步骤覆盖（仅最后一条生效）与测试中区域效果重复更新导致重复伤害（单次更新验证）。

## 复核修复（reviewer）

- P1 旧 `ApplyBuffData` 直接挂路径的 `duration/value` 兜底：`BuffEffectSystem` 改为传递 fallback，新增直接挂组件的回归。
- P1 合法施法分支无有效目标：`AbilityTargetType` 新增 `Self`，`CastRequestSystem` 将 Self 解析为施法者（不改变 `None` 语义）；`SelfBuff` 使用 Self 并经 `CastRequest` 回归；`ProjectileDamage(radius=0)`/`ChanneledDamage(radius=0)` 改为 Unit 目标并通过真实触发/结算回归；`ProjectileDamage` 拒绝 `Linear` 轨迹并移除用直线射程做轨迹上限（新增 Bezier 射程边缘回归）。
- P1 `.OnEffect` 追加不执行：`AbilitySpecBuilder.OnEffect` 合并进已有 OnEffect 效果链；新增回归验证原伤害与追加治疗同时执行（同类结算步骤仍受单组件承载限制，文档注明）。
- P1 被 `ReplaceIfLonger` 拒绝的变形改写模型：最终由 `UnitFormEffectSystem` 检查当前 `UnitFormState.source` 是否已是目标 Buff 实体并在刷新/拒绝时跳过；新增长后短/短后长/驱散恢复回归。
- P2 旧手工闪电链数据颜色透明：增加 `hasColor` 字段，未显式配置回退白色并回归；P2 成长承诺缩窄到伤害/治疗/半径/时长并补充等级结算回归；`AttackPreset` 无修改器时同步 finalValue 并注明 `attackInterval` 仅写属性；回归用例 finally 恢复 PlayerHelper 镜像与清空空间网格。

## 复验修复（reviewer 第二轮）

- `Self` 目标改为无条件绑定施法者（忽略请求传入的其他单位），不走位；回归覆盖施法者不在原点且显式传入其他单位。
- `ProjectileDamage` 增加由 `range/speed` 推导的独立飞行时限（至少 1 秒，`ProjectileLifetime`），修复移除直线射程上限后追踪弹道可能永不回收；回归覆盖远距离追踪未命中的过期事件。
- `AttackPreset` 切换攻击属性时按当前修改器以 `AttrCalculationSystem` 同公式立即计算 `finalValue`；回归覆盖已有修改器的首击伤害。
- `OnEffect` 合并改为克隆原效果链与行为对象，并合并回调返回的独立 Builder 步骤；回归覆盖返回独立 Builder 与通过 `Behavior(...)` 共享 `EffectSpec` 不被污染。
- 回归 `Isolated` 同时保存/还原每个玩家实体的 `PlayerAllianceState`，不再因 `InitializePlayers` 重置前序用例的联盟状态；回归内验证非默认联盟状态恢复。
- proposal 第 48 行成长口径与 spec/README 同步。
- 方案 B 来源归属修正：`BuffApplyResolveSystem` 仅在本次请求新建/替换 Buff 时写 `BuffEffectOrigin.effect`，`UnitFormEffectSystem` 按 `(buffId, attrTypeId)` 查找并校验来源效果一致后才写形态；回归覆盖同帧短后长/长后短竞争、跨来源覆盖后短变形被拒、同名异属性 Buff 分别清理。

## 复验修复（reviewer 第三轮）

- 弹道飞行时限改为 `EffectFormulaIds.AbilityProjectileLifetime` 公式，发射时按生效后的技能 `Range`/`ProjectileSpeed` 计算（`max(1, Range/ProjectileSpeed*4)` 秒）；回归覆盖射程/弹速 override 后合法目标命中，并加入 `EffectLifecycleSystem`/伤害系统断言过期实体已删除、无 `DamageRequest`、目标未受伤。
- `AbilitySpecBuilder.BuildTo` 对 `AbilitySpec`、`baseValues` 与 `behaviors` 做快照隔离；回归覆盖同一 Builder 两次构建后追加 `OnEffect` 只影响第二次构建。
- 弹道时限公式在最终射程/弹速无效（含被覆盖为 0/NaN/无穷）时返回至少 1 秒兜底时限，并将有效结果钳制在 `[1,600]` 秒；`EffectFormulaRegistry.ResolveFiniteFallback` 只对非有限结果回退安全值，未知公式等配置错误继续抛出（不静默把 maxDistance 归 0 导致无限飞行）；`maxDistance` 公式算出非有限值时写 `ProjectileData.maxDistanceInvalid`，`ProjectileSystem` 在推进轨迹和判定到达前优先送入过期回收（有效配置下仍同帧到达优先）。`NormalizeProjectileDefaults` 改用该入口。新增无 `ProjectileLifetime` 的旧式 `Linear` + NaN `maxDistance` 回归与近距离追踪目标同帧到达不触发伤害的回归。`ProjectileFlowHelper.DestroyProjectileVisual` 改为仅当 `ProjectileVisualOwner.projectile == 当前弹道` 时销毁克隆视觉，首帧过期不误删共享视觉模板；回归覆盖首帧过期模板保留、后续弹道仍能克隆模板视觉。回归覆盖弹速 0、NaN、+Infinity 的到期回收、无伤害请求、无残留，极小弹速 `1e-38` 溢出钳制到 600 秒、公式 `min=0.5` 仍保底 1 秒，以及未知公式配置继续抛出异常。

## 验证

- reviewer 最终复验 verdict：`approve`（无新实质问题；确认 `ability-preset` 5/5、`runtime` 42/42、`correctness` 151/151）。
- SDK Debug 288/288、Release 288/288（多轮全量复跑通过；其中曾出现一次未能复现的偶发失败）。
- `openspec validate add-ability-preset-library --strict` 通过，`--all --strict` 23/23。
- 无真实客户端验证（所有预设仅产出 ECS 状态/请求，原生表现由已客户端验证的 `add-native-combat-projections` 承担）。

## 剩余风险

- `Polymorph` 的模型覆盖依赖 `add-native-combat-projections` 的 `UnitFormState` 投影与新增 `UnitFormEffectSystem`（order 129，位于 BuffApplyResolve 127 后）；真实客户端变形表现此前仅由手动场景覆盖（盾/步兵切换），复杂模型未验证。`UnitFormEffectSystem` 若 Buff 因目标无效/免疫未生成会安全跳过，不创建无来源的永久形态。
- `ProjectileDamage` 不内置弹道模型，调用方需自行追加 `Effect` 视觉步骤或配置；`ProjectileDamage` 拒绝 `Linear`（不触发到达），曲线轨迹不设最大飞行距离（由目标点/单位到达驱动）。
- `Polymorph` 减速率限定 `[0,1)`，`ChainLightning` 衰减限定 `(0,1]`，如后续需要其他数值语义需扩展签名。
- 同一效果内多个同类结算步骤（如追加第二段 Damage）受现有单组件承载限制，仍需用 OnFinished 或独立效果拆分。
