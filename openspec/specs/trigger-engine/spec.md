# trigger-engine Specification

## Purpose

以 ECS 数据驱动方式实现全局触发器：系统与原生产生的事件实体（`TriggerEventMarker` + 具体事件组件）作为唯一输入，规则实体（`TriggerSpec` + `TriggerRuntime`）按事件类型索引匹配，经过策略门禁与条件树后，由动作注册表生成既有 Request/Command。事件实体的消费窗口为 1 tick，由 `EventCleanupSystem` 统一清理；动作禁止直接调用 War3 原生 API。本能力同时约束事件标记必须携带 `source`/`target` 参与者、内置动作只写 ECS 意图、规则在注册时校验配置、以及触发链深度上限（16）以阻止连锁无限扩散。

## Requirements

### Requirement: 事件标记携带统一参与者字段
带 `TriggerEventMarker` 的事件实体 SHALL 在创建时填写 `eventTypeId`、`source` 与 `target`。`source` MUST 表示行为发起者（攻击者、伤害来源、击杀者等），没有明确发起者时 MUST 为 `default`；`target` MUST 表示事件受体或主体（被攻击者、被伤害者、死者、控制跳变单位、升级单位等）。触发器条件 `SourceIs` / `TargetIs` SHALL 直接读取这两个字段，MUST NOT 按事件类型分支读取事件组件。规则与事件 MUST 位于同一 `EntityStore`，`TriggerSystem` 的规则索引 SHALL 使用本 tick 事件所属 store。

#### Scenario: 死亡事件的 TargetIs 命中
- **WHEN** 创建 `UnitDiedEvent` 事件实体，标记填写 `source`=击杀者、`target`=死者，并注册 `.OnEvent<UnitDiedEvent>().When(TargetIs(死者))` 规则
- **THEN** 规则命中并执行动作

#### Scenario: 死亡事件的 SourceIs 命中
- **WHEN** 同一事件标记填写 `source`=击杀者，规则条件为 `SourceIs(击杀者)`
- **THEN** 规则命中并执行动作

#### Scenario: 新增事件类型无需改条件层
- **WHEN** 新事件类型通过 `EventTypeRegistry.Register<T>()` 登记，并在创建时填写 `source` / `target`
- **THEN** `SourceIs` / `TargetIs` 直接可用，不要求修改 `TriggerConditionRegistry`

### Requirement: 触发器内置动作覆盖移动与施法
触发器动作注册表 SHALL 提供内置动作 `Move` 与 `Cast`，两者 MUST 只写 ECS 意图组件，MUST NOT 调用原生 API。`Move` SHALL 对事件主体（`TriggerEventMarker.target`）写 `MoveCommand`，参数为 `paramF[0]=目标 x`、`paramF[1]=目标 y`、`paramF[2]=到达半径`。`Cast` SHALL 对事件发起者（`TriggerEventMarker.source`）写 `CastRequest`，参数为 `paramE[0]=技能实体`、`paramE[1]=目标单位（可选）`、`paramF[0..1]=目标坐标`。主体或发起者为空时动作 SHALL 跳过且不抛异常。

#### Scenario: 死亡事件驱动移动
- **WHEN** 规则匹配死亡事件并执行 `TriggerActions.Move(x, y, radius)`
- **THEN** 死者实体获得 `MoveCommand`，坐标与到达半径与配置一致，未发生原生调用

#### Scenario: 伤害事件驱动施法
- **WHEN** 规则匹配事件并执行 `TriggerActions.Cast(ability, target)`
- **THEN** 事件发起者获得 `CastRequest`，携带该技能与目标，由施法系统按既有流程消费

### Requirement: 触发器规则在注册时校验配置
`TriggerHelper.Register` SHALL 在创建规则实体前校验：策略参数（`Cooldown` 非负、`Count` 为正）、条件与动作 id 已注册、内置条件/动作参数长度满足约定。校验失败 MUST 抛 `ArgumentException` 且 MUST NOT 创建规则实体。自定义条件/动作（id ≥ 100）仅校验是否已注册。

#### Scenario: 内置动作缺参数
- **WHEN** 注册规则时使用 `BuffApply` 动作但未提供 `paramS[0]` 或 `paramF[0..3]`
- **THEN** `Register` 抛 `ArgumentException`，`TriggerSpec` 实体不被创建

#### Scenario: 未注册的条件 id
- **WHEN** 规则的 `conditionId` 非 0 且未在 `TriggerConditionRegistry` 注册
- **THEN** `Register` 抛 `ArgumentException`，规则不生效

### Requirement: 触发链深度有上限
触发器动作创建的请求实体 SHALL 携带 `TriggerChain.depth`，其值 MUST 为触发事件标记的 `chainDepth` 加 1。结算系统（伤害、治疗、Buff）创建下一跳事件时 SHALL 把请求的 `TriggerChain.depth` 写入事件标记的 `chainDepth`；系统或原生直接产生的事件 MUST 为 0。`TriggerSystem` SHALL 跳过 `chainDepth > TriggerChainRules.MaxDepth`（16）的事件，不匹配任何规则，该事件仍由 `EventCleanupSystem` 清理。规则级 `Count` / `Cooldown` 语义 MUST NOT 因本约束改变。

