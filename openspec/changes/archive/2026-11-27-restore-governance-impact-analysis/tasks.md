# 任务：restore-governance-impact-analysis

## 0. 提案

- [x] 0.1 `openspec new change restore-governance-impact-analysis`
- [x] 0.2 写 `proposal.md` / `tasks.md` / spec delta
- [x] 0.3 用户批准范围（2026-11-27 批准本治理整改规划第 3 项）
- [x] 0.4 取证：`grep 影响分析 openspec/specs/repository-governance/spec.md` = 0 命中；来源追溯到归档 `2026-08-13-establish-openspec-governance` 的 `Architect-level global impact analysis`

## 1. 实施

- [x] 1.1 新增 `specs/repository-governance/spec.md` delta：`ADDED Requirements / 多项目全局影响分析`
- [x] 1.2 确认 `AGENTS.md` 现有文本与新 requirement 一致，无需改动

## 2. 验证

- [x] 2.1 `openspec validate restore-governance-impact-analysis --strict` 0 error
- [x] 2.2 归档后 `openspec/specs/repository-governance/spec.md` 可 grep 到 `多项目全局影响分析` 与五个区域名（`:103`；五区域各命中 2–4 次）
- [x] 2.3 `openspec validate --all --strict` 仍全绿

## 3. 归档

- [x] 3.1 `summary.md`
- [x] 3.2 `openspec archive restore-governance-impact-analysis --yes`（归档为 `2026-11-27-restore-governance-impact-analysis`，`+1 added`）
