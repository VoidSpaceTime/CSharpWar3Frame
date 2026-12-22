# Tasks

## 1. 移动任务收口（F1/F4）

- [x] 1.1 在 `UnitHelper` 增加取消待决 `ExecuteTask` 移动后续的内部入口；`CastingSystem` 超距分支写新移动前调用。
- [x] 1.2 在 `UnitHelper.MoveToTask` 写新移动命令前移除旧 `MoveTaskState`。
- [x] 1.3 增加回归：**等待中的 MoveToTask 被超距 CastRequest 覆盖** → 旧任务 `cancelled`、新 `CastState`/`MoveCommand`/`MoveContinuation(CastAbility)` 保留。
- [x] 1.4 增加回归：**已完成任务后再次 MoveToTask** → 新任务未完成前无旧 `MoveTaskState`，到达后状态为 completed。

## 2. 玩家名称与特效模型（F2/F3）

- [x] 2.1 `PlayerHelper.SetName` 加 null 参数保护；`PlayerNativeSyncSystem` Name 分支跳过 null 并清除 dirty，其余字段/玩家继续同步。
- [x] 2.2 `EffectHelper.CreatePosition/CreateAttached` 拒绝 null/空白模型；`EffectNativeSystem.CreateNativeEffect` 对空/null 模型返回零句柄，沿用 `_toDelete` 回收。
- [x] 2.3 增加回归：null/空玩家名入口拒绝且无 dirty；`PlayerNativeSyncSystem` 直接构造 null 名玩家不抛异常且 dirty 清除。
- [x] 2.4 增加回归：`EffectHelper` null/空白模型抛 `ArgumentException`；`EffectNativeSystem` 遇 null 模型实体安全删除且不阻断有效路径。

## 3. 验证与归档

- [x] 3.1 `dotnet build Projects/Regression/Regression.csproj -c Release` 且全量回归通过。
- [x] 3.2 `openspec validate fix-runtime-move-player-effect --strict`，写 summary 并归档。
- [x] 3.3 清理临时构建/测试产物；不创建 Git commit。

