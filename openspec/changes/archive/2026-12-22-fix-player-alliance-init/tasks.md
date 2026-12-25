# Tasks

## 1. 原生联盟初值读取

- [x] 1.1 `PlayerAllianceState.FromNativeFlags` 映射原生联盟标志为 ECS 位。
- [x] 1.2 `War3NativeBootstrap.ReadAllianceSnapshot` 读取玩家对初值；`War3Init` 传入 `PlayerHelper.InitializePlayers`。
- [x] 1.3 `PlayerHelper.InitializePlayers` 内部重载写入快照且不标记 dirty；公开重载保持默认行为。

## 2. 回归与验证

- [x] 2.1 增加映射与快照初始化回归，覆盖 Ally/Enemy/Neutral 与 Vision/Control/FullControl、dirty 为空。
- [x] 2.2 Release 重建与全量 SDK 回归通过。
- [x] 2.3 `openspec validate fix-player-alliance-init --strict`，写 summary 并归档；不创建 Git commit。
