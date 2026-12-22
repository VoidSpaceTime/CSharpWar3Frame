# Cast Move Workflow Delta

## ADDED Requirements

### Requirement: 走位施法覆盖待决移动任务时取消旧任务

当单位存在待决的 `MoveToTask`（`MoveContinuation.kind == ExecuteTask`）且超距 `CastRequest` 启动走位施法时，系统 SHALL 在写入本次施法的 `MoveCommand` 与 `MoveContinuation(CastAbility)` 前把旧任务标记为 `MoveTaskState { completed = false, cancelled = true }`，并 SHALL 保留本次施法状态与新移动命令。被覆盖的旧任务 MUST NOT 永久等待。

#### Scenario: 待决任务遇到超距施法
- **WHEN** 单位已通过 `UnitHelper.MoveToTask` 开始移动任务，随后收到超出施法距离的 `CastRequest`
- **THEN** `MoveTaskState.cancelled` 为 true 且 `completed` 为 false
- **AND** 单位仍有对应新施法的 `CastState`、`MoveCommand` 与 `MoveContinuation(CastAbility)`
- **AND** 新施法不继承旧任务的 `MoveContinuation`
