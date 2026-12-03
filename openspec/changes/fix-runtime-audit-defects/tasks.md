# 任务：fix-runtime-audit-defects

## 0. 提案

- [x] 0.1 `openspec new change fix-runtime-audit-defects`
- [x] 0.2 写 `proposal.md` / `design.md` / `tasks.md` / spec delta
- [x] 0.3 用户批准 R1（2026-12-04「先做吧」）；R2–R5 未批准

## 1. 回归先行（先红）

- [x] 1.1 `correctness` 组新增 R1、R2 用例（`R1-buff-dot-deals-damage`、`R2-spatial-query-skips-deleted`）
- [x] 1.2 未修复代码上确认失败：R1 `expected 90, got 100`；R2 `NullReferenceException: entity is null`

## 2. 实施

- [x] 2.1 R1 `BuffHelper.DealDamageTickAction`：外层 `source`/`target` 补齐
- [x] 2.2 R2 `SpatialGrid.Query*` 跳过 `IsNull` 实体；`AttackSimulationSystem` 每轮起始清空收集列表并在删除前判空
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
