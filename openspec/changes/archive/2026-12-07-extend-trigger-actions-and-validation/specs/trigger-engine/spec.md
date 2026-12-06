## ADDED Requirements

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
