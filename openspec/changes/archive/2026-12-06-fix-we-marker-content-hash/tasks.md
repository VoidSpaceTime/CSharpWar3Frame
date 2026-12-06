# 任务：fix-we-marker-content-hash

## 0. 提案

- [x] 0.1 写 `proposal.md` / spec delta
- [x] 0.2 用户要求逐步处理 backlog P1（2026-12-06）

## 1. 回归先行（先红）

- [x] 1.1 `build` 组新增：地图未变不解包；项目与地图都变时产生备份
- [x] 1.2 在未修复代码上确认 1.1 失败

## 2. 实施

- [x] 2.1 新增内容摘要与 `.we` 标记类型
- [x] 2.2 `WE()` 写入 `map` / `project` 摘要
- [x] 2.3 `SyncW3xFile` 按摘要判定，冲突时备份
- [x] 2.4 旧格式标记按冲突处理

## 3. 验证

- [x] 3.1 `FrameBuild` 0 error
- [x] 3.2 `build` 组全绿
- [x] 3.3 `openspec validate fix-we-marker-content-hash --strict`；写 `summary.md`
