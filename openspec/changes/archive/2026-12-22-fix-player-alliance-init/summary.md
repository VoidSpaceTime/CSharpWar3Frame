# 实施总结：War3Init 读取原生玩家联盟初值（D3）

`light` / `R1 Focused`，2026-12-22 用户同意 D3 方案 A。`PlayerAllianceState.FromNativeFlags` 负责把原生 7 项联盟标志映射为 ECS 位；新增 `War3NativeBootstrap.ReadAllianceSnapshot` 在 Native 层读取 16×16 玩家对初值；`War3Init` 将快照传入 `PlayerHelper.InitializePlayers` 内部重载，仅写 ECS bits 且不标记 `PlayerDirty`，公开无快照重载继续保持“自身 Ally、其余 Enemy”的工具默认行为。新增 `PLAYER-init-native-alliance-snapshot` 回归，Release 重建与全量 SDK 回归 **227/227** 通过（`correctness` 106），`openspec validate fix-player-alliance-init --strict` 通过。未启动 War3/WE，未创建 Git commit。
