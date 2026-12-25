# 实施总结：原生命令覆盖后结束 ECS 移动状态

`light` / `R1 Focused`，2026-12-24 用户批准继续处理 backlog。`UnitNative` 增加原生当前订单快照（`orderSynced`/`isMoveOrder`），由 `UnitNativeSystem` 读取 `GetUnitCurrentOrder` 写入；`MoveSystem` 对已下发原生命令但订单不再是 move 且未到达的单位清理 `MoveCommand`/`MovingTag`/`MoveExecutionState` 并写 `MoveOutcome{Overridden}`。新增 `MOVE-native-order-override-cancels-ecs-move` 回归，全量 SDK 回归 **238/238** 通过（`correctness` 116），`openspec validate fix-native-move-override --strict` 通过。未在真实 War3 客户端验证原生订单读取时序，未创建 Git commit。
