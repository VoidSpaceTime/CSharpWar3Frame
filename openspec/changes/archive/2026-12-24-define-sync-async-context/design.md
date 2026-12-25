# 设计：Sync/Async 双上下文与 AsyncTime

## 1. 三层模型

| 层 | 时钟 | 执行入口 | 可做 | 禁止 |
|---|---|---|---|---|
| Sync | `Game.TimeSpan` | 主计时器 Sync tick、`Root.Update`、同步消息消费 | 读写同步 ECS、消费同步请求、发送出站同步队列、写本地表现状态/通知 UI | —（Sync → Async 自由） |
| Async | `AsyncTime` | 独立本地 timer、UI 输入、UI 投影、本地表现 | 本地 UI 状态/布局/Frame 投影、调用 `UISyncBridge.Send`/`AsyncHelper.Send` 入队 | 直接读写 `Game.Store`、同步写 Helper、直接调用同步 Native 执行层 |
| Native 同步回调 | — | `SyncHelper.OnSyncReceived` 原生事件 | 仅按 `||` 拆分并入站队列 | 直接执行业务处理器或写 ECS |

## 2. 上下文与时钟

- 新增 `GameContext`（名称实施阶段可微调）：
  - 状态：`Neutral`（测试/初始化）、`Sync`、`Async`。
  - `using GameContext.EnterSync()` / `EnterAsync()` 或等价 RAII。
  - 嵌套保护：Async 内不再进入 Sync；Sync 内进入 Async 视为 Sync → Async 允许路径。
- Sync 时钟继续使用 `Game.TimeSpan`；新增 `Game.AsyncTime`（本地秒），由异步 timer 累加。
- UI 双击窗口、Tooltip、动画等本地时间只使用 `AsyncTime`，不读取 `Game.TimeSpan`。

## 3. Tick 分工

### Sync tick（主计时器）

```text
using GameContext.Sync
  SyncInbox.DispatchDue()          // Phase 2，消费异步入站队列
  UISyncBridge.Flush(Store)        // 构造 UISyncRequest（Phase 2 可并入 SyncInbox）
  Root.Update(tick)                // 游戏 ECS 系统 + SyncFlushSystem
  UISyncResolveSystem 由 Root.Update 内消费
```

- 不再调用 `UIInput.Pump` / `UIInput.ProjectAll`。
- `Tick?.Invoke` 仍属于 Sync 上下文（项目扩展回调需按同步规则执行）。

### Async tick（独立本地 timer）

```text
using GameContext.Async
  Game.AsyncTime += delta
  UIInput.Pump(Game.AsyncTime)     // 派发本地 UI 输入回调
  UIInput.ProjectAll()             // 只做脏布局解析与本地 Frame 投影
```

- 周期可由 `AsyncTickRate` 配置（初值建议 0.02~0.05s，实施阶段实测后定）。
- 异步 timer 不推进 `Root.Update`、不写同步 Store、不触发同步消息发送。

## 4. 跨边界通道

### Async → Sync

- 允许入口：`UISyncBridge.Send`、`AsyncHelper.Send`、`SyncRequest`/`SyncCommand` 队列。
- 这些入口只写入待发队列/入站队列；实际发送由 `SyncFlushSystem` 在 Sync tick 调用 `DzSyncData`。
- 需要改变同步游戏状态的 UI 事件必须转换成同步消息，由所有客户端在 Sync tick 消费同一份数据。
- 异步回调不返回同步结果；需要结果时通过事件/状态请求下一帧处理。

### Sync → Async

- 同步系统可自由写本地表现/UI 状态（例如设置 UI 数据模型、可见性、文本）或调用 UI 通知。
- 异步 tick 读取/投影这些本地状态；同步系统不得依赖异步 tick 的即时结果。
- 同步系统不得依赖本地客户端专有的 UI 状态做同步决策。

### 同步入站（Phase 2）

- `SyncHelper.OnSyncReceived`（原生回调，按 Async/边界上下文处理）：
  - 只读取 prefix/data/player，按 `||` 拆分非空消息，写入 `SyncInbox`；
  - 不执行业务处理器，不写 ECS。
- Sync tick 开头按入站顺序消费 `SyncInbox`，逐条调用 `SyncHelper.Dispatch` 对应处理器；异常捕获记录，后续消息继续。
- `UISyncBridge` 的消息消费可复用同一条 Sync tick 队列或保持 `UISyncRequest` 路径，二者顺序必须确定。

