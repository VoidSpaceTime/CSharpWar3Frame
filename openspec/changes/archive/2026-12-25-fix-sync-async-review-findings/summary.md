# 实施总结：同步/异步复盘边界、初始化与 UI 批次修复

`full` / `R2 Targeted`（2026-12-25）。范围限定在 `War3Frame/` 运行时边界与 UI 输入/投影、`Projects/Regression/BacklogRuntimeRegression.cs` 回归；未修改 `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/`、`Vendor/`、模型或资源。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/initialization/ECSInit.cs` | `Game.Root` getter 增加 `GameContext.RequireSync()`，并改为可空后备字段 |
| `War3Frame/Src/Systems/TimedSystemRoot.cs` | `Update` 入口增加 `RequireSync()`，阻止持有旧引用时在 Async 推进系统 |
| `War3Frame/Src/Core/Sync/SyncHelper.cs` | `Store` getter/setter、`Initialize`、`Dispatch`、`DispatchPayload`、`DispatchInbox` 增加守卫；新增 `_nativeRegistered` 与 `TryRegisterNativePrefix` 分离原生订阅与 handler 表；`Initialize` 补订阅已登记前缀；`TryRegisterNative` 按真实订阅状态返回；清空队列后保留 `_lastFlush` 限流时间；新增 `IsNativePrefixRegistered` 观测入口 |
| `War3Frame/Src/Core/Sync/UISyncBridge.cs` | `Flush` 入口增加 `RequireSync()` |
| `War3Frame/Src/Systems/SyncFlushSystem.cs` | 由默认 interval 改为 `[SystemRegister(SystemKind.Immediate, 250)]`，每个 Sync tick 检查到期队列 |
| `War3Frame/Src/Systems/Native/War3NativeBootstrap.cs` | 新增 `StartTimers` 成对创建/启动同步与异步计时器，失败时用 `DestroyTimer` 清理后重抛；保留旧单计时器方法 |
| `War3Frame/initialization/War3Init.cs` | 先校验 Sync 上下文再置 `_war3Initialized`；初始化异常回滚标记；改用 `StartTimers` 成对启动计时器 |
| `War3Frame/Src/Core/UI/UIInputQueue.cs` | `UIRawInput` 增加事件本地时间 `Time`（0 表示由 `Pump` 参数补齐） |
| `War3Frame/Src/Core/UI/UIInput.cs` | `Pump` 逐条重读根、根销毁即停止、单条回调异常隔离继续；Resize 刷新全部活动上下文；原生入队写入 `Game.AsyncTime`；`ProjectAll` 消费 resize；`DispatchTo` 松开路径 `finally` 清理捕获 |
| `War3Frame/Src/Core/UI/UIComponent.cs` | `Alpha`、`UIText.Text`、`UITextArea.Text` 改为写状态 + `InvalidateVisual` 排队；`Project` 仅按已投影值差异调用原生；新增 `ProjectVisual` 覆写点 |
| `War3Frame/Src/Core/UI/UIContext.cs` / `UIHitRegistry.cs` | 新增 `ResetForTests()` 清空命中表、布局队列、输入状态与焦点，`UIHitRegistry.Reset` 复用，避免跨用例布局节点污染 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 `EXEC-sync-entry-guards-in-async`、`SYNC-flush-rate-limit-persists`、`SYNC-prefix-native-registration-deduped`、`UI-input-batch-survives-destroy`、`UI-input-batch-survives-throw`、`UI-resize-marks-all-contexts`、`UI-input-event-time-preserved`、`UI-visual-properties-deferred`；更新计时器源级断言为成对启动 |

## 验证

- `dotnet build Projects/Regression/Regression.csproj -c Release`：通过（exit 0）。
- 全量 SDK 回归：**247/247** 通过（`Executed 247; passed 247; failed 0.`）。
- `openspec validate fix-sync-async-review-findings --strict`：通过。
- `openspec validate --all --strict`：21 项通过，0 失败。
- `git diff --check`（本次涉及文件）：通过。
- 归档时未启动 War3/WE；未创建 Git commit。
- 2026-12-25 补充真实 War3 客户端验证（见下）。

## 真实 War3 客户端验证（2026-12-25 补充）

用临时项目 `Projects/w3check`（从 demo 复制）分别以 JIT（`run w3check -b`）与 AOT/Release（`run w3check -r`，`isAot=True`）窗口化启动，验证完成后已关闭 `war3.exe` 并删除临时项目、地图与日志。

- **JIT/AOT 初始化通过**：日志 `[LIVE] war3init isAot=False/True nativeReady=True uiPrefix=True uiPrefix2=True syncInit=True`；`StartTimers` 成对启动同步/异步计时器，`UISyncBridge` 原生前缀注册为 true。
- **延迟投影与 Async 守卫通过（JIT/AOT）**：
  - 原生投影前读值：`text='initial-live' alpha=255`，setter 后仍为 `text='initial-live' alpha=255`。
  - 异步 tick 后投影：`[LIVE-CORE] result=PASS asyncTime=0.080 projected='deferred-live'/128`，Async 守卫 `store/root/rootUpdate/syncStore/dispatch/flush` 全为 true。
- **真实 `DzSyncData` 单客户端回环时序通过（JIT/AOT）**：
  - `[LIVE-SYNC] sync=PASS ui=PASS sentAt=0.090 data=[a,b] syncTimes=[0.29,0.29] allSync=True anyAsync=False storeOk=True uiConsumed=1 uiData='ui-ping' uiSync=True uiTime=0.290`。
  - 验证同一批 `a||b` 在同一个 Sync tick 内按序分发、处理器处于 Sync 上下文且可访问 `Game.Store`；UISyncBridge 入站→`UISyncRequest`→`UISyncResolveSystem` 同 tick 消费；JIT/AOT 结果一致。
- **多上下文 resize 框架路径通过（JIT/AOT）**：`[LIVE-RESIZE] result=PASS A=1->2 B=1->2 client=1904x984->1584x861 resizeDirty=False`。`KKApi.DzChangeWindowSize(1600,900)` 后原生尺寸已变化；测试环境未观察到 `DzTriggerRegisterWindowResizeEventByCode` 原生回调（`nativeEvents=0`），使用与原生回调相同的 `UIInputQueue` Resize 入队路径完成验证（`injected=True`）。
- **真实鼠标批次框架路径通过（JIT/AOT）**：phase1 普通点击、phase2 批次中销毁根、phase3 回调抛异常后松开与捕获清理、phase4 窗口内双击、phase5 跨 0.3s 事件时间不误判双击全部 PASS；但合成 OS 鼠标输入（`mouse_event`/`SendInput`）未触发 `DzTriggerRegisterMouseEventByCode` 原生回调（`nativeDown=0 nativeUp=0`），批次事件通过 `UIInputQueue` 注入（`injected=True`）验证。
- **未验证**：真实多人 LAN/平台双客户端锁步与网络时序（当前环境无法自动建立多人房间；仅覆盖单客户端真实 `DzSyncData` 回环）；真实 OS 鼠标/窗口 resize 原生回调需人工交互或实际平台环境确认。

## R2 复盘（2026-12-25，本会话内两视角复核）

| 视角 | 复核要点 / 证据 | 发现与处置 | verdict |
|---|---|---|---|
| 技术正确性（reviewer 视角） | 逐项核对 Async 守卫矩阵、`War3Init` 顺序与回滚、`StartTimers` try/catch 清理、`SyncHelper` 注册集合与 `FlushPrefix` 限流写入顺序、`Pump` 批次控制流与 `finally` 捕获清理 | 回归首次暴露 `UIHitRegistry.Reset` 只清命中表、未清布局队列导致旧节点污染新用例；已补 `UIContext.ResetForTests()` 并验证 247 项全过 | 通过 |
| 边界与回归风险（critic 视角） | 检查单 Store residual risk 未扩大、`||` 协议和公开 API 签名未变、计时器失败回滚不重复启动、Alpha/Text 同 tick 读取原生不再是契约、非原生环境降级行为 | 接受：Alpha/Text 改为异步 tick 投影属于契约收紧并已写入 ui-control delta；`StartTimers` 依赖原生 `DestroyTimer` 的回滚在真实 War3 环境可用；未引入 Local Store/Analyzer | 通过（带明确剩余风险） |

## 剩余风险

- 单 Store 下 Async 预先捕获 `Entity`/`EntityStore` 后直接修改仍是既有 residual risk，由既有文档与后续 Analyzer/Local Store 评估承接。
- `StartTimers` 在原生缺少 `DestroyTimer` 时无法销毁已创建计时器，只能依靠初始化失败中止流程；真实 War3 环境具备该原生函数。
- JIT/AOT 客户端验证覆盖初始化、延迟投影、Async 守卫、单客户端 `DzSyncData` 回环时序及队列注入的 resize/鼠标批次路径；真实 OS 鼠标与窗口 resize 原生回调在当前 KKWE 1.27 验证环境未触发，真正多客户端 LAN 锁步仍待人工/平台环境验证。
