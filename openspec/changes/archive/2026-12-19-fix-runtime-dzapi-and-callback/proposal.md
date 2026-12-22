# 提案：修复无 DzAPI 降级与 JIT 原生 Action 回调

## 状态

- 状态：已实施并通过验证（2026-12-19 用户批准）
- 等级：`full`
- 复盘强度：`R2 Targeted`
- 提案日期：2026-12-19
- 实施门禁：用户明确批准前不修改实现代码

## Why

War3 实机补验确认了两个运行时缺陷：

1. **无 DzAPI 启动不降级**：直接启动 vanilla 1.27 `war3.exe` 时，`War3Init` 在 `UISyncBridge.Activate` → `SyncHelper.Register` → `DzApi.DzTriggerRegisterSyncData` 抛“原生函数地址无效”，初始化整体失败。`UIAdaptive.RefreshFromNative` 也会无条件调用 `DzApi.DzGetClientWidth/Height`。现有 `可选原生能力缺失时降级` 要求已经声明 vanilla 客户端应跳过可选能力并继续启动。
2. **JIT 原生回调委托被回收**：JIT 实机在初始化与场景测试通过后发生 .NET FailFast：`A callback was made on a garbage collected delegate of type 'Action::Invoke'`。`War3Frame/Library/JassVM/Native.cs:144` 将 `Marshal.GetFunctionPointerForDelegate<Action>(NativeCodeCallback)` 的函数指针注册进 `IsNoDefeatCheat`，但未保留该 `Action` 委托的强引用，GC 回收后下一次原生 Action 回调会终止进程。

## What Changes

### 1. 可选 DzAPI 统一降级

- `SyncHelper` 的原生同步注册与发送出口在调用 `DzApi.DzTriggerRegisterSyncData` / `DzSyncData` 前检查对应原生函数是否可用；不可用时保留本地处理器并输出一次明确警告，跳过原生注册/发送，不再抛出。
- `UISyncBridge.Activate` / `RegisterNativePrefix` 在原生同步能力缺失时不把 prefix 标成“已接入原生同步事件”，重复 `Consume` 或 `Activate` 仍幂等。
- `UIAdaptive.RefreshFromNative` 只在 `DzGetClientWidth` 和 `DzGetClientHeight` 都存在时读取；缺失时保持默认 4:3，不调用无效原生指针。`UIInput.RegisterNative` 继续按五组分别探测并跳过缺失事件组。
- 可选 DzAPI 不存在时，`War3Init` 仍完成玩家、预置单位、原生事件桥、同步接收初始化与主计时器启动。

### 2. 原生 Action 回调委托保活

- 在 `War3Frame/Library/JassVM/Native.cs` 为 `NativeCodeCallback` 建立进程生命周期的静态只读委托引用，再传给 `Marshal.GetFunctionPointerForDelegate`，确保该函数指针在 GC 后仍有效。
- 不改变 `NativeCodeDelegates` 对普通 `Action` / `DzAction` 回调的索引封送语义与已有 `IsNoDefeatCheat` 槽位机制。
- 检查全仓无其他未保活的 `GetFunctionPointerForDelegate` 调用。

## Capabilities

### New Capabilities

无。

### Modified Capabilities

- `runtime-execution`：可选原生能力缺失时，DzAPI 的同步注册、同步发送、客户端尺寸读取都按可选能力降级，`War3Init` 不失败。
- `entity-sync-identity`：`SyncHelper` 在原生 DzAPI 同步能力缺失时保留本地处理器并警告，不注册原生事件；有 DzAPI 时行为不变。
- `ui-control`：无 DzAPI 客户端跳过客户端尺寸读取和 UI 输入事件探测，不因单组缺失使初始化失败。
- `jassvm-native-call`：托管原生回调的委托 SHALL 由进程级强引用保活，MUST NOT 因 GC 回收导致回调 FailFast。

## Impact

- `War3Frame/`：修改 `Src/Core/Sync/SyncHelper.cs`、`Src/Core/Sync/UISyncBridge.cs`、`Src/Core/UI/UIAdaptive.cs`（以及必要的 `UIInput` 探测顺序）与 `Library/JassVM/Native.cs`。
- `War3Frame.Generator/`：不受影响；本次不改注册生成器或生成输出。
- `FrameBuild/`：不受影响；不改变 CLI、打包或发布流程。
- `CSharpWar3Frame/`：不受影响；无参数/配置变化。
- `Projects/`：仅在实机临时验证时运行；不修改地图项目源码或资源；回归入口不改变。
- `BridgeToJIT/`：不受影响；仅使用现有宿主组合验证 JIT 行为。

## 验收标准

1. 直接启动无 DzAPI 的 vanilla `war3.exe -window -loadfile <临时地图>` 时，`War3Init` 输出缺失警告并完成初始化，主 tick 运行，不出现原生函数地址无效异常。
2. 经 `YDWEConfig` 启动的 JIT 与 AOT 仍正常完成 `War3Init`，现有场景与 5 个新增实机场景通过；`DzAPI` 可用时同步注册行为不变。
3. JIT 下强制/触发 GC 并持续运行超过原崩溃时间窗，进程不停止、不出现 `garbage collected delegate` 或 `FailFast` 事件日志。
4. 相关 SDK 回归和项目构建保持通过；`openspec validate fix-runtime-dzapi-and-callback --strict` 通过。
5. 若无法在 SDK 无原生环境下直接覆盖某条路径，报告具体实机步骤、系统事件日志与未覆盖边界，不把静态判断当成已验证。

## 风险与回滚

- DzAPI 缺失时同步功能降级为本地/不可用，区域能力可能只保留单机或本地队列；这是已有可选能力契约的显式边界，不静默假装已联网同步。
- 注册新委托字段必须避免被裁剪；直接引用 `NativeCodeCallback` 的静态字段由 `NativeCodeId` 惰性路径触达，保持 JIT/AOT 一致。
- 两项修复各自独立，可按文件回滚；不修改用户配置、地图或 Vendor。