## 5. 边界保护（Phase 3）

- `Game.Store` getter：Async 上下文直接抛 `InvalidOperationException`（同时避免捕获引用持续访问？单 Store 无法完全阻止已捕获 Entity，见下）。
- 同步写 Helper（单位、技能、物品、属性、EffectHelper 等）在入口断言/拒绝 Async：`GameContext.RequireSync()`。
- 允许列表：`UISyncBridge.Send`、`AsyncHelper.Send`、`UIInput`、`FrameHelper`、本地 UI 控件 API；其余同步写入口默认拒绝。
- 仅允许 Sync → Async：不限制 Sync 调用 UI/异步入口。
- 已知边界：Friflo `Entity`/Store 的 `ref` 直接修改无法在单 Store 模式完全拦截；Phase 4 评估：
  - 选项 A：Local Store / `AsyncWorld` 受限 Facade（强隔离，改动大）；
  - 选项 B：保持单 Store + context 守卫 + Roslyn Analyzer `[AsyncOnly]` 标注检查；
  - 选项 C：仅守卫 + 文档约定。
  - 推荐 Phase 4 先做 B 的轻量分析器评估，不动 Store 结构；只有真实需求出现再走 A。

## 6. 分阶段落地

| 阶段 | 内容 | 风险与回滚 |
|---|---|---|
| Phase 1 | 新增 `GameContext` + `AsyncTime` + 异步 timer；`UIInput.Pump`/`ProjectAll` 移到 Async tick；同步主 tick 去除 UI 调用；更新测试 | 若异步 timer 周期/顺序有问题，可回退为同步 tick 内分相调用（保留上下文） |
| Phase 2 | `SyncHelper.OnSyncReceived` 入站队列 + Sync tick 分发；`UISyncBridge.Flush` 对齐；调整回归 | 处理器调用时机变化；可用特性开关/兼容模式返回直接 Dispatch |
| Phase 3 | `Game.Store`/同步 Helper 的 Async 守卫；补违规回归；示例改用队列 | 守卫误伤路径可临时降级为 Debug 断言；不改公开 API 签名 |
| Phase 4 | Analyzer/文档/是否拆 Local Store 评估；AGENTS 更新 | 独立变更审批，不阻塞前三个阶段 |

## 7. 测试计划

- Phase 1：`War3Init` 主 tick 不调用 UI；Async tick 推进 `AsyncTime`、派发 UI、投影；无输入属性变化仍投影一次；全量回归。
- Phase 2：原生同步回调只入队不执行处理器；Sync tick 按序分发；批量 `||` 与异常隔离回归；`UISyncBridge` 链路回归。
- Phase 3：Async 访问 `Game.Store` 抛异常；Async 调同步写 Helper 被拒绝；`UISyncBridge.Send`/AsyncHelper 入队成功；Sync 写 UI 不受限。
- 每阶段执行 `dotnet build Projects/Regression/Regression.csproj -c Release` 与全量 SDK 回归；全部完成后跑 R2 复盘与 `openspec validate --all --strict`。

## 8. Phase 4 评估结论

- 本变更采用“单 Store + GameContext 守卫 + Async→Sync 队列 + 公开同步写 Helper RequireSync”方案收尾，不引入 Local Store/Facade 或 Roslyn Analyzer。
- 原因：Local Store 需要拆分同步/本地数据与现有 API，成本高且影响面广；Analyzer 对单 Store 下已捕获 `Entity` 的直接修改也无法静态完整覆盖，适合作为后续独立变更评估。
- 已知 residual risk：调用方若在 Async 回调中缓存同步 `Entity`/`EntityStore` 并直接调用 `AddComponent`/`ref` 修改，框架无法拦截；文档明确该约束，UI 回调应只通过 `UISyncBridge.Send`/`AsyncHelper.Send` 提交同步意图。
- 本变更新增/修复：Frame 事件按 `sync` 决定 Sync/Async 上下文；同步入站队列 256 上限；AbilitySlotHelper/AuraBinder/AbilityEffectHelper/AbilityHelper.Stat 等公开写入口守卫；同步入站到 UISyncRequest 的真实链路顺序回归。
