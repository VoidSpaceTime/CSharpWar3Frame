## ADDED Requirements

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
