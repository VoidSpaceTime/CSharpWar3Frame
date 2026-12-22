# Reliable Build Delta

## MODIFIED Requirements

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
