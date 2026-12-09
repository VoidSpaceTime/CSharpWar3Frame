# 任务：resolve-sync-batching

## 0. 协议冲突

- [x] 0.1 确认外层 `||` 与 `entity-sync-identity` 表述互斥
- [x] 0.2 明确单条消息文法：非空字段、字段不含 `|`

## 1. 实施

- [x] 1.1 `SyncBatch` 载荷合并/拆分与 512 上限
- [x] 1.2 `SyncHelper` 待发队列、0.07s 限流、64 条上限、`DispatchPayload`
- [x] 1.3 `SyncHelper.Encode` 文法校验
- [x] 1.4 `AsyncHelper.Send` 改为入队
- [x] 1.5 `SyncFlushSystem`（order 250）
- [x] 1.6 回归 `SYNC-batch-transport`

## 2. 验证

- [x] 2.1 `correctness` 82/82
- [x] 2.2 Debug/Release 全量 185/185
- [x] 2.3 `openspec validate resolve-sync-batching --strict`
