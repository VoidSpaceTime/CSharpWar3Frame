# ability-preset-library Specification

## Purpose

定义框架级技能与攻击预设库的行为契约：`AbilityPreset` 以作者期 Builder 组合生成常用技能骨架，`AttackPreset` 幂等地写入近战/远程/闪电链攻击形态；组合型效果使用独立 ECS 步骤由系统消费，属性最终值公式统一由 `AttributeHelper.ComputeAttrValue` 提供。

## Requirements

### Requirement: 技能预设组合现有 Builder 且不新增运行时语义

技能预设 SHALL 以 `War3Frame.Helpers` 命名空间中的静态 Helper 提供，返回已配置的 `AbilitySpecBuilder`，组合现有 Builder 与组件/属性；MUST NOT 调用 War3 原生 API。每个预设 MUST 对非法参数抛出参数异常。伤害、治疗、半径、控制/变形时长等数值 MUST 使用 `AbilityHelper.*` 属性 ID 与 `AbilityValue.AbilityStat(...)` 支持等级成长；DoT 每跳伤害、`SelfBuff` 贡献值与 `PassiveAttribute` 贡献值为固定数值。

#### Scenario: 单目标伤害预设
- **WHEN** 地图以名称、伤害、射程、冷却、耗蓝调用单目标伤害预设并 `BuildTo`
- **THEN** 技能为 Unit 目标，具备 `DamageAmount`/`Range`/`CooldownDuration`/`ManaCost` 等属性与一个 `OnEffect` 伤害步骤，返回 Builder 仍可追加额外行为步骤

#### Scenario: 区域与弹道预设
- **WHEN** 地图调用区域伤害或弹道伤害预设
- **THEN** 区域预设生成 `Area(TargetFilter.EnemyAlive)` + 伤害步骤；弹道预设生成弹道与到达回调：`radius > 0` 为 Point 目标并在到达后区域伤害，`radius = 0` 为 Unit 目标并在到达后单体伤害；不支持到达结算的 `Linear` 轨迹 MUST 被拒绝；弹道不设置直线射程作为累计轨迹上限，但 MUST 有独立飞行时限（发射时按技能最终 `Range`/`ProjectileSpeed` 计算 `max(1, Range/ProjectileSpeed*4)` 秒并钳制在有限区间 `[1,600]`；最终射程或弹速无效（如被覆盖为 0/NaN/无穷）时 MUST 返回至少 1 秒兜底时限）；弹道飞行更新解析到非有限结果时 MUST 回退安全值而不抛异常，以便追踪未命中或异常属性时仍能过期回收；未知公式等配置错误 MUST 继续抛出而不得静默回退为 0 上限；`maxDistance` 公式返回非有限值时 MUST 在推进轨迹和判定到达之前使该弹道进入过期回收而不是变为无限飞行（有效配置下仍保留同帧到达优先于其他过期条件）；弹道清理 MUST 只销毁归属当前弹道的克隆视觉（`ProjectileVisualOwner.projectile == 弹道`），首帧/中途过期不得销毁共享视觉模板，后续弹道仍可克隆该模板；且射程/弹速成长后合法目标仍能命中

#### Scenario: 控制与 DoT 预设
- **WHEN** 地图调用控制预设（眩晕/定身/沉默/缴械）或 DoT 预设
- **THEN** 控制预设生成对应控制 Buff 步骤且使用独占时长语义；眩晕/定身/沉默/缴械分别映射现有 Stun/Root/Silence/NoAttack 属性并由原生投影层处理暂停、移速、施法锁定与禁用攻击；DoT 预设生成 `tickActionId = "DealDamage"` 的周期性 Buff，Buff ID 以模板名前缀隔离，不同模板互不覆盖

#### Scenario: 变形与闪电链预设
- **WHEN** 地图调用变形预设（提供目标模型与恢复模型）或闪电链预设（提供跳数/衰减/闪电样式）
- **THEN** 变形预设生成缴械 Buff、沉默 Buff、移速修正 Buff 与独立 `UnitForm` 效果步骤，由 `UnitFormEffectSystem` 以 `:form` Buff 实体为来源写 `UnitFormState`，缺少恢复模型时拒绝参数；`ReplaceIfLonger` 被更长变形拒绝或同 Buff 刷新时 MUST NOT 改写当前模型，驱散/到期后清理形态；闪电链预设只生成 ECS 链式效果请求与 `LightningVisualRequest`，不直接调用原生 `AddLightningEx`/`DzSetUnitModel`，未显式配置颜色的手工数据保持默认白色

