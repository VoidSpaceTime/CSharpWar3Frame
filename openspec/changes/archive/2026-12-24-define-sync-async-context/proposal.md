# 提案：Sync/Async 双上下文与 AsyncTime（full spec 方案）

## 元信息

- **Change ID**：`define-sync-async-context`
- **提案等级**：`full`
- **复盘强度**：计划 `R2 Targeted`
- **状态**：已实施并验证（Phase 1–4，2026-12-23）
- **日期**：2026-12-23

## Why

当前框架把三层概念混在同一个主 tick：

- 游戏逻辑同步：所有玩家按相同顺序推进 `Game.Store` ECS 状态。
- 本地 UI/表现异步：UI 输入、布局、原生 Frame 投影、Tooltip、动画只影响本地客户端。
- 跨玩家同步通信：`DzSyncData` 与 `SyncHelper` 将本地意图广播到所有客户端。

现状问题：

1. `War3Init` 主 tick 同时执行 `UIInput.Pump`、`UISyncBridge.Flush`、`Root.Update`、`UIInput.ProjectAll`；UI 输入与投影和同步游戏逻辑同栈。
2. 同步回调 `SyncHelper.OnSyncReceived` 在原生回调里直接执行业务处理器；普通处理器可不同步地写 ECS。
3. UI/异步代码没有边界限制，可以直接访问 `Game.Store` 或同步写 Helper，容易造成 desync、handle 漂移或本地状态误入同步逻辑。
4. UI 与同步逻辑共用 `Game.TimeSpan`，缺少独立的本地 `AsyncTime`。

## What Changes

1. 新增 `execution-context` 能力：定义 Sync / Async 双上下文、独立 `AsyncTime` 与方向规则（Sync → Async 自由；Async → Sync 必须走同步队列）。
2. 将 UI 输入派发与 UI 投影移到 Async tick；`ui-control` 的“主 tick 驱动投影”改为异步 tick 驱动。
3. 同步入站消息统一由原生回调入队，在 Sync tick 内按顺序分发；`sync-transport` 的接收端解析契约同步更新。
4. 引入上下文边界守卫：Async 下禁止直接访问 `Game.Store` 与同步写 Helper；允许 `UISyncBridge.Send` / `AsyncHelper.Send` 等入队通道。
5. 分阶段实施：Phase 1 上下文/AsyncTime/UI async tick；Phase 2 同步入站队列；Phase 3 边界守卫；Phase 4 再评估是否需要 Local Store / Analyzer 强隔离。

## Capabilities

### New Capabilities

- `execution-context`：Sync/Async 双上下文、`AsyncTime`、方向规则、异步边界守卫。

### Modified Capabilities

- `sync-transport`：接收端原生回调只入队，Sync tick 内多消息解析与分发。
- `ui-control`：UI 脏投影从主 tick 改为异步 tick 驱动。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增上下文/时钟与 Async tick；`War3Init`、`SyncHelper`、`UIInput`、`UIContext`、`UISyncBridge`、`Game.Store` 访问边界 |
| `War3Frame.Generator/` | 本 change 不修改；Phase 4 若引入 Analyzer 再单独审批 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响；入口契约仍只调用 `Game.War3Init()` |
| `Projects/` | `Projects/Regression` 增加上下文/异步 tick/入站队列回归；`demo/test` 如需迁移 UI 调用按阶段同步 |
| `FastMDX/`、`ModelFormat/`、`Vendor/` | 不受影响 |

## 风险与边界

- 单 Store 下，Async 上下文若提前缓存 `Entity` 引用仍可能绕过守卫；Phase 4 再评估 Local Store/Facade 强隔离。
- 独立异步 timer 与同步主 timer 的触发顺序需按 tick 语义验证；所有 UI 时间统一用 `AsyncTime`。
- 同步入站改为 Sync tick 分发会改变处理器调用时机（仍保持同版本、顺序与异常隔离契约），需完整回归。
- `UIInput.Pump` 现有测试直调保持兼容；异步上下文只在主循环入口标记。

## 验收标准（分阶段）

1. Phase 1：UI 输入与投影在 Async tick 执行，UI 使用 `AsyncTime`；同步主 tick 只推进游戏与同步链路；全量回归通过。
2. Phase 2：原生同步回调只入队，Sync tick 按序分发；同步测试与 UI 同步链路通过。
3. Phase 3：Async 直接访问 `Game.Store`/同步写 Helper 被拒绝并有回归；Sync → Async 路径保持可用。
4. 每个阶段独立验证、写阶段总结；全部完成后执行 R2 复盘与完整总结。
