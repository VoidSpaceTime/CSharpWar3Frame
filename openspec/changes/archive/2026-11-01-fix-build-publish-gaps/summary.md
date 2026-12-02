# 实施总结：fix-build-publish-gaps

- **等级 / 复盘强度**：`light` / `R2 Targeted`
- **批准**：2026-11-01，P1–P4 全部。

P1 在生成器项目上声明 `TreatAsLocalProperty="PublishAot"` 并固定 `PublishAot=false`。P2 新增 `integration/test-aot-restore-build`，在临时副本上以 `Run.cs` 的 AOT 参数执行 `dotnet build` test。P3 让 `cli-failure-exit-codes` 按宿主 `AssemblyConfiguration` 选择 CLI 产物，并断言产物配置与宿主一致。P4 新增 `AnalyzerReleases.{Shipped,Unshipped}.md` 登记 WFGEN001–004，并修正回归 README（场景数、`item-ground` / `item-cost` 组、AOT 说明）。没有改动 `War3Frame/`、`FrameBuild/`、CLI 或任何运行时代码。

## 验证

| 项 | 结果 |
|---|---|
| 先红（Debug 宿主，`integration` 组） | 2 项失败，原因与缺陷一致：`cli-failure-exit-codes` 报 “CLI artifact configuration Release matches host Debug”；`test-aot-restore-build` 报 NETSDK1207 |
| `dotnet build War3Frame/War3Frame.csproj -c Debug -t:Rebuild` | 0 error；`RS2008` 8→0（日志原始计数，唯一 4 处）；CS8625 346、CS8601 12、CS8618 4 不变；无其他 RS20xx |
| 全量回归 | Debug 112/112（17 秒）、Release 112/112（16 秒）；改动前 111/111（17 秒 / 13 秒） |
| 隔离副本按 `Run.cs` 原样 AOT 发布 test | NETSDK1207 出现 0 次；失败点移到 ILC：`Code generation failed for method '[War3Frame]War3Frame.War3+JassVM.SetHandleReference(native int,bool)'`（`NotImplementedException: GetCookieForPInvokeCalliSig`），唯一错误码 MSB3073 |
| `openspec validate fix-build-publish-gaps --strict` | valid |

### R2 视角

| 视角 | 证据 | verdict |
|---|---|---|
| 1 MSBuild/SDK 语义 | 生成器副本放到仓库外求值：新 csproj 无论是否传 `-p:PublishAot=true`，`PublishAot` 都是 `false`；旧 csproj 分别为空和 `true`。`_RequiresILLinkPack`、`EnableAotAnalyzer`、`EnableTrimAnalyzer`、`IsAotCompatible`、`IsTrimmable` 在四种组合下完全相同。新旧 csproj 在同一路径构建的生成器 DLL SHA256 相同（`BA1640518E5A7386…`），生成器输出不变。仓库内两次构建之间隔了一次提交，哈希不可比，因此改在仓库外对比 | 通过 |
| 2 回归覆盖 | P2、P3 先红后绿；`scaffold-jit-publish`、`test-jit-publish` 在两种配置下通过，JIT 发布不受影响；`new` 脚手架复制生成器项目，自动带上 P1 | 通过 |

## 剩余风险

- 完整 AOT 发布仍被 `JassVM.cs:193` 的 Fastcall calli 阻塞，另由 `fix-handle-ref-fastcall` 处理。
- P2 首次运行需下载约 157 MB ILCompiler 包。
