# 提案：CLI 配置拷贝与 Ctrl+C 收尾

- 状态：已实施并通过构建/回归
- 等级：`fast`；复盘：`R0 Direct`
- 来源：backlog P3（`appsettings.yml` 覆盖、`-b` 帮助、无 Ctrl+C）

## Why

- `appsettings.yml` 使用 `CopyToOutputDirectory=Always`，每次构建都覆盖输出目录里的配置，用户在 `bin` 中的修改会丢失。
- `-b` 的帮助写“Debug模式”，实际映射到 `BuildModeEnum.Build`（JIT bridge）；`-r` 才是 AOT/Release，帮助文本与实际模式不一致。
- `Main` 没有处理 `Ctrl+C`；中断时 `finally` 清理可能来不及执行，`Maps/Test` 下可能残留 `X.<guid>.w3x` 暂存地图。

## What Changes

- `appsettings.yml` 改为 `PreserveNewest`：仓库配置比输出副本新时才拷贝，不覆盖用户在输出目录的修改。
- `pwd` 注释改为“必填，指向包含 Vendor/Projects 的仓库根目录”，与 `ValidateConfig` 的实际要求一致。
- `-b` / `-r` 帮助文本改为“JIT 模式” / “AOT/Release 模式”。
- `Main` 注册 `Console.CancelKeyPress`：首次中断取消 `CancellationToken`，`Run` / `LaunchAdditionalAsync` 使用该令牌；`ProcessRunner` 按既有清理范围结束子进程，`finally` 删除暂存地图，CLI 返回非零。第二次中断允许默认强制终止。
- `ExecuteAsync` 对被取消的子进程记录警告而不是失败错误。
- 回归 `build/run-honors-cancellation`：已取消令牌下 `Run` 不启动子进程并返回失败。

## Non-Goals

- 不改变 `BuildModeEnum` 名称或默认模式。
- 不处理 ANSI 路径加载、生成器静默失败，这些单独分步处理。
- 不保证强制杀进程时也能清理暂存文件；只覆盖可协作取消路径。

## Impact

| 区域 | 影响 |
|---|---|
| `CSharpWar3Frame/` | `Program.cs` 帮助文本与 Ctrl+C；csproj 拷贝策略 |
| `FrameBuild/` | `Run.ExecuteAsync` 取消日志；配置注释 |
| `Projects/Regression/` | `build` 组新增 1 条回归 |
| `War3Frame/`、`War3Frame.Generator/` | 不受影响 |

## Capabilities

- Modified Capabilities：`reliable-build` 增加配置拷贝与中断收尾契约。

## 验收标准

1. `CSharpWar3Frame` 与 `Projects/Regression` 构建 0 错误。
2. `build` 组 21/21；Debug/Release 全量 188/188。
3. `openspec validate fix-cli-cancel-and-config-copy --strict` 通过。

## 风险与回滚

- `PreserveNewest` 下，若输出副本时间戳更新但内容过期，仓库配置不会覆盖；需要用户显式删除输出副本。这是标准 MSBuild 行为。
- 回滚：恢复 `Always`、旧帮助文本与无令牌调用。
