# 任务：guard-native-zero-handles

## 0. 提案与审核

- [x] 0.1 用户批准提案

## 1. 实施

- [x] 1.1 `UIInput` 触发器创建 0 句柄跳过与告警（统一 `TryCreateTrigger`）
- [x] 1.2 `NativePlayerEventBridge` trigger/condition 0 句柄跳过与告警
- [x] 1.3 `SyncHelper.Initialize` trigger 0 句柄降级为本地处理器；`Register` 判定修正
- [x] 1.4 `PresetEntityAdoption.AdoptAll` world/group 0 句柄保护
- [x] 1.5 `War3NativeBootstrap` 计时器 0 句柄抛异常与回滚
- [x] 1.6 新增 SDK 回归（`NATIVE-zero-handle-creation-paths`、`SYNC-register-after-trigger-failure`）

## 2. 验证

- [x] 2.1 Debug/Release 全量回归 258/258
- [x] 2.2 `openspec validate guard-native-zero-handles --strict` 与 `--all --strict` 通过
- [x] 2.3 写 `summary.md`，归档
