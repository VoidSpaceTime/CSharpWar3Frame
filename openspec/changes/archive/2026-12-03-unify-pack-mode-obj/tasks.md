# 任务：unify-pack-mode-obj

## 0. 提案

- [x] 0.1 写 `proposal.md` / spec delta
- [x] 0.2 用户批准（2026-12-03：统一用 obj）

## 1. 回归先行（先红）

- [x] 1.1 `build` 组新增 `pack-mode-is-obj`，断言三种模式打包参数均为 `obj`
- [x] 1.2 在未修复代码上 Release 分支为 `slk`，断言失败

## 2. 实施

- [x] 2.1 `Run.cs` 的 `CreatePackedMapAsync` 固定传 `"obj"`

## 3. 验证

- [x] 3.1 `Regression` Release 0 error
- [x] 3.2 `build` 组 10/10
- [x] 3.3 完整 `run -r` 流水线：配置加载 → AOT 发布 → `obj` 打包（7.3 MB）→ 直接启动 `war3.exe`，CLI 退出 0，进程存活且无 `.NET Runtime` 崩溃事件
- [x] 3.4 `openspec validate unify-pack-mode-obj --strict`；写 `summary.md`
