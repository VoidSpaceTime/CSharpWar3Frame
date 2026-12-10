# 任务：fix-runtime-audit-defects

## 0. 提案

- [x] 0.1 `openspec new change fix-runtime-audit-defects`
- [x] 0.2 写 `proposal.md` / `design.md` / `tasks.md` / spec delta
- [x] 0.3 用户批准 R1（2026-12-04）、R4（2026-12-06）；2026-12-10 批准补 R3；R5 随同步加固完成

## 1. 回归先行（先红）

- [x] 1.1 `correctness` 组新增 R1、R2、R3、R4、R5 用例（`R1-buff-dot-deals-damage`、`R2-spatial-query-skips-deleted`、`R3-effects-survive-deleted-source`、`R4-negative-final-clamps`、`R4-negative-regen-kills`、`R5-sync-format-culture-independent`）
- [x] 1.2 未修复代码上确认失败：R1 `expected 90, got 100`；R2 `entity is null`；R4 `'0' cannot be greater than -1` 与 `expected 0, got -10`；R5 sv-SE 编码出 `−15`（U+2212）而非 `-15`

## 2. 实施

- [x] 2.1 R1 `BuffHelper.DealDamageTickAction`：外层 `source`/`target` 补齐
- [x] 2.2 R2 `SpatialGrid.Query*` 跳过 `IsNull` 实体；`AttackSimulationSystem` 每轮起始清空收集列表并在删除前判空
- [x] 2.3 R3 `GetStat` 对空技能返回 null；线形/区域/地面区域在施法者已删时完成或跳过结算
- [x] 2.4 R4 `AttributeHelper.SetCurrent/ModifyCurrent` 上界改为 `max(0, final)`；负恢复与生命消耗到 0 时经 `UnitHelper.KillUnit` 进入死亡
- [x] 2.5 R5 `SyncHelper.EncodeFloat/DecodeFloat` 与新增 `SyncHelper.EncodeInt` 统一走 `InvariantCulture`，`AsyncHelper` 改调用 `EncodeInt`；仓库内 `KKApi` 的 `TryParse` 属 vendored 层未改，单独记为后续项
- [x] 2.6 更新 `Projects/Regression/README.md` 的 `correctness` 组说明

## 3. 验证

- [x] 3.1 War3Frame Debug Rebuild 0 error，警告不增
- [x] 3.2 Debug/Release 全量回归通过
- [x] 3.3 R2：视角 1 ECS 语义（Friflo 3.6.0），视角 2 回归覆盖，各有证据与 verdict
- [x] 3.4 `openspec validate fix-runtime-audit-defects --strict`；写 `summary.md`；清理临时文件
- [ ] 3.5 用户确认后归档
