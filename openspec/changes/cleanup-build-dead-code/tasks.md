# 任务：cleanup-build-dead-code

## 0. 提案

- [x] 0.1 确认 `Clear()`、`FindFileUpwards`、Scripting 包与 `WAR3FRAME_NATIVE_AOT` 均无使用方

## 1. 实施

- [x] 1.1 删除 `FrameBuild/CommandManager/Clear.cs`
- [x] 1.2 删除 `DirectoryExtensions.FindFileUpwards`
- [x] 1.3 `Microsoft.CodeAnalysis.CSharp.Scripting` → `Microsoft.CodeAnalysis.CSharp`
- [x] 1.4 删除 `WAR3FRAME_NATIVE_AOT` 条件常量

## 2. 验证

- [x] 2.1 `Projects/Regression` 构建 0 错误
- [x] 2.2 `Projects/test` 构建 0 错误
- [x] 2.3 Debug/Release 全量 187/187
- [x] 2.4 `openspec validate cleanup-build-dead-code --strict`
