# 提案：构建属性不再随平台丢失

- 状态：已实施并通过 SDK 验证（2026-12-06）
- 等级：`full`；复盘：`R2 Targeted`（属性求值与真实编译）
- 对应待办：`framework-design-decisions/backlog.md` 的 B4

## Why

当前 Windows SDK 实测：`Release|x86` 下 `FastMDX` 的 `AllowUnsafeBlocks=false`，构建报 14 条 `CS0227`；`War3Frame` 的 `IsAotCompatible`、`EnableAotAnalyzer` 均为空。`Release|x64` 的属性求值同样异常，而 `AnyCPU` 正常。

## What Changes

- 将 `FastMDX` 的 `AllowUnsafeBlocks` 和 `War3Frame` 的 `IsAotCompatible` 移至各自项目的无条件 `PropertyGroup`。
- 增加真实 MSBuild 属性求值回归，并实编两个项目。保留 `PlatformTarget`、输出目录、发布参数与生成器配置的现状。

## Capabilities

- Modified Capabilities：`reliable-build` 新增各平台的构建属性契约。

## Impact

| 区域 | 影响 |
|---|---|
| `FastMDX/` | 构建属性启用不再依赖平台；不改模型逻辑。 |
| `War3Frame/` | 显式 x86/x64 构建保留 AOT 兼容检查配置；不改运行时代码。 |
| `War3Frame.Generator/` | 不改分析器引用、生成代码或 `PublishAot` 属性隔离。 |
| `FrameBuild/` | 依赖库可按相同配置编译，不改变构建编排或地图打包行为。 |
| `CSharpWar3Frame/` | CLI 参数、配置和启动路径不变。 |
| `Projects/` | `Regression` 增加构建属性回归；demo/test 源码不动。 |

## 验收

在 Debug/Release 的 `AnyCPU`、`x86`、`x64` 下核对三个目标属性，并实编两个项目；`build` 组通过。不启动 War3。本变更不宣称新增平台的发布或运行时支持。
