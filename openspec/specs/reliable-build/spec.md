# reliable-build Specification

## Purpose
定义 CLI、多开、外部进程、构建阶段、文件与资源转换、模型工具以及 SDK 回归的成功和失败契约，保护用户源码与已有产物。

## Requirements

### Requirement: 有界客户端启动
multi N SHALL 表示额外启动 N 个客户端，N 为正，既有进程不改变循环进度。启动器（`YDWEConfig.exe -launchwar3`）的退出码 MUST NOT 单独作为启动失败判据；退出码为 0 或启动后出现新的客户端进程时 SHALL 视为成功，两者都不满足时 MUST 返回失败并停止后续启动。启动器非零退出码 SHALL 记录警告。框架清理超时或取消的启动请求时，MUST NOT 连带终止启动器已拉起的客户端。

#### Scenario: 已有客户端或启动失败
- **WHEN** 已有游戏进程或某次启动失败
- **THEN** 启动请求数不超过 N，失败返回非零，不终止用户既有进程

#### Scenario: 启动器非零退出但客户端已启动
- **WHEN** 启动器退出码非 0，且启动后出现一个新的客户端进程
- **THEN** 该次启动计为成功，日志只记录警告，不因退出码返回失败

#### Scenario: 启动器超时但已拉起客户端
- **WHEN** 启动器尚未退出而达到等待上限，已拉起的新客户端仍存活
- **THEN** 超时清理只结束框架启动的启动器自身，保留客户端；探测到新客户端时按既有规则确认启动

### Requirement: 受控进程执行
执行器 SHALL 并发读取重定向输出，支持超时/取消并传播真实退出状态。受控构建工具 SHALL 保留默认的进程树清理，启动器不使用该默认范围。

#### Scenario: 输出超过管道容量
- **WHEN** 工具同时产生大量 stdout/stderr
- **THEN** 不因管道互等挂起，日志保留有界结果，退出码正确

#### Scenario: 构建工具超时
- **WHEN** 使用默认清理范围的构建工具达到等待上限且仍在运行
- **THEN** 清理该工具及其进程树，不将启动器的例外应用到构建工具

### Requirement: 构建失败停止与产物保护

构建 SHALL 检查准备、publish、产物、pack 各阶段；失败不执行后续阶段、不删除有效地图或清理游戏插件。`run -c` 没有可用的已发布构建缓存时 SHALL 按非缓存路径准备输入并继续构建，不得因复制不存在目录而失败。

#### Scenario: 冷缓存运行
- **WHEN** `.temp/<Mode>/<project>` 不存在、LNI 标记签名错误或被截断，或者缺少地图入口脚本等关键输入，并执行 `run <project> -c --noTest`
- **THEN** 命令按非缓存输入准备构建并成功发布地图

#### Scenario: 发布或打包失败
- **WHEN** 任一前置阶段失败或缺少必需产物
- **THEN** CLI 返回非零且原有效地图及其外部 JIT 模块保持不变

#### Scenario: 成功替换
- **WHEN** 临时 w3x 打包和验证成功
- **THEN** 替换最终地图并保持 callback 的模块目录路径有效

#### Scenario: 脚手架发布
- **WHEN** 从 demo 创建并发布一个项目
- **THEN** 输出 project.dll、Bootstrap.BridgeMain 与项目模板注册器，不复制模板构建缓存

### Requirement: 内容同步与标记事务
非缓存同步 SHALL 反映文件新增、修改、删除，不以目录时间代表内容；WE 标记仅在当前分支要求的同步全部成功后删除。需要解包并回写项目时，解包与回写均须成功。

#### Scenario: 文件内容改变
- **WHEN** table 中现有文件改变但目录时间不变
- **THEN** 下一次非缓存构建使用新内容

### Requirement: 资源转换保留契约

