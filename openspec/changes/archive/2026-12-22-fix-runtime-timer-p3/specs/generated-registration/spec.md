## ADDED Requirements

### Requirement: Immediate 系统不得声明计时接口

`SystemKind.Immediate` 系统 SHALL NOT 实现 `ITimedSystem`。SystemGenerator SHALL 对此类框架系统在声明位置报错 `WFGEN003`，且 MUST NOT 为其生成注册调用。需要独立计时节拍的框架系统 SHALL 注册为 `SystemKind.Interval`，由 `ITimedSystem.Interval` 或 `TimedSystemRoot` 显式间隔决定执行频率。

#### Scenario: Immediate 系统实现 ITimedSystem

- **WHEN** 框架内标注 `[SystemRegister(SystemKind.Immediate, ...)]` 的系统实现 `ITimedSystem`
- **THEN** 生成器在声明位置报 `WFGEN003` 错误且消息包含 `ITimedSystem`
- **AND** 生成的系统注册不包含该系统

#### Scenario: Interval 系统声明 Interval

- **WHEN** 框架系统注册为 `SystemKind.Interval` 并实现 `ITimedSystem` 返回正间隔
- **THEN** 生成器生成不带显式间隔的 `Root.Add(new X())`，由 `TimedSystemRoot` 读取 `Interval`
