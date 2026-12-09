## ADDED Requirements

### Requirement: 打断标签只作用于正在施法的单位

`CastInterruptedTag` SHALL 只作为施法中的一次性打断意图使用。`TriggerActions.InterruptCast` SHALL 仅对拥有 `CastState` 的目标挂该标签；目标没有施法状态时 MUST NOT 挂标签。有效的新 `CastRequest` 开始时，系统 SHALL 清除残留的 `CastInterruptedTag`，使空闲期遗留标签不会立即打断新施法。

#### Scenario: 空闲目标执行打断动作

- **WHEN** `InterruptCast` 动作作用于没有 `CastState` 的单位
- **THEN** 不产生 `CastInterruptedTag`

#### Scenario: 施法中的目标执行打断动作

- **WHEN** `InterruptCast` 动作作用于拥有 `CastState` 的单位
- **THEN** 单位获得 `CastInterruptedTag`，由施法系统收尾

#### Scenario: 空闲期残留标签

- **WHEN** 空闲单位身上残留 `CastInterruptedTag`，随后收到有效 `CastRequest`
- **THEN** 系统清除该标签并正常开始新施法，不立即打断