资源转换 SHALL 按方法签名保留默认/命名参数及显式表达式的源码求值顺序，派生代码进入构建目录且不改用户源清单。自定义资源输入省略扩展名时 SHALL 按该类型全部候选扩展查找（模型先 `.mdx` 再 `.mdl`）；自动派生的 `pickPath` SHALL 与实际复制到 resource 的文件扩展名一致。模型引用的非 replaceable 贴图 SHALL 支持从 `war3mapModel` 目录回退到公共资源根查找，同一归档路径的项目显式贴图优先。带 `MDLX` 签名的自定义 `.mdl` 按二进制模型处理；没有 `MDLX` 签名但具有 War3 文本 `Version` 块的 `.mdl` SHALL 解析为 FormatVersion 800 文本 MDL 并转换为二进制 `.mdx` 资源，自动派生的 `pickPath` 指向 `.mdx`。非 800 版本、无法解析的文本或未知格式 MUST 给出明确错误且不写出半成品；原生资源引用不受影响。

#### Scenario: 无扩展名 MDX 与公共贴图
- **WHEN** Assets 调用 `AddModel("buff/Echo")`，资源中只有 `war3mapModel/buff/Echo.mdx`，模型引用 `war3mapTextures/x.blp` 且文件位于公共贴图根
- **THEN** 构建找到并复制 `Echo.mdx`
- **AND** 复制 `war3mapTextures/x.blp`
- **AND** 生成的 pickPath 指向实际存在的 `.mdx`

#### Scenario: 省略参数与再次构建
- **WHEN** 使用 AddModel(path) 或 AddV3D(path, alias)，再重复构建
- **THEN** 生成结果可编译，默认 volume 保持 127，转换确定且不改源文件

#### Scenario: 命名参数求值
- **WHEN** volume、alias 等命名参数表达式带有可观察副作用，且源码顺序不同于声明顺序
- **THEN** 转换保留源码求值顺序，只追加省略的派生参数

#### Scenario: 项目显式贴图覆盖公共同路径
- **WHEN** 模型引用的归档路径在项目 `w3x/resource` 与公共资源根都存在
- **THEN** 使用项目文件，不被公共依赖覆盖

#### Scenario: 文本 MDL
- **WHEN** 自定义资源传入 FormatVersion 800 文本 `.mdl`，模型引用本地或公共贴图
- **THEN** 构建或 ModelFormat 将其转换为二进制 `.mdx` 并复制所需贴图
- **AND** 自动派生的 `pickPath` 或输出文件使用 `.mdx` 扩展名，源 `.mdl` 文件保持不变

#### Scenario: 不支持的文本 MDL
- **WHEN** 自定义资源传入非 800 版本、缺少有效文本结构或无法解析的 `.mdl`
- **THEN** 构建或 ModelFormat 明确报告错误并返回失败，不创建半成品输出
- **AND** 不报告误导性的二进制头解析堆栈作为唯一诊断

### Requirement: 配置与模型工具正确性
工具 SHALL 在使用前验证必需配置，载入图写回目标 INI，ModelFormat 使用用户输入并可非交互结束。

#### Scenario: 无效或有效输入
- **WHEN** 配置/exe 不存在或传入合法模型目录
- **THEN** 无效配置明确失败；合法模型目录不被固定开发机路径覆盖

### Requirement: 内存容量独立记账
模型缓冲区 SHALL 独立记录分配容量，扩容成功后更新记账，释放前保存容量，Dispose 幂等。

#### Scenario: 分配扩容释放
- **WHEN** 分配 1024 字节后扩容并两次 Dispose
- **THEN** GC pressure 只按真实容量增减一次，不从已修改指针计算容量

### Requirement: SDK 回归可执行
修复 SHALL 提供可从 .NET SDK 执行的自动回归，覆盖既有纯 ECS 场景和本次真实失败边界。

#### Scenario: 回归失败
- **WHEN** 任一断言失败
- **THEN** 宿主返回非零，不能以捕获日志替代失败状态

### Requirement: AOT 还原不被编译期生成器阻塞

仅在编译期运行的 Source Generator 项目 SHALL NOT 继承命令行的 `PublishAot` 或载荷平台；载荷项目以 Release AOT 参数还原和编译时，生成器 MUST 按 AnyCPU 普通分析器构建。

