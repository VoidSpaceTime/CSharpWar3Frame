## ADDED Requirements

### Requirement: AOT 还原不被编译期生成器阻塞
仅在编译期运行的 Source Generator 项目 SHALL NOT 继承命令行的 `PublishAot`；载荷项目以 Release AOT 参数还原和编译时，生成器项目 MUST 按普通分析器构建。

#### Scenario: 以 AOT 参数构建载荷
- **WHEN** 对引用生成器的载荷项目执行 `dotnet build -c Release -r win-x86 --self-contained true -p:PublishAot=true`
- **THEN** 还原与编译成功，不出现 NETSDK1207，生成器照常输出注册代码

### Requirement: 回归读取同配置产物
回归宿主 SHALL 从与自身相同构建配置的输出目录读取 CLI 产物，MUST NOT 固定读取另一配置下可能过期的产物。

#### Scenario: Debug 配置运行回归
- **WHEN** 以 Debug 构建并运行回归宿主
- **THEN** CLI 退出码用例使用 `bin/Debug` 下的 CLI 产物
