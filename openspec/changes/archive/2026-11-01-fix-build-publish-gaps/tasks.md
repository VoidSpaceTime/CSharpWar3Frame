# 任务：fix-build-publish-gaps

## 0. 提案

- [x] 0.1 `openspec new change fix-build-publish-gaps`
- [x] 0.2 写 `proposal.md` / `tasks.md` / spec delta
- [x] 0.3 用户批准范围（2026-11-01：P1–P4 全部）

## 1. 回归先行（先红）

- [x] 1.1 `IntegrationRegression` 新增 `test-aot-restore-build`，在未修复代码上确认 NETSDK1207 失败（同时 P3 断言报 Release 产物配给 Debug 宿主）

## 2. 实施

- [x] 2.1 P1 `War3Frame.Generator.csproj`：`TreatAsLocalProperty="PublishAot"` + `<PublishAot>false</PublishAot>`
- [x] 2.2 P3 `cli-failure-exit-codes` 按宿主 `AssemblyConfiguration` 选择 CLI 产物目录
- [x] 2.3 P4 新增 `AnalyzerReleases.Shipped.md` / `AnalyzerReleases.Unshipped.md` 并加入 `AdditionalFiles`
- [x] 2.4 P4 更新 `Projects/Regression/README.md` 场景数与组表

## 3. 验证与收尾

- [x] 3.1 `dotnet build War3Frame/War3Frame.csproj -c Debug -t:Rebuild`：0 error，`RS2008` 为 0，其余警告数不变
- [x] 3.2 Debug 与 Release 全量回归通过（112/112）
- [x] 3.3 隔离副本执行 `Run.cs` 原样 AOT 发布命令，失败点移到 Fastcall ILC 错误
- [x] 3.4 R2：视角 1 MSBuild/SDK 语义，视角 2 回归覆盖，各有证据与 verdict
- [x] 3.5 写 `summary.md`，清理临时目录
- [x] 3.6 归档前等待用户确认（2026-11-01 用户确认归档；未提交）
