# 任务：guard-native-zero-handles

## 0. 提案与审核

- [ ] 0.1 用户批准提案

## 1. 实施

- [ ] 1.1 `UIInput` 触发器创建 0 句柄跳过与告警
- [ ] 1.2 `NativePlayerEventBridge` trigger/condition 0 句柄跳过与告警
- [ ] 1.3 `SyncHelper.Initialize` trigger 0 句柄降级为本地处理器；`Register` 判定修正
- [ ] 1.4 `PresetEntityAdoption.AdoptAll` world/group 0 句柄保护
- [ ] 1.5 `War3NativeBootstrap` 计时器 0 句柄抛异常与回滚
- [ ] 1.6 新增 SDK 回归

## 2. 验证

- [ ] 2.1 Debug/Release 全量回归（基线 256/256）
- [ ] 2.2 `openspec validate guard-native-zero-handles --strict` 与 `--all --strict`
- [ ] 2.3 写 `summary.md`，归档
