# Tasks

## 0. Spec 审核

- [x] 0.1 审核 `execution-context`、`sync-transport`、`ui-control` 的 spec delta。
- [x] 0.2 用户批准后按 Phase 1 → 4 顺序实施；每阶段单独验证并记录阶段总结。

## 1. Phase 1：上下文、AsyncTime 与 UI async tick

- [x] 1.1 新增 `GameContext`（Sync/Async/Neutral）与 `Game.AsyncTime`。
- [x] 1.2 `War3NativeBootstrap` 支持独立本地 timer；`War3Init` 主 tick 只保留同步链路，`UIInput.Pump`/`ProjectAll` 移到 Async tick，并使用 `AsyncTime`。
- [x] 1.3 确认 UI 双击/Tooltip 等本地时间改用 `AsyncTime`；同步主 tick 不再调用 UI。
- [x] 1.4 增加回归：主 tick 不驱动 UI、Async tick 推进时间并投影、无输入投影保持；全量回归通过。

## 2. Phase 2：同步入站队列

- [x] 2.1 `SyncHelper.OnSyncReceived` 只拆分并入队，不执行业务处理器。
- [x] 2.2 Sync tick 开头按序消费入站队列并分发，保持异常隔离与顺序契约；`UISyncBridge` 链路对齐。
- [x] 2.3 增加回归：批量 `||`、单条兼容、空片段、异常隔离、处理器只在 Sync tick 执行；全量回归通过。

## 3. Phase 3：异步边界守卫

- [x] 3.1 `Game.Store` 在 Async 上下文拒绝访问；同步写 Helper 入口使用 `GameContext.RequireSync()`。
- [x] 3.2 允许 `UISyncBridge.Send`/`AsyncHelper.Send` 在 Async 入队；Sync → Async 不限制。
- [x] 3.3 更新测试/示例 UI 回调只走队列；增加违规回归与合法路径回归；全量回归通过。

## 4. Phase 4：强隔离评估与收尾

- [x] 4.1 评估 Analyzer `[AsyncOnly]` 或 Local Store/Facade 的必要性并记录结论。
- [x] 4.2 更新 AGENTS.md / 相关文档中的 Sync/Async 契约。
- [x] 4.3 R2 复盘、全量回归、`openspec validate --all --strict`、写 `summary.md` 并归档。
