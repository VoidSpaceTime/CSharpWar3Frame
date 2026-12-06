# 任务：fix-platform-build-properties

- [x] 复现 FastMDX x86 `CS0227`，确认关键属性随平台丢失。
- [x] 用户于 2026-12-06 批准本提案。
- [x] 新增基于真实属性求值的回归，旧配置下 `build` 组 12/13，只失败于新增用例。
- [x] 移动两个项目的目标属性；不改其余配置。
- [x] 执行属性与真实编译矩阵、`build` 组，并记录 R2 两个视角的证据。
- [x] 严格校验通过，记录 `summary.md`；正式归档以 `openspec archive` 结果为准。
