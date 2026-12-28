# 任务：add-performance-baseline

## 0. 提案与审核

- [ ] 0.1 用户确认（预备实施，待审核归档）

## 1. 实施

- [x] 1.1 新增 `PerformanceBaseline.cs`（5 个场景）
- [x] 1.2 `Program.cs` 增加 `perf` 入口

## 2. 验证

- [x] 2.1 Release 构建并执行 `perf`，记录基线数字
- [x] 2.2 默认全量回归 Debug/Release 261/261
- [x] 2.3 `openspec validate add-performance-baseline --strict`
- [x] 2.4 写 `summary.md`（归档待确认）
