## ADDED Requirements

### Requirement: Builder 规则必须显式声明事件范围

通过 `TriggerSpecBuilder` 注册规则时，调用方 SHALL 显式调用 `OnEvent<T>()` 或 `OnAnyEvent()` 声明事件范围。两者均未调用时，`Build()` MUST 抛 `InvalidOperationException`，`TriggerHelper.Register` MUST NOT 创建规则实体。显式调用 `OnAnyEvent()` 时仍注册为匹配全部事件类型（`eventTypeId = 0`）。

#### Scenario: 未声明事件范围

- **WHEN** 使用 `TriggerSpecBuilder` 配置规则但未调用 `OnEvent<T>()` 或 `OnAnyEvent()`，随后调用 `Build()` 或 `TriggerHelper.Register`
- **THEN** 抛 `InvalidOperationException`
- **AND** 不创建 `TriggerSpec` 规则实体

#### Scenario: 显式匹配全部事件

- **WHEN** 配置规则时调用 `OnAnyEvent()`
- **THEN** 规则成功注册且 `eventTypeId = 0`，可匹配全部事件
