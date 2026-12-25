## ADDED Requirements

### Requirement: 原生移动命令被外部覆盖后结束 ECS 移动

单位已有 `MoveCommand` 并向原生下发移动命令后，若 `UnitNativeSystem` 同步的原生订单快照显示当前订单不再是 move（`orderSynced=true` 且 `isMoveOrder=false`）且单位尚未到达目标，`MoveSystem` SHALL 结束该 ECS 移动：移除 `MoveCommand`、`MovingTag`、`MoveExecutionState`，并写入 `MoveOutcome`（`Overridden`，携带原 commandToken）。原生订单仍为 move 时 MUST 保持移动状态。

#### Scenario: 玩家手动命令覆盖

- **WHEN** ECS 移动已下发原生命令，随后原生当前订单变为空闲或其他订单
- **THEN** `MoveSystem` 写入 `MoveOutcome{Outcome=Overridden}` 并清理移动组件与标签

#### Scenario: 原生移动持续

- **WHEN** 原生当前订单仍为 move
- **THEN** ECS 移动命令与 `MovingTag` 保持，不产生 false Overridden
