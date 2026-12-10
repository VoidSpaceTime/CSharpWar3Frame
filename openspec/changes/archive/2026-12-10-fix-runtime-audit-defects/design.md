# 设计：fix-runtime-audit-defects

## 1. 沿用的既有约定

| 约定 | 出处 | 用于 |
|---|---|---|
| 空实体读数按 0 / null 处理，不抛异常 | `AttributeHelper.GetAttr`：`if (unit.IsNull) return null;` | R3 的 `GetStat` |
| 无有效来源的伤害跳过 | `BuffHelper.DealDamageTickAction`：`if (sourceUnit.IsNull) return;` | R3 施法者已删除 |
| 资源当前值夹紧下限为 0 | `AttrCalculationSystem`：`MathF.Max(0f, attr.finalValue)` | R4 |

## 2. R2：为什么不在删除时清理网格

网格每次重建都会 `Clear()` 后重新插入。要在删除时清理，需要反向索引并改动所有删除路径。查询时跳过 `IsNull` 只改 4 处，且与“下一次重建自然清除”一致。

`AttackSimulationSystem` 在 `OnUpdate` 开头清空 `_resolved`/`_ranged`：上一轮如果中断，已结算的请求不会被重放；删除前判 `IsNull`，避免对同一实体第二次 `DeleteEntity`。

## 3. R3：处理点

实施时先 grep `AbilityEffectSystems.cs` 中所有对 `source.caster`、`sourceAbility`、`GetStat`、`EffectFormulaRegistry.Resolve` 的调用，逐一处理，并在 summary 列出清单。审查已定位的点：

| 位置 | 处理 |
|---|---|
| `AbilityHelper.Stat.cs:100-102` `GetStat` | 技能 `IsNull` 时返回 `null`，调用方按 0 处理 |
| `AbilityEffectSystems.cs:707` LineSearch 读施法者位置 | 施法者 `IsNull`：本步无目标，标记完成 |
| `:646` AreaSearch 半径回退 | 经 `GetStat` 修复后按 0 |
| `:887`、`:1417`、`:1492` 伤害 / 地面区域 / 反应公式 | 来源技能或施法者 `IsNull`：跳过结算，标记完成 |

## 4. R5：范围

`SyncHelper.EncodeFloat/DecodeFloat`，`AsyncHelper.SendAction` 中的 `int.ToString()`。实施时 grep `Core/Sync` 及其消费方的 `int.Parse`、`float.Parse`、`.ToString()`，一并改为 InvariantCulture。不改 `Parse` 为 `TryParse`（会改变失败行为，见 Non-Goals）。
