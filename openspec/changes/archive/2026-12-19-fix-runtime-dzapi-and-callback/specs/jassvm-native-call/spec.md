# JassVM Native Call Delta

## ADDED Requirements

### Requirement: 原生 Action 回调委托跨 GC 存活
通过 `Marshal.GetFunctionPointerForDelegate` 注册给 JassVM/原生回调表的托管委托 SHALL 由进程生命周期内的强引用保活，MUST NOT 在委托回收后继续被原生代码调用。`NativeCodeCallback` 的委托引用 SHALL 与 `IsNoDefeatCheat` 槽位绑定一起初始化，普通 `Action`/`DzAction` 封送索引表保持原有行为。

#### Scenario: JIT 下 GC 后继续 tick
- **WHEN** JIT 客户端完成 `War3Init`，强制或自然触发 GC 后主计时器继续触发托管 Action 回调
- **THEN** 回调仍可执行，不出现 `garbage collected delegate` FailFast，进程继续运行

#### Scenario: AOT 下编译链接
- **WHEN** 以 Release/win-x86 NativeAOT 发布引用框架的临时项目
- **THEN** JIT/AOT 均保留该回调委托引用，链接成功并保持既有回调分发行为
