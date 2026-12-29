# 提案：常用技能与攻击预设模板库

## 元信息

- **Change ID**：`add-ability-preset-library`
- **提案等级**：`light`（新增公开 Helper 契约 + 规格 delta + 回归）
- **状态**：待用户审核批准（已按原生投影依赖拆分调整）
- **创建**：2026-12-29
- **来源**：xlik 差距补齐计划第 3 项
- **前置依赖**：`add-native-combat-projections`（控原生投影、闪电链连线、变形模型）

## Why

框架已有完整的 `AbilitySpecBuilder` / `EffectChainBuilder`、弹道、控制 Buff、DoT、地面区域与攻击模拟能力，但每次写新地图技能都要重复抄同样的默认配置：目标筛选、伤害/治疗数值、冷却/射程/耗蓝、弹道到达回调、控制 Buff ID、DoT tick 间隔、引导 tick、被动属性贡献，以及近战/远程/闪电链攻击类型的组件与属性组合。

现有 `Projects/test/Scripts/Template/Ability.cs` 只是示例/验证模板，不是框架级可复用预设库。新增预设库后，地图只需用少量参数生成 80% 常见技能骨架，再在返回的 Builder 上追加自定义步骤，少抄样板、少踩默认值坑。

## What Changes

新增两个框架级 Helper 静态类（不调用原生 API；仅针对 Polymorph 模型覆盖与被动贡献补充独立 ECS 步骤/组件与 `UnitFormEffectSystem`，其余组合现有 Builder 与现成组件）：

### 1. `War3Frame/Src/Helpers/AbilityPreset.cs`（技能预设）

每个方法返回已配置好的 `AbilitySpecBuilder`，调用方可继续链式追加 `Name`、`OnEffect` 额外步骤或自定义数值，再 `BuildTo(ability, level)`。核心数值为必填或显式默认，不猜测玩法平衡。

| 预设 | 目标类型 | 组合内容 |
|---|---|---|
| `SingleTargetDamage(templateName, damage, damageType, range, cooldown, manaCost, castPoint, backswing)` | Unit | `Range`/`CooldownDuration`/`ManaCost`/`CastPoint`/`Backswing` + `OnEffect Damage` |
| `AreaDamage(templateName, damage, damageType, radius, range, cooldown, manaCost, castPoint, backswing)` | Point | 同上 + `Area(EnemyAlive, Radius)` + `Damage` |
| `ProjectileDamage(templateName, damage, damageType, radius, speed, trajectoryType, range, cooldown, manaCost, castPoint, backswing)` | Point | Projectile + `OnProjectileArrive`：`radius > 0` 走 `Area(EnemyAlive)` 伤害，否则单体 `Damage`；使用 `ProjectileSpeed`/`ArrivalThreshold`/`Radius` 属性 |
| `SingleTargetHeal(templateName, heal, range, cooldown, manaCost, castPoint, backswing)` | Unit | `HealAmount` + `OnEffect Heal` |
| `UnitControl(templateName, control, duration, range, cooldown, manaCost, castPoint, backswing)` | Unit | `ControlKind`：`Stun`/`Root`/`Silence`/`Disarm`；前三种写入现有控制属性（`Stun` 走暂停+可选眩晕特效，`Root` 投影移速 0，`Silence` 原生禁用施法），`Disarm` 写 `NoAttack` 走现有 `DzUnitDisableAttack`；`ReplaceIfLonger` |
| `AreaControl(templateName, control, duration, radius, range, cooldown, manaCost, castPoint, backswing)` | Point | `Area(EnemyAlive)` + 对应控制步骤 |
| `Polymorph(templateName, polymorphModel, restoreModel, duration, slowPercent, range, cooldown, manaCost, castPoint, backswing)` | Unit | 组合 `NoAttack` 缴械 Buff + `Silence` Buff + `MoveSpeed` 减速 Buff + 独立 `UnitForm` 效果步骤（`UnitFormState` 来源绑定 `:form` Buff 实体，由 `add-native-combat-projections` 投影）；`restoreModel` 必填；变形期间禁攻与沉默（视觉 UI 后续） |
| `ChainLightning(templateName, damage, damageType, jumps, decay, radius, range, cooldown, manaCost, castPoint, backswing, lightningCode, lightningColor, lightningDuration)` | Unit | 复用 `add-native-combat-projections` 的 ECS 链式结算与 `LightningVisualRequest`；预设只写链式效果请求，不直接调用 `AddLightningEx` |
| `DamageOverTime(templateName, duration, tickValue, tickInterval, range, cooldown, manaCost, castPoint, backswing)` | Unit | `DoT` 便捷步骤（`templateName:dot`，`tickActionId="DealDamage"`） |
| `SelfBuff(templateName, buffId, duration, attrTypeId, modifyType, value, cooldown, backswing)` | Self | 自身 `Buff` 增益（施法时绑定施法者），默认 `RefreshDuration` |
| `ChanneledDamage(templateName, duration, tickInterval, damage, damageType, range, cooldown, manaCost, castPoint, backswing)` | Point | `Channel(duration, tickInterval)` + `OnChannelTick` 单体或点目标伤害 |
| `PassiveAttribute(templateName, attrTypeId, modifyType, value)` | None | 非槽位被动属性贡献：写入 `AbilityBase` + `AttributeContributionEntry`，供 `AbilitySlotHelper` 挂载 |

