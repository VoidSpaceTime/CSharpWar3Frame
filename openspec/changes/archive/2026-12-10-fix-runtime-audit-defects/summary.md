# 总结：fix-runtime-audit-defects

## 结果

5 项运行时缺陷全部完成，SDK 回归可覆盖，无需启动 War3 客户端。

| 编号 | 缺陷 | 处理 | 回归 |
|---|---|---|---|
| R1 | Buff DoT 永远不造成伤害 | `DealDamageTickAction` 补齐外层 `source`/`target` | `R1-buff-dot-deals-damage` |
| R2 | 空间查询访问已删实体；攻击模拟重放 | 查询跳过 `IsNull`；每轮起始清空收集列表，删除前判空 | `R2-spatial-query-skips-deleted` |
| R3 | 施法者/技能删除后在途效果抛 NRE 且无法结算 | `GetStat` 对空技能返回 null；线形/区域/地面区域在施法者已删时完成或跳过结算 | `R3-effects-survive-deleted-source` |
| R4 | 负 `final` 使 `Math.Clamp` 抛异常；负回复不死亡 | 上界改 `max(0, final)`；负恢复与扣血到 0 走 `KillUnit` | `R4-negative-final-clamps`、`R4-negative-regen-kills` |
| R5 | 同步数值按区域格式编码导致锁步分叉 | 编解码统一 `InvariantCulture` | `R5-sync-format-culture-independent` |

## R3 验证（先红后绿）

- 先去掉 `GetStat` 空实体保护：`R3-effects-survive-deleted-source` 失败，`NullReferenceException: entity is null. id: 1`。
- 恢复保护并补齐线形/区域/地面区域守卫后：通过。
- 覆盖点：已删技能读属性、线形搜索、区域搜索、地面区域创建、地面区域周期伤害。

## R2 两个视角

1. **ECS 语义（Friflo 3.6.0）**：删除后的 `Entity.IsNull` 为 true；对空实体调用 `TryGetComponent` / `GetRelations` 会抛 `NullReferenceException`。查询与效果管线现在都在调用前判空。
2. **回归覆盖**：`R2-spatial-query-skips-deleted` 验证删除后、网格重建前查询不抛且不包含该实体；全量回归无重放。

## 验证

- `War3Frame` Debug Rebuild：0 错误。
- `correctness`：85/85。
- Debug / Release 全量：**189/189**。
- `openspec validate fix-runtime-audit-defects --strict`：通过。

## 剩余风险

- R3 的语义是“无来源则跳过依赖步骤”：施法者已删的地面区域不再结算周期伤害，但区域实体保留到 `Duration` 结束；这是有意的保守处理。
- R2 只让查询跳过已删实体，网格中的旧条目仍保留到下一次重建。
- 未启动 War3 客户端；本变更不新增原生调用，客户端视觉/锁步不在本变更验证范围。

## 改动文件

- `War3Frame/Src/Helpers/BuffHelper.cs`
- `War3Frame/Src/Helpers/SpatialGrid.cs`
- `War3Frame/Src/Systems/Unit/AttackSimulationSystem.cs`
- `War3Frame/Src/Helpers/AbilityHelper.Stat.cs`
- `War3Frame/Src/Systems/Ability/AbilityEffectSystems.cs`
- `War3Frame/Src/Helpers/AttributeHelper.cs`
- `War3Frame/Src/Core/Sync/SyncHelper.cs`
- `War3Frame/Src/Core/Sync/AsyncHelper.cs`
- `Projects/Regression/RuntimeCorrectnessRegression.cs`
- `Projects/Regression/README.md`
