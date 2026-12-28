# jassvm-native-call Specification

## Purpose
规定 JassVM 托管侧 cdecl 调用可接受的参数槽数量、允许封送的类型，以及既有 0 至 12 槽路径不得改变行为。

## Requirements

### Requirement: 13 至 16 个参数槽必须按序调用
cdecl 分发 SHALL 接受 13、14、15、16 个 32 位参数槽。每个槽 MUST 按调用方给出的顺序传入被调函数，返回的 32 位值 MUST 继续沿用现有返回值解包。

#### Scenario: 13 槽调用成功
- **WHEN** 以 13 个可封送参数调用一个 cdecl 函数
- **THEN** 被调函数收到全部 13 个槽且顺序与入参一致
- **AND** 调用不抛出参数个数不支持异常

#### Scenario: 16 槽仍在上限内
- **WHEN** 以 16 个可封送参数调用一个 cdecl 函数
- **THEN** 被调函数收到全部 16 个槽且顺序与入参一致

### Requirement: 超过 16 槽必须失败且不得截断
参数槽数量大于 16 时，分发 MUST 抛出 `NotSupportedException` 并在异常信息中给出实际个数与上限 16。分发 MUST NOT 丢弃多余参数后继续调用。

#### Scenario: 17 槽被拒绝
- **WHEN** 以 17 个可封送参数调用 cdecl 分发
- **THEN** 抛出 `NotSupportedException`
- **AND** 被调函数没有被进入

### Requirement: 0 至 12 槽路径行为不变
0 至 12 个参数槽的调用 MUST 保持现有函数指针签名、参数顺序、返回值解包和失败类型。扩展 13 至 16 槽 MUST NOT 改变这些路径的可观察结果。

#### Scenario: 既有槽数仍走原路径
- **WHEN** 以 0 至 12 个之间的任意槽数调用 cdecl 分发
- **THEN** 调用结果与扩展前相同
- **AND** 不因新增上限分支改变成功或失败类型

### Requirement: 数值与句柄槽的封送边界保持不变
可封送类型 SHALL 仍仅为 `int`、`nint`、`float`、`bool`、`string`、`Action`、`DzAction`。`double`、`long`、`ulong`、`uint`、`byte`、`short` 与 `enum` MUST 继续被拒绝并抛出 `InvalidCastException`。`float` 参数槽 MUST 继续传递该浮点值的地址，而不是把 float 位型当作整数直传。`nint` MUST 继续以 `Convert.ToInt32` 收入 32 位槽，超出 `int` 范围时 MUST 抛出 `OverflowException`。

#### Scenario: double 被拒绝
- **WHEN** 参数列表含有 `double`
- **THEN** 抛出 `InvalidCastException`
- **AND** 不把该值截成一个 32 位槽后继续调用

#### Scenario: float 参数仍是地址槽
- **WHEN** 参数列表含有 `float`
- **THEN** 对应槽是该 float 存储的地址
- **AND** 槽值不是该 float 的 IEEE 位型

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

### Requirement: 原生调用拒绝 null 参数
`War3.CallNative` 与 `CallNative<T>` SHALL 在转换参数前检查 null；遇到 null 参数 MUST 抛出 `ArgumentException`（包含参数序号），MUST NOT 继续进入原生调用或抛出 `NullReferenceException`。合法参数（int/nint/float/bool/string/Action/DzAction）的转换与调用行为 MUST 保持不变。

#### Scenario: null 字符串参数
- **WHEN** 调用 `CallNative` 并传入 null 字符串
- **THEN** 抛出 `ArgumentException`，不执行原生函数

#### Scenario: 合法参数
- **WHEN** 传入非 null 的受支持类型
- **THEN** 行为与修改前一致

### Requirement: 0 句柄不登记、不写回
`HandleHelper.HandleAdd/HandleRemove` SHALL 忽略 null 与 0 句柄；`NativeEntityIndex` MUST NOT 登记或反查 null/0 句柄。`UnitCreateNativeSystem` 与 `EffectNativeSystem` 在创建返回 0 时 MUST NOT 写回原生组件并 SHALL 移除请求/回收实体。其他创建路径（UI 输入、玩家事件桥、同步初始化、预置实体枚举、原生计时器）SHALL 对 0 句柄跳过后续原生调用或降级并输出诊断；计时器 0 句柄 MUST 销毁本次已创建句柄并抛 `InvalidOperationException`。