`UnitControl`/`AreaControl` 使用 `ControlKind` 枚举（`Stun` / `Root` / `Silence`），不拼接字符串控制 ID。

参数约定：

- `templateName`/`buffId` 非空；`damage`/`heal`/`radius`/`duration`/`tickInterval`/`speed` 等必须为正；`cooldown`/`manaCost`/`castPoint`/`backswing` 允许 0；非法参数抛 `ArgumentException`/`ArgumentOutOfRangeException`。
- 预设只负责标准骨架与默认 `EnemyAlive` 筛选；不内置任何贴图/音效/特效模型路径（避免绑定具体资源），由调用方追加 `Effect(...)` 或传入可选 `stunEffectModel` / `lightningCode` / 变形模型参数。
- `Polymorph` 必须显式给出 `polymorphModel` 与 `restoreModel`；缺失时抛参数异常。`ChainLightning` 的闪电代码/颜色/时长由参数传入，缺省值由调用方或后续配置决定，不在 Helper 内硬编码资源路径。
- 伤害、治疗、半径、控制/变形时长等数值使用 `AbilityHelper.*` 属性 ID 与 `AbilityValue.AbilityStat(...)`，覆盖对应 `LevelValue` 后仍可按等级成长；DoT 每跳伤害、`SelfBuff` 贡献值与 `PassiveAttribute` 贡献值为固定数值。调用方可在返回 Builder 上追加 `Experience`/`MaxLevel`/额外 `OnEffect` 步骤（同触发点合并进同一效果链；同类结算步骤仍受单组件承载限制）。
- 预设内部创建的 Buff/DOT ID 采用 `${templateName}:...` 前缀，避免不同技能间冲突。
- 实现补充（不调用原生 API；为组合型效果补充独立 ECS 步骤/组件）：`Polymorph` 的模型覆盖不进入通用 Buff 字段，而是在 `EffectChainBuilder` 增加独立 `UnitForm(attrTypeId, buffId, model, restoreModel)` 步骤（`EffectStepKind.UnitForm` + `UnitFormEffectStepSpec` + `UnitFormEffectData`），由新增 `UnitFormEffectSystem`（order 129，位于 BuffApplyResolve 127 之后）消费：以指定 `(buffId, attrTypeId)` 且带 `BuffEffectOrigin.effect == 当前效果实体` 的 Buff 实体为来源调用 `UnitFormHelper.Apply`（仅本次效果实际新建/替换的 Buff 才写入 `BuffEffectOrigin`；`ReplaceIfLonger` 拒绝/刷新、同帧长短竞争与跨来源覆盖均按来源标记判断，不推断当前形态；到期/驱散由现有 `UnitFormLifecycleSystem` 收敛）；通用 `BuffEffectStepSpec`/`ApplyBuffData`/`BuffApplyRequest` 不再携带变形字段；同一效果多个 Buff 步骤收拢到 `ApplyBuffData.buffSteps` 逐条生成请求（替代单 Buff 字段覆盖，旧直接挂 `ApplyBuffData` 仍保留 `duration/value` 兜底）。`AbilitySpecBuilder` 增加 `AttributeContribution` 供 `PassiveAttribute` 写入 `AttributeContributionEntry`，`OnEffect` 同触发点改为克隆并合并进同一效果链（同时合并回调返回的独立 Builder 步骤，不修改共享 `Behavior(...)` 规格）。`EffectChainBuilder.ChainLightning` 增加颜色分量参数并透传到 `LightningVisualRequest`（未显式配置颜色的旧数据回退白色）。`AbilityTargetType` 增加 `Self` 成员并由 `CastRequestSystem` 解析为施法者目标，使 `SelfBuff` 正常生效（不改变既有 `None` 目标语义）；`ProjectileDamage`/`ChanneledDamage` 在 `radius = 0` 时使用 Unit 目标并拒绝 `Linear` 轨迹的弹道预设；`ProjectileDamage` 为弹道设置独立飞行时限（`EffectFormulaIds.AbilityProjectileLifetime`：发射时按技能最终 `Range`/`ProjectileSpeed` 计算 `max(1, Range/ProjectileSpeed*4)` 秒并钳制在 `[1, 600]` 秒有限区间；最终射程或弹速无效（含被覆盖为 0、NaN、无穷）时仍返回至少 1 秒兜底时限；弹道飞行解析只对非有限结果回退安全值，未知公式等配置错误继续抛出而不静默移除回收条件；`maxDistance` 公式算出非有限值时标记 `ProjectileData.maxDistanceInvalid`，在推进轨迹和判定到达之前直接进入过期回收，保留有效配置下的同帧到达优先规则；弹道视觉清理仅销毁 `ProjectileVisualOwner` 指向当前弹道的克隆视觉，不误删共享视觉模板），防止追踪弹道永不回收且随射程/弹速成长更新。`AbilitySpecBuilder.BuildTo` 对 `AbilitySpec` 与行为列表做快照隔离，避免同一 Builder 多次构建后追加 `OnEffect` 串改已构建技能。新增 `AttributeHelper.ComputeAttrValue` 作为属性最终值唯一公式，`AttrCalculationSystem` 与 `AttackPreset` 共用；`AttackPreset` 切换攻击属性时按当前修改器用该共享函数同步计算 `finalValue`，保证首击立即读到新值。
- 技能/攻击预设只操作 ECS 状态与请求组件；眩晕暂停/特效、Root 移速、闪电连线、变形模型、缴械原生开关由 `add-native-combat-projections` 的 Native 层负责。

