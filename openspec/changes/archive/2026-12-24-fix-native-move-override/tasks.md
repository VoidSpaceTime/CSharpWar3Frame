# Tasks

## 1. 原生订单快照与覆盖处理

- [x] 1.1 `UnitNative` 增加 `orderSynced`/`isMoveOrder` 字段。
- [x] 1.2 `UnitNativeSystem` 读取 `GetUnitCurrentOrder` 写入订单快照。
- [x] 1.3 `MoveSystem` 对非 move 订单结束 ECS 移动并写 `Overridden` outcome。

## 2. 回归与验证

- [x] 2.1 增加原生命令覆盖与保持回归。
- [x] 2.2 Release 重建、全量 SDK 回归、写 summary 并归档；不创建 Git commit。