#### Scenario: 零句柄登记
- **WHEN** 以 null 或 0 句柄调用 `HandleAdd` / `NativeEntityIndex.Register`
- **THEN** 不抛异常、不写入索引，`TryGetByNative` 返回 false

#### Scenario: 单位创建失败
- **WHEN** `CreateUnit` 返回 0
- **THEN** 实体不获得 `UnitNative`，后续系统不会用 0 句柄驱动原生

#### Scenario: 特效创建失败
- **WHEN** 原生特效句柄为 0
- **THEN** 不写 `EffectNative`，视觉实体被回收

#### Scenario: 触发器创建失败
- **WHEN** `CreateTrigger` 返回 0（UI 输入、玩家事件桥或同步初始化）
- **THEN** 不调用该触发器的后续原生注册 API，输出诊断，其余初始化流程继续；同步仅保留本地处理器

#### Scenario: 组与区域创建失败
- **WHEN** `CreateGroup` 或 `GetWorldBounds` 返回 0
- **THEN** 跳过依赖该句柄的枚举与销毁调用，不抛异常

#### Scenario: 计时器创建失败
- **WHEN** `CreateTimer` 返回 0
- **THEN** 销毁本次已创建的非 0 计时器并抛 `InvalidOperationException`

### Requirement: 原生 Action 回调委托跨 GC 存活
通过 `Marshal.GetFunctionPointerForDelegate` 注册给 JassVM/原生回调表的托管委托 SHALL 由进程生命周期内的强引用保活，MUST NOT 在委托回收后继续被原生代码调用。`NativeCodeCallback` 的委托引用 SHALL 与 `IsNoDefeatCheat` 槽位绑定一起初始化，普通 `Action`/`DzAction` 封送索引表保持原有行为。

#### Scenario: JIT 下 GC 后继续 tick
- **WHEN** JIT 客户端完成 `War3Init`，强制或自然触发 GC 后主计时器继续触发托管 Action 回调
- **THEN** 回调仍可执行，不出现 `garbage collected delegate` FailFast，进程继续运行

#### Scenario: AOT 下编译链接
- **WHEN** 以 Release/win-x86 NativeAOT 发布引用框架的临时项目
- **THEN** JIT/AOT 均保留该回调委托引用，链接成功并保持既有回调分发行为

### Requirement: Handle 引用查询边界安全

`JassVM.GetHandleReference` SHALL 校验 JassVM 可用、handle 不低于 `0x100000`、索引位于 `[0, size)`；非法或不满足条件时 MUST 返回 0 且不得解引用无效内存。合法索引 0（handle `0x100000`） MUST 正常返回引用数。`JassVM.SetHandleReference` 在目标函数指针或 `handleContext` 为 0 时 MUST 直接跳过，不得调用 fastcall 转移桩。

#### Scenario: 合法索引 0 与上界

- **WHEN** 使用 handle `0x100000` 查询引用计数，且 `size > 0`
- **THEN** 返回索引 0 的引用计数，不因下界判断误拒绝
- **AND** handle `>= 0x100000 + size` 返回 0

#### Scenario: 空指针保护

- **WHEN** `RealJassVM`、目标函数指针或 `handleContext` 为 0
- **THEN** `GetHandleReference` 返回 0，`SetHandleReference` 不执行 fastcall 调用

### Requirement: 原生注册字符串与具名函数名必须持久存活

传给原生层且会被原生层在调用返回后继续保存/查找的字符串与函数名，MUST 使用进程生命周期内不被 .NET GC 回收或提前释放的缓冲区；MUST NOT 传入托管临时数组指针或调用后立即释放的临时原生字符串。立即消费字符串、不保存指针的原生调用 SHALL 保持原有临时封送行为。

#### Scenario: 具名 JASS 函数名长期有效
- **WHEN** `JassVM.CreateJassFunction` 注册具名函数并被原生事件在创建后 20 秒以上按名字调用
- **THEN** 原生函数名缓冲区仍然有效，具名函数可被 `ExecuteFunc` 或事件触发执行

#### Scenario: 事件注册字符串跨调用保留
- **WHEN** 事件注册接口（按键/鼠标/滚轮/移动/尺寸/同步前缀）保存函数名或前缀字符串
- **THEN** 托管侧使用缓存复用的持久原生字符串对象传入，原生层后续读取不出现悬空指针

#### Scenario: 同内容字符串复用
- **WHEN** 对相同内容多次请求持久原生字符串
- **THEN** 返回同一持久缓冲区地址；不同内容返回不同缓冲区