### 2. `War3Frame/Src/Helpers/AttackPreset.cs`（攻击预设）

在现有 `AttackSimulationSystem` 与单位属性/组件上封装三种攻击形态，供单位模板初始化或运行时切换：

| 预设 | 写入内容 |
|---|---|
| `ApplyMelee(unit, damage, range, ...)` | `AttackTypeState = Melee` + 攻击属性（`AttackDamage`、`AttackRange` 等现有属性） |
| `ApplyRanged(unit, damage, range, ...)` | `AttackTypeState = Ranged` + 攻击属性；远程弹道由 `AttackSimulationSystem` 既有路径创建 |
| `ApplyChain(unit, damage, range, maxJumps, decay, ...)` | `AttackTypeState = Chain` + `AttackChainConfig { maxJumps, decay }` + 攻击属性 |

攻击预设只写 ECS 状态/属性，不直接调用 War3 原生攻击设置，不新增系统；覆盖写入现有组件/属性，重复调用幂等。攻击速度/弹道模型等未由现有攻击模拟支持的项不在本变更范围。

### 3. 文档与回归

- 新增 `Projects/Regression/AbilityPresetRegression.cs`：覆盖每个预设生成的必填属性、目标类型、效果步骤（伤害/治疗/控制/DoT/引导/被动/弹道到达）、非法参数拒绝、Builder 可继续扩展、攻击预设写入与覆盖幂等；复用现有技能施法/伤害/Buff/弹道测试系统做端到端验证。
- `README.md` 使用要点补一段预设库示例。
- 不改现有 `Projects/test/Scripts/Template/Ability.cs` 示例模板。