#### Scenario: 带 x86 环境属性的载荷
- **WHEN** 在继承环境变量 `Platform=x86` 的 VS 开发环境中以 `win-x86` 发布 NativeAOT 载荷
- **THEN** 生成器可在编译器进程加载，不出现 `CS8034`，载荷编译链接为 x86 NativeAOT 产物

#### Scenario: 以 AOT 参数构建载荷
- **WHEN** 对引用生成器的载荷项目执行 `dotnet build -c Release -r win-x86 --self-contained true -p:PublishAot=true`
- **THEN** 还原与编译成功，不出现 NETSDK1207，生成器照常输出注册代码

### Requirement: 回归读取同配置产物
回归宿主 SHALL 从与自身相同构建配置的输出目录读取 CLI 产物，MUST NOT 固定读取另一配置下可能过期的产物。

#### Scenario: Debug 配置运行回归
- **WHEN** 以 Debug 构建并运行回归宿主
- **THEN** CLI 退出码用例使用 `bin/Debug` 下的 CLI 产物

### Requirement: 打包模式统一
`run` 的所有构建模式 SHALL 使用 `obj` 打包，MUST NOT 因 Release 切换到会剔除对象数据的 `slk` 模式。

#### Scenario: 三种模式
- **WHEN** 以 Test、Build 或 Release 执行 `run <project>`
- **THEN** 传给 w2l 的打包模式参数为 `obj`

#### Scenario: Release 产物可创建单位
- **WHEN** 以 `run -r` 产出地图并在客户端加载
- **THEN** 运行期 `CreateUnit` 对标准单位返回有效句柄，不只是初始化通过

### Requirement: 缺少启动器时直接启动客户端
`run` SHALL 在 WE 目录缺少 `bin/YDWEConfig.exe` 时直接启动 `war3.exe`，且配置校验 MUST NOT 因缺少该启动器而失败。

#### Scenario: 无 YDWEConfig
- **WHEN** WE 目录只有 `WE.exe` 或 `KKWE.exe`，没有 `bin/YDWEConfig.exe`
- **THEN** 配置校验通过，`run` 以 `war3.exe -window -loadfile <map>` 启动客户端

#### Scenario: 直接启动缺少地图
- **WHEN** 直接启动模式下未提供地图路径
- **THEN** 返回失败并说明原因

#### Scenario: 存在启动器
- **WHEN** `bin/YDWEConfig.exe` 存在
- **THEN** 仍走原有启动器路径与退出码判定

### Requirement: 地图 callback 契约在仓库内一致
Template 与仓库内项目的 callback SHALL 使用同一组可识别声明；`run` 改写 callback 时 MUST 写出合法的 Jass 声明（`boolean IsNative`），并保留原有行尾。

#### Scenario: 仓库内项目执行 run
- **WHEN** 对 demo、test 或由 `new` 创建的项目执行 `run`
- **THEN** callback 校验通过，输出的 callback 含 `boolean IsNative = true` 或 `false`，且不含 `bool IsNative`

#### Scenario: callback 缺少声明
- **WHEN** 项目的 callback 缺少 `IsNative` 声明
- **THEN** `run` 失败，错误信息指出缺失的声明及期望写法

### Requirement: WE 标记按内容判定
`.we` 标记 SHALL 记录打包地图与项目 `w3x/` 的内容摘要；回同步 MUST 以摘要判断是否真的变化，MUST NOT 仅凭标记存在就覆盖项目文件。

#### Scenario: 地图未变化
- **WHEN** WE 打开后地图摘要未变，标记仍存在，且未启用缓存
- **THEN** 不解包、不回写项目；先把当前项目文件刷新到暂存目录，成功后删除标记，首次构建即使用最新输入

#### Scenario: 地图未变化且启用缓存
- **WHEN** WE 打开后地图摘要未变，标记仍存在，且显式启用缓存
- **THEN** 消费标记，不解包、不回写项目，也不刷新缓存

