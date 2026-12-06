# 提案：修正仓库迁移后的本机启动配置

- 状态：用户于 2026-12-06 指定更新配置，已实施；等级 `fast`，复盘 `R0`。
- 仅修正本机路径，无行为 delta（`skip_specs: true`）。

## Why

仓库已搬到 `C:/Users/Space/Documents/CSharp/CSharpWar3Frame`，但源码及现有 CLI 输出旁的配置仍引用多一层 `CSharp` 的旧路径。实跑 Debug CLI `--help` 在读取配置时报告 `WE.exe/KKWE.exe 不存在`，退出 `1`。复用同一 CLI 的隔离副本，仅更新三个路径后，配置加载成功并退出 `0`。

## What Changes

只更新 `CSharpWar3Frame/appsettings.yml` 的 `pwd`、`we`、`w3x2lni`，指向当前仓库及现有工具。保留 `war3`、`assets`、`EverConfig.cfg` 和全部启动逻辑，不引入新配置键或路径解析规则。

## Impact

- `CSharpWar3Frame/`：本机配置值更新；重建后核对输出旁的配置。`FrameBuild/`：通过现有配置加载新路径，不改实现；`War3Frame/`、`War3Frame.Generator/`、`Projects/`：无源码、编译契约或运行时改动。
- 用当前 Windows SDK 构建 CLI，实跑 `--help` 预期退出 `0`；核对有效 WE 目录可找到 `bin/YDWEConfig.exe`。不启动 War3 或 WE。
- 配置仍是本机绝对路径，不承诺跨机器可移植。回滚只需还原该文件的三个值。
