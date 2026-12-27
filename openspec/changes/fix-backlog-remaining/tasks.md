# 任务：fix-backlog-remaining

## 0. 提案与审核

- [x] 0.1 用户批准提案

## 1. 实施

- [x] 1.1 `GroupHelper.ApplyFilter` 统一施法者规则（删除快速路径）
- [x] 1.2 更新 `DomainRegression.SpatialSearch` 并新增施法者规则回归
- [x] 1.3 `ProcessRequest`/`ProcessRunner` 支持环境变量
- [x] 1.4 `HandleRefFastcallRegression` 新增 `DOTNET_TieredCompilation=0` x86 回归

## 2. 验证

- [x] 2.1 Debug/Release 全量回归 260/260
- [x] 2.2 `openspec validate fix-backlog-remaining --strict` 与 `--all --strict` 通过
- [x] 2.3 写 `summary.md`，归档