#### Scenario: 非缓存刷新失败
- **WHEN** 地图摘要未变，但项目到暂存目录的刷新失败
- **THEN** 保留标记并停止后续发布和打包

#### Scenario: 双方都变化
- **WHEN** 地图与项目 `w3x/` 自 WE 打开后都发生变化
- **THEN** 先把项目 `w3x/` 备份到 `.temp/<project>.backup-<时间戳>/`，再回写并记录备份路径

#### Scenario: 旧格式标记
- **WHEN** 标记为空文件或不含摘要
- **THEN** 按项目侧已变化处理，回写前先备份

### Requirement: JIT 桥不依赖调试版运行时

随仓库分发的 `BridgeToJIT.dll` SHALL 为 Release 构建，MUST NOT 导入调试版 C/C++ 运行时（`VCRUNTIME140D.dll`、`ucrtbased.dll` 等）。JIT 发布 SHALL 优先使用完整的 Release Win32 BridgeToJIT 产物，缺失时使用仓库 Template Release 产物，MUST NOT 选用 Debug 桥或混用两套文件。缺少受控 Release 产物时必须明确失败并给出路径。

#### Scenario: Debug 和 Release 桥同时存在
- **WHEN** `.build/Debug` 与 `.build/Release` 都有完整桥文件
- **THEN** JIT 地图只复制 Release 桥

#### Scenario: 本地 Release 桥不完整
- **WHEN** 本地 Release 的任一必需文件缺失或为空，且 Template 四件套完整且非空
- **THEN** JIT 地图整组使用 Template，不复制本地半成品或 Debug 文件

#### Scenario: 干净机器加载
- **WHEN** 目标机器未安装 VS 且只有可再发行运行时
- **THEN** `LoadLibraryA` 可加载 JIT 桥，载荷正常启动

#### Scenario: 分发产物校验
- **WHEN** 构建回归检查 `FrameBuild/Template/BridgeToJIT.dll`
- **THEN** 不包含调试版 CRT 名称且包含 `VCRUNTIME140.dll`

### Requirement: 平台切换保留关键编译属性

在 Debug 和 Release 配置下，`FastMDX` 的 `AllowUnsafeBlocks` 与 `War3Frame` 的 `IsAotCompatible` SHALL 在 `AnyCPU`、`x86`、`x64` 三种平台上保持启用。解决方案的 C++/CLI BridgeToJIT 项目在 Debug/Release × Any CPU/x86/x64 下 SHALL 映射到其实际存在的 Win32 配置。

#### Scenario: 解决方案平台构建
- **WHEN** 使用 VS MSBuild 构建 Release|Any CPU、Release|x86 或 Release|x64
- **THEN** BridgeToJIT 选择 Win32 配置，不因不存在的 Release|x64 配置报 MSB8013

#### Scenario: 显式平台构建
- **WHEN** 以 `Platform=x86` 或 `Platform=x64` 构建相关项目
- **THEN** `FastMDX` 不因缺少 `AllowUnsafeBlocks` 报 `CS0227`，`War3Frame` 的属性求值显示 `IsAotCompatible` 和 `EnableAotAnalyzer` 均为 `true`

#### Scenario: 默认平台构建
- **WHEN** 以 `Platform=AnyCPU` 构建相关项目
- **THEN** 相关项目保留原有编译属性、目标架构和输出目录

### Requirement: 发布参数保留路径中的字面字符
构建链 SHALL 在传给 `dotnet publish` 的资源目标导入路径与发布输出路径中保留字面百分号、分号和逗号，MUST NOT 将这些字符作为属性分隔符或再次转义已生成的值。文件读写、产物查找及地图打包 SHALL 使用原始物理路径。

#### Scenario: 构建目录名含分号或逗号
- **WHEN** 发布输入可由 SDK 正常构建，但生成的目标文件或输出目录所在路径含分号或逗号
- **THEN** MSBuild 导入指定的 `assets.targets`，并将载荷写入指定的字面输出目录

