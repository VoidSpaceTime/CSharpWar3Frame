# 提案：WE 地图未变时仍刷新非缓存构建的暂存目录

- 状态：2026-12-06 已获批准、实施并通过验证
- 等级：`full`；复盘：`R2 Targeted`（同步分支与失败边界、实际入包输入）

## Why

已有 `.we` 标记且编辑器地图摘要未变时，`SyncW3xFile(false)` 删除标记后直接返回。不回写项目是正确的；但它也跳过了项目到暂存目录的复制。`PrepareMap(false)` 随后用旧暂存目录准备打包。

用当前代码在隔离目录实测：`unit.ini` 在项目中已为 `v2`，第一次进入构建工作区仍为 `v1`，新增文件未带入、已删除文件仍在；标记被消费后，同一份项目输入第二次才正确。

## What Changes

- WE 地图未变且未启用缓存时，先把当前项目 `w3x/` 刷新到暂存目录，成功后再消费 `.we` 标记。仍不解包、不回写项目。
- 保持显式缓存、WE 地图已修改和旧格式标记的既有处理。
- 增加回归，覆盖第一次构建的打包输入、缓存行为与同步失败后的标记保留。不启动 War3 或 WE。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | 修改 `SyncW3xFile` 的未保存分支；`run` 和 `we` 的非缓存准备会收到最新项目文件。 |
| `CSharpWar3Frame/` | 命令和参数不变，不影响启动。 |
| `War3Frame/` | 不改运行时、原生调用或玩法。 |
| `War3Frame.Generator/` | 不改生成器和输出。 |
| `Projects/` | `Regression` 增加用例；demo/test 源码和地图不改。 |

## Capabilities

- Modified Capabilities：`reliable-build` 明确 WE 回写与项目暂存刷新是两个方向。