#### Scenario: 深度传递
- **WHEN** 深度为 3 的 `DamageEvent` 命中含 `Damage` 动作的规则
- **THEN** 动作创建的 `DamageRequest` 携带 `TriggerChain.depth = 4`；结算后产生的事件标记 `chainDepth = 4`

#### Scenario: 超过上限不再扩散
- **WHEN** 事件标记 `chainDepth` 大于 `MaxDepth`
- **THEN** 该事件不触发任何规则、不产生新请求，并在本轮清理后消失

#### Scenario: 正常玩法不受影响
- **WHEN** 连锁深度在 0–2 之间（常规技能与一次触发器追加效果）
- **THEN** 规则按原有策略与条件正常触发

### Requirement: 触发器内置条件覆盖 Buff、生命与生死状态
触发器条件注册表 SHALL 提供内置条件：`HasBuff`（目标存在指定 buffId）、`HealthBelow` / `HealthAbove`（目标生命百分比低于/高于阈值）、`TargetIsDead` / `TargetIsAlive`（目标死亡/存活）。注册时 MUST 校验必要参数：`HasBuff` 需要 `paramS[0]`，生命阈值需要 `paramF[0]`；缺参数 MUST 抛出 `ArgumentException`。

#### Scenario: 目标带指定 Buff
- **WHEN** 事件目标身上存在 `HasBuff` 指定的 buffId
- **THEN** 条件命中

#### Scenario: 生命阈值
- **WHEN** 事件目标生命百分比低于/高于配置阈值
- **THEN** 对应条件命中

#### Scenario: 生死状态
- **WHEN** 事件目标已死亡或仍存活
- **THEN** `TargetIsDead` 或 `TargetIsAlive` 命中

### Requirement: 触发器内置动作覆盖移除 Buff、驱散、击杀与打断

触发器动作注册表 SHALL 提供内置动作：`RemoveBuff`（移除目标指定 Buff）、`PurgeDebuffs`（清除目标全部减益 Buff）、`Kill`（把目标推进到死亡状态）、`InterruptCast`（给目标挂 `CastInterruptedTag`）。动作 MUST NOT 直接调用 War3 原生 API：`Kill` 只推进 ECS 生命周期并透传触发链深，原生移除由既有系统执行。注册时 MUST 校验 `RemoveBuff` 的 `paramS[0]`。动作在 `TriggerSystem` 扫描后产生的 `UnitDiedEvent` MUST 保留到默认事件系统组的下一次更新，不能被 order 132 的同轮清理删除。

#### Scenario: 触发器 Kill 的死亡事实
- **WHEN** order 131 的触发动作调用 Kill 并创建 UnitDiedEvent
- **THEN** order 132 的同 tick 清理不删除该事件
- **AND** 下一 tick 的 KillRewardSystem、AbilityPassiveDeathSystem 和 TriggerSystem 可以观察它
- **AND** 事件处理后被清理且不重复发奖或触发亡语

#### Scenario: 独立事件清理
- **WHEN** 手工系统树运行事件监听与清理系统，但未注册 TriggerSystem
- **THEN** 普通事件仍被回收，不在下一轮重放

#### Scenario: 击杀
- **WHEN** 触发命中并执行 `Kill()`
- **THEN** 事件目标进入死亡生命周期，死亡事件沿用触发链深

#### Scenario: 移除 Buff
- **WHEN** 触发命中并执行 `RemoveBuff(buffId)`
- **THEN** 事件目标身上的该 Buff 被移除

#### Scenario: 驱散减益
- **WHEN** 触发命中并执行 `PurgeDebuffs()`
- **THEN** 事件目标身上的减益 Buff 被清除

#### Scenario: 打断施法
- **WHEN** 触发命中并执行 `InterruptCast()`
- **THEN** 事件目标获得 `CastInterruptedTag`，由施法/吟唱系统收尾

### Requirement: Builder 规则必须显式声明事件范围

通过 `TriggerSpecBuilder` 注册规则时，调用方 SHALL 显式调用 `OnEvent<T>()` 或 `OnAnyEvent()` 声明事件范围。两者均未调用时，`Build()` MUST 抛 `InvalidOperationException`，`TriggerHelper.Register` MUST NOT 创建规则实体。显式调用 `OnAnyEvent()` 时仍注册为匹配全部事件类型（`eventTypeId = 0`）。

#### Scenario: 未声明事件范围

- **WHEN** 使用 `TriggerSpecBuilder` 配置规则但未调用 `OnEvent<T>()` 或 `OnAnyEvent()`，随后调用 `Build()` 或 `TriggerHelper.Register`
- **THEN** 抛 `InvalidOperationException`
- **AND** 不创建 `TriggerSpec` 规则实体

#### Scenario: 显式匹配全部事件

- **WHEN** 配置规则时调用 `OnAnyEvent()`
- **THEN** 规则成功注册且 `eventTypeId = 0`，可匹配全部事件