#### Scenario: 目标路径含字面百分号
- **WHEN** 生成的目标文件路径包含字面 `%3B`，且项目其余路径受 SDK 支持
- **THEN** 导入字面 `%3B` 所在路径下的目标文件，而非替换为分号后的路径

#### Scenario: 导入目标内的生成源码路径
- **WHEN** `assets.targets` 通过 `Compile Include` 加入生成源码，且生成目录名含分号或字面 `%3B`
- **THEN** 编译器收到该源码的完整字面路径，生成载荷采用转换后的资源清单

### Requirement: 输出排空有上界
执行器 SHALL 在子进程退出或等待超时后，以有限宽限期排空重定向输出；宽限期结束后 MUST 使用已读取的尾部诊断返回结果，MUST NOT 因残留写端无限等待。

#### Scenario: 管道写端被残留进程持有
- **WHEN** 子进程已退出或已被清理，但其输出管道仍被其他进程持有
- **THEN** 执行器在宽限期内返回既有结果，诊断保留已读取部分

#### Scenario: 正常结束
- **WHEN** 子进程结束且管道随之关闭
- **THEN** 执行器返回完整输出与真实退出码，行为与修复前一致

### Requirement: CLI 配置拷贝与中断收尾

`appsettings.yml` SHALL 使用 `PreserveNewest` 拷贝到输出目录，MUST NOT 覆盖比仓库配置更新的输出副本。`-b` / `-r` 的帮助文本 SHALL 描述实际模式（JIT / AOT）。`run` 与 `multi` SHALL 使用与 `Ctrl+C` 关联的取消令牌；首次中断 SHALL 取消当前构建，受控子进程按既有清理范围结束，暂存地图 SHALL 被删除，CLI 返回非零。第二次中断 MAY 允许默认强制终止。被取消的子进程 SHALL 记录为警告而非失败错误。

#### Scenario: 中断构建

- **WHEN** `run` 构建期间收到第一次 `Ctrl+C`
- **THEN** 当前子进程按既有清理范围结束，暂存 `.w3x` 被删除，CLI 返回非零

#### Scenario: 配置副本较新

- **WHEN** 输出目录的 `appsettings.yml` 比仓库副本新
- **THEN** 构建不覆盖输出副本

#### Scenario: 文档与实际模式一致

- **WHEN** 查看 `-b` / `-r` 帮助
- **THEN** `-b` 描述 JIT 模式，`-r` 描述 AOT/Release 模式

### Requirement: CI 与 ANSI 路径缓解
仓库 SHALL 提供可在 Windows 上执行的 CI 脚本，构建回归宿主并运行 `generator`、`correctness`、`build` 三组。JIT callback 写入构建目录前 SHALL 先创建目录，并 SHALL 优先写入 8.3 短路径；路径不存在或系统禁用短名时 MUST 回退到规范化原路径。`ProcessRequest` SHALL 支持可选环境变量字典并由 `ProcessRunner` 传入子进程；fastcall 句柄回归 SHALL 同时覆盖默认分层编译与 `DOTNET_TieredCompilation=0` 的 x86 子进程。

#### Scenario: 本地/CI 回归

- **WHEN** 在 Windows 上执行 CI 脚本
- **THEN** 回归宿主构建成功，三组全部通过，任一失败返回非零

#### Scenario: 非 ASCII 构建目录

- **WHEN** 构建目录包含非 ASCII 字符
- **THEN** callback 的 `ModulePath` 使用可用的短路径；短名不可用时回退原路径且构建继续

#### Scenario: 子进程环境变量传递

- **WHEN** 使用带 `Environment` 的 `ProcessRequest` 启动子进程
- **THEN** 子进程实际收到指定环境变量；未指定时行为不变

### Requirement: 客户端测试日志按进程隔离

`Projects/test` 每个客户端进程 SHALL 使用独立日志文件名，不得固定打开所有实例共享的 `war3frame-client.log`。

#### Scenario: 两个客户端同时启动
- **WHEN** 两个 test payload 进程同时初始化日志
- **THEN** 两个进程均能创建/写入自己的日志文件，不因共享文件锁失败
