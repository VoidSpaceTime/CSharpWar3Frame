# 提案：修复 AOT 发布还原失败与构建回归缺口（fix-build-publish-gaps）

## 元信息

- **Change ID**：`fix-build-publish-gaps`
- **提案等级**：`light`
- **复盘强度**：`R2 Targeted`（命中“构建/发布契约”触发器）
- **状态**：`已实施`（2026-11-01 用户批准 P1–P4 全部；2026-11-01 用户确认归档；未提交）
- **日期**：2026-11-01
- **目标一句话**：让 `run <project> -r`（Release / NativeAOT）的还原与编译阶段不再被生成器项目拦截，并补上能发现这类问题的回归。
- **真实 War3 客户端验证**：不需要。本变更不改任何运行时代码。

## 1. Why

`FrameBuild/CommandManager/Run.cs:99-101` 的 Release 发布命令为 `dotnet publish <payload>.csproj -c Release -r win-x86 --self-contained true -p:PublishAot=true ...`。

在干净的隔离副本上执行同一命令，1 秒内失败：

```
Microsoft.NET.Sdk.FrameworkReferenceResolution.targets(120,5): error NETSDK1207: 目标框架不支持提前编译 [War3Frame.Generator.csproj]
```

单独执行 `dotnet restore -r win-x86 -p:PublishAot=true` 也报同样错误。原因是命令行的 `PublishAot` 是全局属性，会传给经 `ProjectReference` 引用的 netstandard2.0 生成器项目，SDK 在还原阶段（`ProcessFrameworkReferences`）拒绝它。所有引用生成器的载荷项目（`test`、`demo`、`new` 脚手架）都会失败。本机 NuGet 缓存在本轮之前没有任何 ILCompiler 包，说明 Release 路径从未在本机走通。

同轮发现的小缺口：

- `integration/cli-failure-exit-codes`（`IntegrationRegression.cs:30`）写死复制 `CSharpWar3Frame/bin/Release/net10.0`。用 Debug 跑回归时测的是旧的 Release 产物；本轮检查时它比 Debug 产物旧一个月（2026-10-01 vs 2026-11-01）。这次源码未变，没有造成误判，但属于潜在风险。
- 生成器的 4 个诊断（`WFGEN001`–`WFGEN004`）没有发布跟踪，每次构建都报 `RS2008`。
- 回归 README 写 `existing` 组为 11 个场景，实际为 14 个；`item-ground`、`item-cost` 两组未列出。

## 2. What Changes

| 编号 | 改动 | 文件 |
|---|---|---|
| P1 | 生成器项目把 `PublishAot` 设为本地属性并固定为 `false`（`TreatAsLocalProperty="PublishAot"`）；生成器只在编译期运行，不参与 AOT | `War3Frame.Generator/War3Frame.Generator.csproj` |
| P2 | 新增 `integration/test-aot-restore-build`：把 `War3Frame`、`War3Frame.Generator`、`Projects/test` 复制到临时目录，执行 `dotnet build -c Release -r win-x86 --self-contained true -p:PublishAot=true`，要求成功。用 `build` 而不是 `publish`，因为完整发布会被 §3 的 Fastcall 问题阻塞 | `Projects/Regression/IntegrationRegression.cs` |
| P3 | `cli-failure-exit-codes` 按回归宿主自身的构建配置选择 CLI 产物目录 | `Projects/Regression/IntegrationRegression.cs` |
| P4 | 新增 `AnalyzerReleases.Shipped.md` / `AnalyzerReleases.Unshipped.md` 并作为 `AdditionalFiles` 引入，登记 4 个诊断，消除 `RS2008`；同时修正 README 的场景数与组表 | `War3Frame.Generator/`、`Projects/Regression/README.md` |

## 3. Non-Goals

- **完整 AOT 发布仍被 `JassVM.cs:193` 阻塞**：P1 之后，ILC 在 `War3.JassVM.SetHandleReference` 报 `NotImplementedException: GetCookieForPInvokeCalliSig`。原因是 `delegate* unmanaged[Fastcall]` calli。另做的 x86 探针显示 CoreCLR 10.0.12 x86 JIT 对同样写法抛 `TypeLoadException: Unsupported unmanaged calling convention`，`Thiscall` 正常。`HandleHelper.HandleAdd/HandleRemove` 的 15 个调用点都经过这里。修复属于运行时互操作，需要单独提案和客户端验证。本变更只把失败点从还原阶段移到 ILC。
- `dotnet build CSharpWar3Frame.slnx` 对 `BridgeToJIT.vcxproj` 报 MSB4278：dotnet CLI 不带 VC targets，属于环境限制。VS MSBuild 在隔离输出目录中可以构建成功（Debug|Win32）。
- 既有 nullable 警告（CS8625/CS8601/CS8618/CS8629）、`Serilog 4.4.1-dev-02443` 预发布依赖。

## 4. Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 不受影响，无源码改动 |
| `War3Frame.Generator/` | 受影响：csproj 属性与 2 个 `AdditionalFiles`。生成逻辑与输出不变 |
| `FrameBuild/` | 无代码改动。Release 发布越过还原阶段，随后停在 §3 的 ILC 错误 |
| `CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `Regression/` 新增 1 个用例、修改 1 个用例、更新 README；`test/`、`demo/` 不改 |
| `BridgeToJIT/` | 不受影响 |

## 5. 验收标准

1. P2 在修复前失败（NETSDK1207），修复后通过。
2. `dotnet build War3Frame/War3Frame.csproj -c Debug -t:Rebuild` 0 error，`RS2008` 为 0，其余警告数不变。
3. Debug 与 Release 全量回归通过（现有 111 项 + 新增 1 项）。
4. 在隔离副本执行 `Run.cs` 原样 AOT 发布命令，错误从 NETSDK1207 变为 §3 的 ILC 错误，不出现新错误。
5. `openspec validate fix-build-publish-gaps --strict` 通过。

## 6. 风险

- P2 每次运行都要从头编译一次，首次运行还需下载 ILCompiler 包（本机缓存约 157 MB）。integration 组耗时会增加，实测值写入 summary。
- `TreatAsLocalProperty` 只影响生成器自身的求值；未显式传 `PublishAot` 的普通构建，结果与现在相同。
- 回滚：四项各自独立，可以按文件 revert。
