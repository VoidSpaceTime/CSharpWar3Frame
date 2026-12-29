## ADDED Requirements

### Requirement: 技能预设组合现有 Builder 且不新增运行时语义

技能预设 SHALL 以 `War3Frame.Helpers` 命名空间中的静态 Helper 提供，返回已配置的 `AbilitySpecBuilder`，只组合现有 `AbilitySpecBuilder` / `EffectChainBuilder` / 现成组件与属性；MUST NOT 新增系统、组件、事件或调用 War3 原生 API。每个预设 MUST 对非法参数抛出参数异常，且 MUST 使用 `AbilityHelper.*` 属性 ID 与 `AbilityValue.AbilityStat(...)` 使数值可按等级成长。

#### Scenario: 单目标伤害预设
- **WHEN** 地图以名称、伤害、射程、冷却、耗蓝调用单目标伤害预设并 `BuildTo`
- **THEN** 技能为 Unit 目标，具备 `DamageAmount`/`Range`/`CooldownDuration`/`ManaCost` 等属性与一个 `OnEffect` 伤害步骤，返回 Builder 仍可追加额外行为步骤

#### Scenario: 区域与弹道预设
- **WHEN** 地图调用区域伤害或弹道伤害预设
- **THEN** 区域预设生成 `Area(TargetFilter.EnemyAlive)` + 伤害步骤；弹道预设生成弹道与到达回调，命中后按半径选择区域伤害或单体伤害

#### Scenario: 控制与 DoT 预设
- **WHEN** 地图调用控制预设（眩晕/定身/沉默/缴械）或 DoT 预设
- **THEN** 控制预设生成对应控制 Buff 步骤且使用独占时长语义；眩晕/定身/沉默/缴械分别映射现有 Stun/Root/Silence/NoAttack 属性并由原生投影层处理暂停、移速、施法锁定与禁用攻击；DoT 预设生成 `tickActionId = "DealDamage"` 的周期性 Buff，Buff ID 以模板名前缀隔离，不同模板互不覆盖

#### Scenario: 变形与闪电链预设
- **WHEN** 地图调用变形预设（提供目标模型与恢复模型）或闪电链预设（提供跳数/衰减/闪电样式）
- **THEN** 变形预设生成 Silence Buff、移速修正与 `UnitFormState` ECS 状态，缺少恢复模型时拒绝参数；闪电链预设只生成 ECS 链式效果请求与 `LightningVisualRequest`，不直接调用原生 `AddLightningEx`/`DzSetUnitModel`

#### Scenario: 引导与被动属性预设
- **WHEN** 地图调用引导伤害预设或被动属性预设
- **THEN** 引导预设设置 `Channel` 时长/间隔并生成 `OnChannelTick` 伤害步骤；被动预设写入 `AbilityBase` 与 `AttributeContributionEntry`，挂载后按属性贡献层生效

#### Scenario: 非法参数拒绝
- **WHEN** 预设收到空模板名/空 Buff ID 或非正的伤害、半径、时长、间隔、速度等参数
- **THEN** 立即抛出参数异常，不创建技能或副作用

### Requirement: 攻击预设写入现有攻击形态状态

攻击预设 SHALL 通过现有单位属性与 `AttackTypeState`/`AttackChainConfig` 配置近战、远程、闪电链攻击形态；MUST NOT 调用原生攻击设置 API，重复应用 MUST 幂等覆盖既有攻击类型与配置。

#### Scenario: 攻击形态配置
- **WHEN** 单位调用近战、远程或闪电链攻击预设并传入伤害/射程等参数
- **THEN** 单位获得对应 `AttackTypeState`、攻击属性，闪电链额外写入 `maxJumps` 与 `decay`；现有 `AttackSimulationSystem` 按对应形态产生近战伤害、远程弹道或衰减连锁伤害

### Requirement: 预设不绑定具体资源与默认模板注册

预设 MUST NOT 内置具体模型/贴图/音效路径，MUST NOT 自动注册为全局 `[AbilityTemplate]`；地图可在自有模板中调用预设 Builder 并追加视觉、额外效果与等级经验配置。

#### Scenario: 资源与模板独立性
- **WHEN** 地图通过预设创建技能并追加自己的 `Effect` 视觉步骤
- **THEN** 预设产物不包含任何固定资源路径，也不占用或覆盖 `AbilityTemplate` 全局注册表
