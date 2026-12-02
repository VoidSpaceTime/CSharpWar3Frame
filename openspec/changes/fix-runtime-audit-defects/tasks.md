# 任务：fix-runtime-audit-defects

## 0. 提案

- [x] 0.1 `openspec new change fix-runtime-audit-defects`
- [x] 0.2 写 `proposal.md` / `design.md` / `tasks.md` / spec delta
- [ ] 0.3 用户批准范围（R1–R5 可分项批准；R3 的语义变化需单独确认）

## 1. 回归先行（先红）

- [ ] 1.1 `correctness` 组新增 R1–R5 用例（场景见 proposal 验收标准 1）
- [ ] 1.2 在未修复代码上确认 5 个用例失败，原因与缺陷一致

## 2. 实施

- [ ] 2.1 R1 `BuffHelper.DealDamageTickAction`
- [ ] 2.2 R2 `SpatialGrid.Query*`、`AttackSimulationSystem`
- [ ] 2.3 R3 `GetStat` 与效果系统处理点（按 design §3 先 grep 全量清单）
- [ ] 2.4 R4 `AttributeHelper.SetCurrent/ModifyCurrent`
- [ ] 2.5 R5 `SyncHelper`、`AsyncHelper` 及排查出的其他转换点
- [ ] 2.6 更新 `Projects/Regression/README.md` 的 `correctness` 组说明

## 3. 验证

- [ ] 3.1 War3Frame Debug Rebuild 0 error，警告不增
- [ ] 3.2 Debug/Release 全量回归通过
- [ ] 3.3 R2：视角 1 ECS 语义（Friflo 3.6.0），视角 2 回归覆盖，各有证据与 verdict
- [ ] 3.4 `openspec validate fix-runtime-audit-defects --strict`；写 `summary.md`；清理临时文件
- [ ] 3.5 用户确认后归档
