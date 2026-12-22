# Tasks

## 1. DzAPI 可选能力降级

- [x] 1.1 在 `SyncHelper` 增加 `DzTriggerRegisterSyncData` / `DzSyncData` 可用性探测；`Register` 在缺失 DzAPI 时保留处理器并警告，不调用无效原生指针。
- [x] 1.2 调整 `UISyncBridge.RegisterNativePrefix`：仅在原生同步注册实际可用时标记 prefix，保证重复 `Activate` 幂等。
- [x] 1.3 在 `SyncHelper.SendPayload` 处理 `DzSyncData` 缺失，记录一次警告并丢弃发送；保持 `TransportOverride` 优先。
- [x] 1.4 在 `UIAdaptive.RefreshFromNative` 增加 `DzGetClientWidth/Height` 可用性探测并保留默认/旧尺寸。
- [x] 1.5 检查 vanilla 无插件启动路径无其他会中断 `War3Init` 的可选 DzAPI 调用，必要时补最小守卫。

## 2. 原生回调委托保活

- [x] 2.1 在 `War3Frame/Library/JassVM/Native.cs` 增加 `NativeCodeCallback` 的进程级静态委托引用，并让 `NativeCodeId` 使用该引用生成函数指针。
- [x] 2.2 确认全仓没有其他未保活的 `Marshal.GetFunctionPointerForDelegate` 调用，补充代码注释说明 GC/生命周期约束。

## 3. 验证与总结

- [x] 3.1 执行 `dotnet build Projects/Regression/Regression.csproj -c Release` 和全量 SDK 回归，确认无既有回归。
- [x] 3.2 用隔离临时项目/地图直接启动 vanilla `war3.exe -window -loadfile`，确认 `War3Init` 完成、输出缺失 DzAPI 警告且 tick 运行。
- [x] 3.3 经 `YDWEConfig` 启动临时地图的 JIT 与 AOT，确认既有场景和 5 个实机场景 PASS，并覆盖强 GC 后 JIT 持续运行无 FailFast。
- [x] 3.4 执行 `openspec validate fix-runtime-dzapi-and-callback --strict`，记录事件日志/临时产物清理状态，生成 `summary.md` 后归档。
- [x] 3.5 不创建 git commit；用户确认后按仓库流程提交。

