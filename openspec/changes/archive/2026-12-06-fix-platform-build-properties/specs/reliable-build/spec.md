## ADDED Requirements

### Requirement: 平台切换保留关键编译属性
在 Debug 和 Release 配置下，`FastMDX` 的 `AllowUnsafeBlocks` 与 `War3Frame` 的 `IsAotCompatible` SHALL 在 `AnyCPU`、`x86`、`x64` 三种平台上保持启用。

#### Scenario: 显式平台构建
- **WHEN** 以 `Platform=x86` 或 `Platform=x64` 构建相关项目
- **THEN** `FastMDX` 不因缺少 `AllowUnsafeBlocks` 报 `CS0227`，`War3Frame` 的属性求值显示 `IsAotCompatible` 和 `EnableAotAnalyzer` 均为 `true`

#### Scenario: 默认平台构建
- **WHEN** 以 `Platform=AnyCPU` 构建相关项目
- **THEN** 两个项目保留原有的编译属性、目标架构和输出目录
