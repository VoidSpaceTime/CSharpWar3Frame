## ADDED Requirements

### Requirement: 句柄引用计数调用在 JIT 与 AOT 下可用
War3 句柄引用函数按 fastcall 调用：handle 在 ECX，增减标志在 EDX，handleContext 在栈上由被调方清理。托管侧 MUST 经 stdcall→fastcall 转换桩调用，SHALL NOT 直接使用 `delegate* unmanaged[Fastcall]`（.NET 10 x86 JIT 与 NativeAOT 均不支持）；`handleContext` 为 0 时 MUST 不调用。

#### Scenario: x86 进程登记与注销句柄
- **WHEN** 在 x86 进程对 handleContext 非 0 的 JassVM 调用 `AddHandleReference` / `SubHandleReference`
- **THEN** 目标函数收到 ECX=handle、EDX=0/1、栈参数=handleContext，调用正常返回且不抛 `TypeLoadException`

#### Scenario: Release AOT 发布
- **WHEN** 按 `Run.cs` 的 Release 参数发布引用框架的载荷项目
- **THEN** ILC 代码生成成功，输出导出 `main` 的 x86 `project.dll`

### Requirement: 转换桩内存不可写且可执行
转换桩 MUST 在每个进程首次使用时生成一次：先写入 RW 页，再改为只读可执行并刷新指令缓存；任何时刻 SHALL NOT 存在可写且可执行的转换桩页。非 x86 进程 MUST 在调用目标前抛出 `PlatformNotSupportedException`。

#### Scenario: 首次调用后的页保护
- **WHEN** x86 进程首次经转换桩调用
- **THEN** 转换桩页的分配保护为 `PAGE_READWRITE`，当前保护为 `PAGE_EXECUTE_READ`

#### Scenario: 64 位进程
- **WHEN** 64 位进程对 handleContext 非 0 的 JassVM 调用 `AddHandleReference`
- **THEN** 抛出 `PlatformNotSupportedException`，目标函数不被调用
