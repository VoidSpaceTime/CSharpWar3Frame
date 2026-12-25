## ADDED Requirements

### Requirement: 事件监听系统注册诊断

`SystemGenerator` SHALL 对带 `[EventListenerSystem]` 的框架类型校验：必须同时带 `[SystemRegister(SystemKind.Interval, order)]`、`order < 132`、不实现 `ITimedSystem`；校验失败 MUST 在类型声明位置报错并跳过注册生成。`[EventListenerSystem]` 仅允许框架程序集内的 `BaseSystem` 子类使用。

#### Scenario: 缺少系统注册

- **WHEN** 类型标注 `[EventListenerSystem]` 但未标注 `[SystemRegister]`
- **THEN** 生成器在声明位置报错，且不生成注册

#### Scenario: 合法事件监听系统

- **WHEN** 类型同时标注 `[EventListenerSystem]` 与合法的 `[SystemRegister(SystemKind.Interval, 126)]`
- **THEN** 生成器正常输出 `Root.Add(new X())` 注册
