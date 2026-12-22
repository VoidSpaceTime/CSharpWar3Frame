# Reliable Build Delta

## ADDED Requirements

### Requirement: 客户端测试日志按进程隔离

`Projects/test` 每个客户端进程 SHALL 使用独立日志文件名，不得固定打开所有实例共享的 `war3frame-client.log`。

#### Scenario: 两个客户端同时启动
- **WHEN** 两个 test payload 进程同时初始化日志
- **THEN** 两个进程均能创建/写入自己的日志文件，不因共享文件锁失败

## MODIFIED Requirements

### Requirement: 资源转换保留契约

资源转换 SHALL 按方法签名保留默认/命名参数及显式表达式的源码求值顺序，派生代码进入构建目录且不改用户源清单。自定义资源输入省略扩展名时 SHALL 按该类型全部候选扩展查找（模型先 `.mdx` 再 `.mdl`）；自动派生的 `pickPath` SHALL 与实际复制到 resource 的文件扩展名一致。模型引用的非 replaceable 贴图 SHALL 支持从 `war3mapModel` 目录回退到公共资源根查找，同一归档路径的项目显式贴图优先。没有 `MDLX` 签名的自定义 `.mdl` 不得送入二进制 MDX parser，必须给出明确不支持诊断；原生资源引用不受影响。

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
- **WHEN** 自定义资源传入文本 `.mdl`
- **THEN** 构建或 ModelFormat 明确报告文本 MDL 不支持并返回失败
- **AND** 不报告误导性的二进制头解析堆栈作为唯一诊断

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

### Requirement: AOT 还原不被编译期生成器阻塞

仅在编译期运行的 Source Generator 项目 SHALL NOT 继承命令行的 `PublishAot` 或载荷平台；载荷项目以 Release AOT 参数还原和编译时，生成器 MUST 按 AnyCPU 普通分析器构建。

#### Scenario: 带 x86 环境属性的载荷
- **WHEN** 在继承环境变量 `Platform=x86` 的 VS 开发环境中以 `win-x86` 发布 NativeAOT 载荷
- **THEN** 生成器可在编译器进程加载，不出现 `CS8034`，载荷编译链接为 x86 NativeAOT 产物

#### Scenario: 以 AOT 参数构建载荷
- **WHEN** 对引用生成器的载荷项目执行 `dotnet build -c Release -r win-x86 --self-contained true -p:PublishAot=true`
- **THEN** 还原与编译成功，不出现 NETSDK1207，生成器照常输出注册代码
