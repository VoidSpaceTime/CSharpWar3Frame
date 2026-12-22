## ADDED Requirements

### Requirement: 无效 owner 的计时任务只回收计时组件

当 `TimerTask.owner.IsNull` 时，`TimerTaskSystem` SHALL 移除承载实体上的 `TimerTask` 组件，MUST NOT 删除该实体或其它组件/标签。`TimerTask.owner` SHALL 指向业务宿主；计时组件不拥有实体生命周期。

#### Scenario: owner 未设置

- **WHEN** 宿主实体带有 `TimerTask` 且 `owner` 为空
- **THEN** 推进后宿主实体仍存在，`TimerTask` 被移除

#### Scenario: owner 已删除

- **WHEN** 宿主实体带有 `TimerTask` 且其 `owner` 指向已删除实体
- **THEN** 推进后宿主实体仍存在，`TimerTask` 被移除

#### Scenario: 正常计时不受影响

- **WHEN** 宿主实体带有有效 `owner` 的到期 `TimerTask`
- **THEN** 计时任务仍按原语义触发并按 `mode` 移除或续期
