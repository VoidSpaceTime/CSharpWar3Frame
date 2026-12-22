# 设计：修复无 DzAPI 降级与 JIT 原生 Action 回调

## Context

当前 `War3Init` 的启动顺序为：创建玩家、接管预置单位、注册原生事件桥、初始化同步接收、标记 `UIRuntime.NativeReady`、加载 UI 模板、激活 UI 同步桥、注册 UI 输入、启动主计时器。`SyncHelper` 和 `DzApi` 将原生 DzAPI 函数指针缓存为静态 `IntPtr`，当前实现假定 DzAPI 存在并直接调用 `War3.CallNative`。

实机补验中：

- 直接启动 `C:/Games/war3/war3.exe -window -loadfile <map>` 时，`UISyncBridge.Activate` 的 `SyncHelper.Register` 调用 `DzApi.DzTriggerRegisterSyncData` 抛出 `InvalidOperationException`，`War3Init` 中断，主 tick 未启动。
- 经 `YDWEConfig.exe` 启动时 DzAPI 可用，JIT/AOT 的初始化和 5 个新增场景都通过；但 JIT 在 GC 后出现 `A callback was made on a garbage collected delegate of type Action::Invoke` 的 .NET FailFast，事件日志指向 `coreclr.dll`。

`Native.cs:144` 的 `Marshal.GetFunctionPointerForDelegate<Action>(NativeCodeCallback)` 只把函数指针拷贝出去，没有保存 `Action` 对象；GC 回收该委托后，War3/JassVM 再触发回调就会触发委托回收保护。

## Goals / Non-Goals

**Goals:**

- vanilla War3 1.27 没有 Dz/KK 插件时，可选 DzAPI 缺失不中断 `War3Init`，按能力逐项降级并给出诊断。
- DzAPI 存在时原有 UI 输入、UI 同步和主计时器行为不变。
- JIT/AOT 下由 `NativeCodeCallback` 注册的托管回调函数指针始终有效，不因 GC 触发 FailFast。
- 修复范围局限于运行时启动、同步和 UI 可选能力，不改变业务玩法语义、CLI 参数、打包或生成器输出。

**Non-Goals:**

- 不替换或扩展 DzAPI，不引入第三方同步协议。
- 不在无 DzAPI 时伪造多人同步；仅允许单机/本地队列等显式降级或跳过。
- 不扩展新的 UI 功能、输入组或同步消息格式。
- 不修改原生 JassVM C++ 代码和调用约定。

## Decisions

### 1. DzAPI 可用性按所需原生函数逐项探测

使用 `War3.GetNativeFunction(name) != IntPtr.Zero` 作为能力探测，不通过捕获异常判断：

- 同步注册需要 `DzTriggerRegisterSyncData`；
- 同步发送需要 `DzSyncData`；
- UI 客户端尺寸需要 `DzGetClientWidth` 与 `DzGetClientHeight`。

这些探测只在调用前进行，缺失时不调用 `DzApi` 方法，避免 `War3.CallNative` 抛出并中断初始化。

### 2. `SyncHelper` 保留本地处理器并显式降级

- `SyncHelper.Register` 始终校验前缀/处理器、写入 `_handlers` 并以幂等方式维护处理器；若原生环境未 `Initialize` 仍沿用既有 `InvalidOperationException` 契约。
- 原生已初始化但缺失 `DzTriggerRegisterSyncData` 时，不注册原生同步事件，输出一条带 prefix 的警告；处理器仍留在 `_handlers`，可供本地 `Dispatch`/后续能力恢复测试使用。
- `SendPayload` 在原生已就绪但缺失 `DzSyncData` 时记录一次警告并丢弃本次发送，不调用无效函数指针；`TransportOverride` 测试出口保持优先。
- `UISyncBridge.RegisterNativePrefix` 只有在原生同步注册实际可执行时才把 prefix 放入 `_registeredPrefixes`；缺失 DzAPI 时 `IsPrefixRegistered` 保持 false。无 DzAPI 的 ordinary prefix 不改变既有 API 签名，避免破坏调用方。
- 在 `SyncHelper` 内部集中探测/blob 复用，不把 DzAPI 函数名散落到业务系统。

### 3. `UIAdaptive` 只在原生尺寸函数可用时刷新

- `UIAdaptive.RefreshFromNative` 先检查 `UIRuntime.NativeReady` 与两个函数指针，两者任一缺失时直接返回，保持当前默认/上次值（初始 4:3）。
- `UIInput.RegisterNative` 仍按现有五组事件能力独立探测；客户端尺寸不可用不影响鼠标/按键组探测，也不会因 `UIAdaptive` 抛异常中断 `War3Init`。
- `UILoader.LoadTemplates` 已由 try/catch 捕获可选 UI 资源错误；本次不改其失败策略。

### 4. 静态保活 `NativeCodeCallback` 委托

- 在 `War3Frame/Library/JassVM/Native.cs` 增加进程生命周期静态只读字段保存 `NativeCodeCallback` 委托，并在 `NativeCodeId` 的 lazy 初始化中把该字段传给 `Marshal.GetFunctionPointerForDelegate`。
- 不清除或重建该字段；`NativeCodeDelegates` 继续负责普通 `Action`/`DzAction` 回调的索引表。保留 `IsNoDefeatCheat` 既有槽位机制，避免改变 JassVM opcode 结构。
- 该字段会被 `NativeCodeId` 首次初始化路径引用，保证 JIT 裁剪与 AOT 链接能保留静态方法和委托。

### 5. 验证边界

- SDK 回归不启动客户端，不能真正触发 `War3.GetNativeFunction` 和 JassVM 原生回调；因此需要实机临时地图验证 vanilla 直接启动、YDWE 启动和强 GC 后的 JIT 稳定性。
- 实机临时地图使用独立项目/路径，完成后删除；不修改仓库、用户配置或 Vendor。
- `openspec archive` 前记录实际命令、退出码、日志、系统事件日志和未覆盖项，不把静态推论当作通过。

## Risks / Trade-offs

- 无 DzAPI 时 `UISyncBridge.IsPrefixRegistered` 返回 false，调用方若要求严格原生注册应显式处理；这比抛出异常使整个客户端退出更符合现有可选能力契约。
- `DzSyncData` 缺失时丢弃发送可能让调用方误以为消息已送达；用一次性警告和规约明确这一点，后续 UI 功能可显示能力不可用状态。
- 静态字段保活会使委托对象常驻进程直至退出；它只有一个固定回调，内存代价可忽略。
- AOT 下委托函数指针和 JIT 下不同，但都需要保留引用；不能只修复 JIT。
