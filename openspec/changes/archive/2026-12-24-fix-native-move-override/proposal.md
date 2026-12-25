# 提案：原生命令覆盖后结束 ECS 移动状态

## 元信息

- **Change ID**：`fix-native-move-override`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`
- **状态**：已实施并验证（2026-12-24 用户批准继续处理 backlog）
- **日期**：2026-12-24
- **来源**：backlog P2「MoveSystem 原生命令被玩家覆盖后 ECS 移动不结束」

## Why

`MoveSystem` 只在首次 `ExecuteMove` 时通过 `MoveNativeRequest` 下发一次原生命令。若玩家或其他原生命令覆盖了该移动（例如手动移动/停止，原生命令变为空闲或非 move），`UnitNativeSystem` 会把原生位置同步回 ECS，但 `MoveCommand`、`MovingTag`、`MoveExecutionState` 永远不会结束，后续依赖 `MoveOutcome` 的流程会卡住。

## What Changes

1. `UnitNative` 增加原生当前订单快照字段（`orderSynced`、`isMoveOrder`），由 `UnitNativeSystem` 在原生同步层读取 `GetUnitCurrentOrder` 写入 ECS。
2. `MoveSystem` 对已下发原生命令且仍在移动的单位，若订单快照显示已不是 move 且未到达目标，则结束 ECS 移动并产生 `MoveOutcomeType.Overridden`。
3. 增加回归：原生订单变为空闲/其他订单时 ECS 移动结束；仍为 move 时保持。

## Capabilities

### Modified Capabilities

- `cast-move-workflow`：原生移动命令被外部覆盖时结束 ECS 移动状态。

## Impact

- `War3Frame/`：`Src/Components/Unit/Units.cs`、`Src/Systems/Native/UnitNativeSystem.cs`、`Src/Systems/Unit/MoveSystem.cs`。
- `Projects/Regression/`：新增移动覆盖回归。
- 其他区域不受影响。

## 验收标准

1. 已下发原生命令且 `orderSynced=true` 的单位，若 `isMoveOrder=false` 且未到达目标，`MoveSystem` 移除 `MoveCommand`/`MovingTag`/`MoveExecutionState` 并写 `MoveOutcome{outcome=Overridden}`。
2. 原生订单仍为 move 时移动状态保持。
3. 全量 SDK 回归、`openspec validate fix-native-move-override --strict` 通过。
