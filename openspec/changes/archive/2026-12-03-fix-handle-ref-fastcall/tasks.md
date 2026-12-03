# 任务：fix-handle-ref-fastcall

## 0. 提案

- [x] 0.1 `openspec new change fix-handle-ref-fastcall`
- [x] 0.2 写 `proposal.md` / `design.md` / `tasks.md` / spec delta
- [x] 0.3 用户选定方案并授权自主实施（2026-11-01）；提案文本次日审阅

## 1. 回归先行（先红）

- [x] 1.1 H3 两个用例，在未修复代码上确认失败（x86 与 64 位子进程均 `TypeLoadException`）

## 2. 实施

- [x] 2.1 H1 `FastcallThunk`
- [x] 2.2 H2 `SetHandleReference` 改经转换桩；`War3.GetHandleReference`
- [x] 2.3 H4 test 客户端验证打印

## 3. 验证

- [x] 3.1 War3Frame Debug Rebuild：0 error，警告不增
- [x] 3.2 Debug / Release 全量回归（114/114）
- [x] 3.3 隔离副本 AOT 发布 test 与 demo，检查 x86 与 `main` 导出
- [x] 3.4 转换桩字节与 MASM 汇编结果逐字节一致
- [x] 3.5 R3 五个视角（含独立技术复核；2026-11-01 有条件通过，结论见 summary.md）
- [x] 3.6 写 `summary.md`，清理临时目录

## 4. 客户端（阻塞归档）

- [x] 4.1 `run test -b`（JIT）：游戏内日志 `handle ref: 1 -> 2 -> 1`，无异常（2026-12-03，等价载荷，`obj` 打包）。框架删除的单位/特效视觉消失未单独观测
- [x] 4.2 `run test -r`（AOT）：同上，`handle ref: 1 -> 2 -> 1`
- [x] 4.3 用户确认后归档（2026-12-03）