#### Scenario: 引导与被动属性预设
- **WHEN** 地图调用引导伤害预设或被动属性预设
- **THEN** 引导预设设置 `Channel` 时长/间隔并生成 `OnChannelTick` 伤害步骤：`radius > 0` 为 Point 目标区域伤害，`radius = 0` 为 Unit 目标单体伤害；被动预设写入 `AbilityBase` 与 `AttributeContributionEntry`，挂载后按属性贡献层生效；`SelfBuff` 使用 `AbilityTargetType.Self`，施法时 MUST 无条件绑定施法者为目标单位并原地施放（忽略请求传入的其他单位，不走位）

#### Scenario: 预设效果链追加
- **WHEN** 调用方在预设 Builder 上再次追加 `OnEffect(...)`
- **THEN** 步骤合并进同一效果链并随原效果一起执行；回调返回独立 Builder 时其步骤同样并入；合并 MUST 克隆原效果链与行为对象，不修改通过 `Behavior(...)` 共享给其他技能的 `EffectSpec`；同一 Builder 多次 `BuildTo` 时 MUST 对规格/行为列表做快照隔离，后续追加只影响之后构建的技能（同一效果内同类结算步骤仍受单组件承载限制）

#### Scenario: 非法参数拒绝
- **WHEN** 预设收到空模板名/空 Buff ID 或非正的伤害、半径、时长、间隔、速度等参数
- **THEN** 立即抛出参数异常，不创建技能或副作用

### Requirement: 组合型效果使用独立 ECS 步骤与共享属性公式

组合型效果 SHALL 使用独立 effect 步骤/组件并由系统消费，不得把专用玩法字段塞进通用 Buff 数据集；通用 `BuffEffectStepSpec`/`ApplyBuffData`/`BuffApplyRequest` MUST 保持纯属性/生命周期语义。属性最终值公式 MUST 由 `AttributeHelper.ComputeAttrValue` 唯一提供，`AttrCalculationSystem` 与 `AttackPreset` 共用，不得复制第二份公式。

#### Scenario: 变形走独立步骤
- **WHEN** 预设需要同时施加 Buff 与 `UnitFormState` 模型覆盖
- **THEN** 使用 `EffectStepKind.UnitForm` → `UnitFormEffectData` → `UnitFormEffectSystem`，以本次效果实际新建/替换（`BuffEffectOrigin.effect == 当前效果` 且匹配 `(buffId, attrTypeId)`）的 Buff 实体为来源写 `UnitFormState`；`ReplaceIfLonger` 拒绝/刷新/同帧竞争不得改写当前模型，不得绑到同名异属性 Buff；通用 Buff 步骤/请求不携带模型字段

#### Scenario: 共享属性公式
- **WHEN** `AttackPreset` 在已有修改器的单位上切换攻击属性，或 `AttrCalculationSystem` 重算属性
- **THEN** 两者调用同一个 `AttributeHelper.ComputeAttrValue` 计算 flat/percent/final，结果一致且无第二份公式实现

### Requirement: 攻击预设写入现有攻击形态状态

攻击预设 SHALL 通过现有单位属性与 `AttackTypeState`/`AttackChainConfig` 配置近战、远程、闪电链攻击形态；MUST NOT 调用原生攻击设置 API，重复应用 MUST 幂等覆盖既有攻击类型与配置。

#### Scenario: 攻击形态配置
- **WHEN** 单位调用近战、远程或闪电链攻击预设并传入伤害/射程等参数
- **THEN** 单位获得对应 `AttackTypeState`、攻击属性（按当前修改器以 `AttrCalculationSystem` 同公式立即计算 finalValue，切换后首击即读到新值），切回近战/远程清除 `AttackChainConfig`，闪电链额外写入 `maxJumps` 与 `decay`；`attackInterval` 仅写入属性，当前攻击流程未读取它、不改变攻速；现有 `AttackSimulationSystem` 按对应形态产生近战伤害、远程弹道或衰减连锁伤害

### Requirement: 预设不绑定具体资源与默认模板注册

预设 MUST NOT 内置具体模型/贴图/音效路径，MUST NOT 自动注册为全局 `[AbilityTemplate]`；地图可在自有模板中调用预设 Builder 并追加视觉、额外效果与等级经验配置。

#### Scenario: 资源与模板独立性
- **WHEN** 地图通过预设创建技能并追加自己的 `Effect` 视觉步骤
- **THEN** 预设产物不包含任何固定资源路径，也不占用或覆盖 `AbilityTemplate` 全局注册表
