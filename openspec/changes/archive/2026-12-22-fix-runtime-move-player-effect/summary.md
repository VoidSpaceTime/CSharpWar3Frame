# 实施总结：修复旧 backlog 移动任务、玩家名与特效模型缺陷

- 等级与复盘：`full` / `R2 Targeted`。用户于 2026-12-22 批准实施。
- 范围：只修改 `War3Frame` 运行时与 `Projects/Regression` 回归；不改 CLI、构建链、生成器、Vendor、用户配置或地图，不创建 Git commit。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Helpers/UnitHelper.cs` | `MoveToTask` 开始新任务前清除旧 `MoveTaskState`；新增 `CancelPendingMoveTask`，为待决 `ExecuteTask` 写取消终态。 |
| `War3Frame/Src/Systems/Ability/CastingSystem.cs` | 超距 `CastRequest` 写入新移动命令前调用 `CancelPendingMoveTask`，旧移动任务不再永久等待。 |
| `War3Frame/Src/Helpers/PlayerHelper.cs` | `SetName` 拒绝 null，先校验再写 ECS/镜像，不留下脏标记。 |
| `War3Frame/Src/Systems/Native/PlayerNativeSystem.cs` | 名称脏标记遇到已有 null 名称时跳过原生调用并继续同步其余字段/玩家，最后清除 dirty。 |
| `War3Frame/Src/Helpers/EffectHelper.cs` | `CreatePosition` / `CreateAttached` 在创建实体前拒绝 null/空/空白模型。 |
| `War3Frame/Src/Systems/Native/EffectNativeSystem.cs` | 无效模型返回零句柄，走既有 `_toDelete` 回收，不调用原生、不中断同轮其他特效。 |
| `Projects/Regression/BacklogRuntimeRegression.cs`、`Program.cs` | 新增 6 条回归，覆盖 F1–F4。 |

## 验证

- `dotnet build Projects/Regression/Regression.csproj -c Release`：退出 0。
- `correctness` 组新增 6 条用例全部通过（`MOVE-pending-task-cancelled-by-cast`、`MOVE-new-task-clears-old-state`、`PLAYER-set-name-rejects-null`、`PLAYER-sync-skips-null-name`、`EFFECT-helper-rejects-empty-model`、`EFFECT-native-recycles-invalid-model`）。
- `War3Frame.Regression.dll` 全量 **218/218** 通过（`build` 32、`correctness` 100、`existing` 14、`generator` 12、`integration` 6、`item-cost` 2、`item-ground` 9、`native-projection` 2、`runtime` 41）。
- `openspec validate fix-runtime-move-player-effect --strict` 通过。

## 未纳入 / 边界

- 旧 backlog 的 P3（`CastRequestSystem.Interval` 不生效、`TimerTaskSystem` owner 为空时删除宿主）未纳入本批。
- 无 DzAPI 的 UI 同步发送降级实机验证仍受本机 War3 DirectX 初始化错误阻塞；临时项目/地图已清理。
- 文本 `.mdl` 支持为独立新能力，尚未立项。
- 未启动 War3/WE；本轮由 SDK ECS 回归验证状态与入口行为。
