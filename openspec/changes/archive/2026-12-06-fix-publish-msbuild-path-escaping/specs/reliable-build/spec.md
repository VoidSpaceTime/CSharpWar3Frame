## ADDED Requirements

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
