# 任务：harden-sync-decode

## 0. 提案与审核

- [x] 0.1 用户批准提案
- [x] 0.2 确认公开行为变化（Decode / DecodeFloat 不再抛出）可接受

## 1. 实施

- [x] 1.1 新增 `TryDecode(string?, out string[])` 与 `TryDecodeInt(string?, out int)`
- [x] 1.2 `Decode` 改为校验失败记录并返回空数组
- [x] 1.3 `DecodeFloat` 改为校验失败记录并返回 0f
- [x] 1.4 `Dispatch` / `EnqueuePayload` 丢弃畸形单条消息并记录
- [x] 1.5 新增/更新 SDK 回归

## 2. 验证

- [x] 2.1 Debug/Release 全量回归 256/256
- [x] 2.2 `openspec validate harden-sync-decode --strict` 与 `--all --strict` 通过
- [x] 2.3 写 `summary.md`，归档
