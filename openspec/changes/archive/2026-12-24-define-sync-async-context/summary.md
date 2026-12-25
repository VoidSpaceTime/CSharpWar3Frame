# 实施总结：Sync/Async 双上下文与 AsyncTime

`full` / `R2 Targeted`，2026-12-23 用户批准实施，分 Phase 1–4 落地并验证。范围覆盖 `War3Frame/` 运行时上下文、双计时器、同步入站队列、边界守卫与回归；不改 `FrameBuild/`、`CSharpWar3Frame/`、`FastMDX/`、`ModelFormat/`、`Vendor/`。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Core/GameContext.cs` | 新增 `GameContextKind` 与 `GameContext`：Sync/Async/Neutral 栈（唯一 token）、`EnterSync`/`EnterAsync`、`RequireSync`；Async 直接进入 Sync 被拒绝，乱序/重复/过期 Scope 释放被拒绝 |
| `War3Frame/Src/Systems/Native/War3NativeBootstrap.cs` | `StartMainTimer` 保留同步主计时器；新增 `StartAsyncTimer` 本地异步计时器 |
| `War3Frame/initialization/War3Init.cs` | `SyncTick` 只执行 `DispatchInbox`、`UISyncBridge.Flush`、`Root.Update`、`TimeSpan`、`Tick`；`AsyncTick` 推进 `AsyncTime` 并执行 `UIInput.Pump`/`ProjectAll`；`War3Init` 同时启动两个计时器 |
| `War3Frame/initialization/ECSInit.cs` | `Game.Store` 在 Async 上下文经 `RequireSync` 拒绝访问 |
| `War3Frame/Src/Core/Sync/SyncHelper.cs` | 原生 `OnSyncReceived` 只按 `||` 拆分写入入站队列；新增 256 上限丢弃最旧并告警；`DispatchInbox` 在 Sync tick 按序分发并隔离异常 |
| `War3Frame/Src/Core/Sync/UISyncBridge.cs` | 入站路径统一为 `EnqueueInbound`；新增测试用 `BindConsumerForTests` 复现 `SyncHelper → UISyncRequest` 链路 |
| `War3Frame/Src/Core/UI/FrameEventRouter.cs` / `FrameHelper.cs` | Frame 事件按 `sync` 决定 Sync/Async 上下文；重复注册复用回调、销毁清理绑定的能力保持 |
| `War3Frame/Src/Helpers/*`（Unit/Item/Effect/Attribute/Buff/Ability/Aura/Modify/Player/Trigger/AbilitySlot/AbilityEffect） | 公开同步写入口统一加 `GameContext.RequireSync()`；`UISyncBridge.Send`/`AsyncHelper.Send` 等异步入队入口保留可用 |
| `Projects/Regression/*` | 新增/补充 `EXEC-async-context-and-async-tick`、`EXEC-async-boundary-guards`、`SYNC-inbound-queue-dispatch`、`SYNC-inbound-order-with-ui-request` 及 Frame 回调上下文回归 |
| `AGENTS.md` | 新增 Sync/Async 执行上下文契约说明 |

## 验证

- `dotnet build Projects/Regression/Regression.csproj -c Release`：通过。
- 全量 SDK 回归：**236/236** 通过（`build` 32、`correctness` 114、`existing` 14、`generator` 16、`integration` 6、`item-cost` 2、`item-ground` 9、`native-projection` 2、`runtime` 41）。
- `openspec validate define-sync-async-context --strict` 与归档前 `openspec validate --all --strict` 通过。
- 未启动 War3/WE；未创建 Git commit。

## R2 复盘（2026-12-23）

| 视角 | 结论/证据 | 处理 |
|---|---|---|
| `reviewer`（代码正确性） | 初查发现 Frame 异步回调绕过 Async 上下文、Scope 仅按深度/类型校验；复核又发现 `sync=true` 回调误入 Async、过期 Scope 副本可误弹新 Scope | 已修复：回调按 `sync` 进入 Sync/Async；Scope 使用唯一 token；回归覆盖 sync/async 回调与过期副本；结论转为通过 |
| `critic`（架构/边界对抗） | 指出单 Store 已捕获 Entity 无法拦截、同步入站真实 UI 链路缺测试、AbilityHelper.Stat 等仍缺守卫、入站队列无上限 | 已修：补齐 AbilitySlot/AuraBinder/AbilityEffectHelper/AbilityHelper.Stat 守卫；入站队列 256 上限；新增真实 `SyncHelper → UISyncRequest` 同 tick 顺序回归；`sync` 契约明确；单 Store 直接 Entity 修改保留为 residual risk，Analyzer/Local Store 延后独立变更 |

## 残留风险

- 单 Store 模式下，Async 回调若持有同步 `Entity`/`EntityStore` 并直接修改组件，框架无法拦截；当前隔离只覆盖框架公开入口。
- 未在真实 War3 客户端验证独立异步 timer、原生 Frame 回调和同步回调在多人下的精确时序。
- 入站队列超限为有损保护（丢弃最旧并告警），无重试/业务恢复机制。
