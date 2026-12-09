# 提案：清理构建侧死代码与未用依赖

- 状态：已实施并通过构建/回归
- 等级：`fast`（`skip_specs: true`，无行为契约变化）
- 来源：backlog P3（构建与 CLI）

## Why

backlog 列出若干无调用方或名称与实际用途不符的构建侧代码与依赖：

- `CommandManager.Clear()` 没有对应 CLI verb，也没有调用方；内部 `Directory.Delete(Temp)` 还是非递归删除。
- `DirectoryExtensions.FindFileUpwards` 注释称“向上查找文件”，但签名没有文件名参数，实际只返回祖先目录；全仓无调用方。
- `Microsoft.CodeAnalysis.CSharp.Scripting` 包没有任何 `CSharpScript` 使用；代码只需要 Roslyn 的解析/语法 API。
- `Projects/test/test.csproj` 的 `WAR3FRAME_NATIVE_AOT` 条件常量没有被任何源码引用。

## What Changes

- 删除 `FrameBuild/CommandManager/Clear.cs`。
- 删除 `DirectoryExtensions.FindFileUpwards`。
- 把 `Microsoft.CodeAnalysis.CSharp.Scripting` 替换为 `Microsoft.CodeAnalysis.CSharp`（同版本 5.9.0），保留现有 Roslyn API。
- 删除 `Projects/test/test.csproj` 中未使用的 `WAR3FRAME_NATIVE_AOT` 条件常量。

## Non-Goals

- 不改变任何公开 API、构建产物或运行行为。
- 不处理 `appsettings.yml` 覆盖、CLI 帮助/Ctrl+C、ANSI 路径加载，这些单独分步处理。

## Impact

| 区域 | 影响 |
|---|---|
| `FrameBuild/` | 删除死代码；依赖从 Scripting 收窄为 CSharp |
| `Projects/test/` | 删除未使用条件常量 |
| `War3Frame/`、`War3Frame.Generator/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/Regression/` | 回归应保持全绿 |

## 验收标准

1. `Projects/Regression` 与 `Projects/test` 构建 0 错误。
2. Debug/Release 全量回归 187/187。
3. `openspec validate cleanup-build-dead-code --strict` 通过。

## 风险与回滚

- 风险极低：删除项均无调用方。若外部脚本曾反射调用 `Clear()` 或使用 Scripting 包，需恢复文件/依赖。
- 回滚：从 git 恢复对应文件与 csproj 项。
