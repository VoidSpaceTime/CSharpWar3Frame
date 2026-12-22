# 实施总结：修复无 DzAPI 降级与 JIT 原生 Action 回调

- 等级与复盘：`full` / `R2 Targeted`。用户于 2026-12-19 批准实施并测试。
- 范围：只修改 `War3Frame` 运行时；不改 CLI、生成器、构建链、Vendor、用户配置或项目源码；不创建 Git commit。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Library/JassVM/Native.cs` | 增加进程级静态只读 `NativeCodeCallbackDelegate` 保存 `NativeCodeCallback`，用该委托生成 `IsNoDefeatCheat` 槽位的函数指针，避免 GC 回收后 FailFast；普通 `Action`/`DzAction` 索引表不变。 |
| `War3Frame/Src/Core/Sync/SyncHelper.cs` | 调用 `DzTriggerRegisterSyncData` / `DzSyncData` 前检查原生函数地址；缺失时保留本地处理器、输出一次警告并跳过原生注册/发送，不抛异常。新增 `HasNativeSyncRegistration` 与 `TryRegisterNative` 给 UI 同步桥使用。 |
| `War3Frame/Src/Core/Sync/UISyncBridge.cs` | 原生同步注册未成功时撤销 `_registeredPrefixes` 标记，保证 `IsPrefixRegistered` 不误报。 |
| `War3Frame/Src/Core/UI/UIAdaptive.cs` | 仅在 `DzGetClientWidth` / `DzGetClientHeight` 均存在时刷新客户区尺寸，否则保持默认或上次值。 |

## 验证

| 项 | 结果 |
|---|---|
| SDK 构建 | `dotnet build Projects/Regression/Regression.csproj -c Release` 退出 0 |
| SDK 全量回归 | `War3Frame.Regression.dll` 212/212 通过（之后修复后的完整回归复跑） |
| vanilla 直接启动 | `war3.exe -window -loadfile <临时地图>`（无 YDWE/KK 插件）：`War3Init` 未抛异常；输出 `DzAPI 同步注册接口不可用`、UI 事件接口不可用、`UI sync activate: False`；10 个既有场景与 5 个新增实机场景全部 PASS；`[LIVE] GC complete`、`[LIVE] tick-after-gc`，进程在检查时存活 |
| YDWE JIT | `run w3live -b` 退出 0；10 个既有场景 PASS，5 个新增场景 PASS；`handle ref: 1 -> 2 -> 1`；强制 GC 后 `[LIVE] tick-after-gc`，等待 5 秒仍存活 |
| YDWE AOT | 以 `vcvarsall x86` + 清空 `Platform` 执行 `run w3live -r` 退出 0；`NativeAOT.CreateSchema()`；10 个既有场景与 5 个新增场景 PASS；GC 后 `[LIVE] tick-after-gc`，等待 5 秒仍存活 |
| 系统事件日志 | 修复后本轮 JIT/AOT/vanilla 启动窗口未出现新的 `Application Error` / `.NET Runtime` FailFast 事件 |
| 临时产物 | `Projects/w3live`、`.temp` staging、临时地图 `w3live.w3x`、临时插件 DLL、日志目录及临时 VBCSCompiler 已清理；`war3` 进程为 0 |

## 残留说明

- SDK 回归宿主不加载 JassVM 原生内存，DzAPI 缺失路径与回调 GC 生命周期由实机临时地图覆盖；不是 SDK 单测直接覆盖。
- vanilla 无 DzAPI 时同步发送路径在代码上有一次性警告并丢弃的保护，但本轮实机没有额外发起需要发送的 UI 同步消息。
- 全量回归首次运行时 `build/cache-miss-after-damaged-map-input` 曾偶发失败，单独 `build` 与随后全量 212/212 均通过；未修改该回归。
- 未验证真实多人联机锁步；直接启动下同步能力按规约降级，Game 初始化与单机主 tick 通过。
- 游戏自身更新的 `Replay/LastReplay.w3g` 未删除。
