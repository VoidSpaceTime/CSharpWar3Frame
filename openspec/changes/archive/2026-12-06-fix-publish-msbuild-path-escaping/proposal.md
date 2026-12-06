# 提案：修正发布路径的 MSBuild 参数转义

- 状态：已实施并通过 SDK 验证；CLI 两处转义及 `Compile Include` 扩展范围均于 2026-12-06 获批准。
- 等级：`full`；复盘：`R2 Targeted`（命令行求值与发布产物）
- 对应待办：`framework-design-decisions/backlog.md` 的 `CustomBeforeDirectoryBuildTargets` 路径问题

## Why

`FrameBuild/CommandManager/Run.cs` 将 `assets.targets` 的路径直接拼入 `-p:CustomBeforeDirectoryBuildTargets=…`，并把原始输出路径传给 `dotnet publish -o`。隔离验证发现，两处都会把路径里的分号、逗号解释为属性分隔符，导致 `MSB1006`。只修第一个参数，发布仍可能失败。

真实资源回归进一步确认：两处参数转义后，`assets.targets` 已导入，但它的 `Compile Include` 把未经转义的 `MSBuildThisFileDirectory` 拼到文件路径上。MSBuild 再次拆分目录并误解码字面 `%3B`，最终报 `CS2001`。

## What Changes

- 在交给 `dotnet publish` 的目标导入路径和 `-o` 输出路径上做 MSBuild 转义；保留物理路径供产物检查、打包和 callback 使用。
- `AssetManifest.cs` 用已有的 `EscapeMsbuild` 转义生成源码的完整路径，再写入 `Compile Include`。不改 `Compile Remove`、资源内容或条件。
- 增加真实 SDK 回归，证明生成目标生效且 DLL 写入字面输出目录。不启动 War3/WE。

## Non-Goals

- 不改打包格式、JIT/AOT 模式、地图启动器或资源清单语义。
- 不承诺任意特殊字符的项目根目录均可发布。隔离样例中，项目路径本身含字面 `%3B` 时，SDK 还原仍会因路径被解释而报 `NETSDK1004`；不在本次绕过。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | 调整 `PublishProject` 的两个路径参数，以及生成资源清单目标的 `Compile Include`。 |
| `CSharpWar3Frame/` | CLI 接口、配置和启动参数不变；相同 `run` 命令不再因上述参数分隔失败。 |
| `War3Frame/` | 不改运行时、原生调用或初始化。 |
| `War3Frame.Generator/` | 不改生成代码或构建参数传递契约。 |
| `Projects/` | `Regression` 增加真实发布回归；demo/test 不改。 |

## Capabilities

- Modified Capabilities：`reliable-build` 增加发布路径参数契约。