## Non-Goals

- 不新增新的技能机制（多段弹道、召唤、变形、护盾池、连锁治疗等）；只用现有 `EffectChainBuilder`/`AbilitySpecBuilder` 能力组合。
- 不内置具体模型、图标、音效、特效资源路径；不读取 SLK/对象数据。
- 不自动注册为 `[AbilityTemplate]`，不占用全局模板名；由地图/项目在自己的模板类中调用预设 Builder。
- 不改施法、伤害结算、弹道、Buff、控制、攻击模拟系统语义。
- 不做技能提示文本/UI 展示（后续 `add-object-data-tooltips`/`add-ui-interaction-controls` 负责）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 `Src/Helpers/AbilityPreset.cs`、`Src/Helpers/AttackPreset.cs`；组合型效果新增 `EffectStepKind.UnitForm`/`UnitFormEffectData`/`BuffEffectOrigin`/`UnitFormEffectSystem`（order 129）与 `AttributeHelper.ComputeAttrValue` 共享公式；既有 Buff/Builder 管线按方案 B 调整 |
| `War3Frame.Generator/` | 不影响：不新增模板特性/生成器输入；`UnitFormEffectSystem` 通过现有 `[SystemRegister]` 自动注册 |
| `FrameBuild/` | 不影响：无新项目、无新依赖、无构建脚本变化 |
| `CSharpWar3Frame/` | 不影响：CLI 入口不感知 Helper 预设 |
| `Projects/Regression/` | 新增预设库回归文件与用例；其余测试不受影响 |
| `Projects/test/` | 不影响：示例模板保持原样，可后续按需改用预设 |
| `README.md` / 规格 | 新增能力规格与使用说明 |

## 验收标准

1. SDK Debug/Release 全量回归通过（现有 274 回归之外新增预设回归，总数以实施后为准），覆盖每个预设的属性/效果/目标类型/默认值、非法参数拒绝、返回 Builder 可继续扩展。
2. 至少对代表性预设做端到端执行验证：单体重伤、区域伤害、弹道区域伤害、眩晕/定身/缴械控制、DoT、引导伤害、被动属性、变形组合、闪电链、近战/远程/闪电链攻击预设进入现有系统后产生预期 `DamageRequest`/`HealRequest`/`Buff`/控制属性/攻击结果；原生投影部分按 `add-native-combat-projections` 规定验证。
3. 预设不调用任何 War3 原生 API；不改变既有示例模板行为；原生依赖全部经 `add-native-combat-projections` 的 ECS 状态/请求组件接入。
4. `openspec validate add-ability-preset-library --strict` 通过。

## 风险与回滚

- 预设参数较多，若签名设计不当后续使用别扭：保持所有核心数值显式、返回原始 Builder 可继续扩展；不追求覆盖所有变体。
- 默认筛选/默认控制 ID 可能不符合个别地图（如需要友军/敌军混合），地图可直接追加 customize；后续按需新增重载，不破坏已有签名。
- 回滚：删除两个 Helper 文件、回归与文档条目；不影响运行时核心。
