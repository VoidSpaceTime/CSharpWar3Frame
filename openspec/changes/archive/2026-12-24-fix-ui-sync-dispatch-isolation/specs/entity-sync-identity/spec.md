## ADDED Requirements

### Requirement: UI 同步处理器异常隔离

`UISyncBridge.Dispatch` SHALL 捕获消费处理器抛出的异常并记录 prefix 与发送者，MUST NOT 让异常穿透同步 tick 或中断后续 `UISyncResolveSystem` 请求处理。异常请求仍 MUST 被删除，后续请求 MUST 继续分发。

#### Scenario: 处理器抛异常

- **WHEN** UI 同步请求的消费处理器抛出异常
- **THEN** 异常被记录且不穿透 `Root.Update`
- **AND** 当前请求被删除，同批后续请求仍被处理
