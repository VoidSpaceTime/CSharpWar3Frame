## ADDED Requirements

### Requirement: 事件监听系统默认节拍与顺序契约

读取事件实体的监听系统 SHALL 使用 `SystemKind.Interval` 注册，`order` MUST 小于 `EventCleanupSystem` 的 132，且 MUST NOT 实现 `ITimedSystem` 声明正间隔（使用 Root 默认节拍）。监听系统 SHALL 显式标记 `[EventListenerSystem]`；违反契约的系统 MUST 在声明位置报编译错误且不生成注册。

#### Scenario: 默认节拍监听系统

- **WHEN** 框架系统带 `[EventListenerSystem]` 且注册为 `SystemKind.Interval`、order < 132、未实现 `ITimedSystem`
- **THEN** 生成器正常生成注册，系统与 `EventCleanupSystem` 使用同一 Root 节拍并先于清理执行

#### Scenario: 自定义间隔被拒绝

- **WHEN** 带 `[EventListenerSystem]` 的系统实现 `ITimedSystem` 或注册为 `SystemKind.Immediate`
- **THEN** 生成器在声明位置报错，且不生成该系统注册

#### Scenario: 清理边界或之后被拒绝

- **WHEN** 带 `[EventListenerSystem]` 的系统 order ≥ 132
- **THEN** 生成器在声明位置报错，且不生成该系统注册
