# 提案：补齐构建侧剩余 P3（生成器增量、CI、ANSI 路径）

- 状态：已实施并通过本地 CI 脚本
- 等级：`light`；复盘：`R1 Focused`（生成器输出一致性 + 构建回归）
- 来源：backlog P3

## Why

backlog 还剩三项构建侧 P3：

1. 三个注册生成器把 `INamedTypeSymbol` 收集后与 `CompilationProvider` 组合，每次编译都让输出缓存整体失效。
2. 仓库没有 CI，回归只能在本地跑。
3. JIT 回调通过 ANSI 的 `LoadLibraryA`/`SetDllDirectoryA` 加载模块，构建目录包含非 ANSI 字符时可能失败。

## What Changes

**生成器增量管线**

- 三个生成器在 `ForAttributeWithMetadataName` / `CreateSyntaxProvider` 的 transform 阶段计算类型名、Kind/Order、诊断与可见性，输出只携带可比较的记录，不再把整个 `Compilation` 传给 `RegisterSourceOutput`。
- 仅用一个 `bool` provider 判断当前是否框架自身编译，用于决定输出框架 partial 还是消费者 registrar。
- 诊断 ID、排序、注册内容与 marker 保持不变。

**CI**

- 新增 `eng/ci.ps1`：Release 构建回归宿主，依次运行 `generator`、`correctness`、`build` 三组。
- 新增 `.github/workflows/ci.yml`：Windows runner 上执行同一脚本。

**ANSI 路径缓解**

- 新增 `NativePath.Shorten`：用 `GetShortPathName` 把构建目录转为 8.3 短路径；路径不存在或系统禁用短名时回退规范化原路径。
- `Run.ProcessCallback` 写 callback 前先创建构建目录并写入短路径，降低非 ANSI 字符导致 JIT 加载失败的概率。
- 回归：`native-path-shortens-non-ascii` 与既有 `real-callback-contract` 按短路径断言。

## Non-Goals

- 不把 JASS 回调改成 `LoadLibraryW`/`SetDllDirectoryW`；完整 Unicode 路径仍需 JASS FFI 改造与客户端验证。
- 不处理生成器缓存之外的 P3 小项（`FrameHelper.SetPriority`、Action 回调生命周期、原生句柄 0 校验等）。
- CI 不运行需要 x86 运行时或 ILCompiler 下载的 `runtime` / `integration` 组。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame.Generator/` | 三个生成器改为增量记录管线 |
| `FrameBuild/` | `NativePath`、`Run.ProcessCallback` |
| `.github/`、`eng/` | CI 工作流与脚本 |
| `Projects/Regression/` | `build` 组新增短路径回归，callback 断言改用短路径 |
| `War3Frame/` | 不受影响 |

## Capabilities

- Modified Capabilities：`generated-registration` 增加增量管线约束；`reliable-build` 增加 CI 与 ANSI 路径缓解契约。

## 验收标准

1. `generator` 10/10、`correctness` 85/85、`build` 22/22。
2. Debug/Release 全量 190/190。
3. `eng/ci.ps1` 本地通过。
4. `openspec validate complete-p3-build-hardening --strict` 通过。

## 风险与回滚

- 生成器记录包含 `Location`，该文件变化时仍会失效；相比整份 `Compilation` 已明显收窄。输出内容由 generator 回归逐字校验。
- 8.3 短名在部分系统被禁用时自动回退原路径，行为与改动前一致。
- 回滚：恢复生成器旧管线、删除 CI 与 `NativePath` 调用。
