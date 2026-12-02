# 提案：审查确认的运行时缺陷（fix-runtime-audit-defects）

## 元信息

- **Change ID**：`fix-runtime-audit-defects`
- **提案等级**：`full`（跨 Buff、空间索引、攻击模拟、效果管线、属性、同步多个系统）
- **复盘强度**：`R2 Targeted`
- **状态**：`待审核`
- **日期**：2026-11-01
- **目标一句话**：修复 5 个经读代码或运行时探针确认的缺陷，每项先写失败回归。
- **真实 War3 客户端验证**：不需要。改动不新增原生调用，回归宿主可以覆盖。

## Why

2026-11-01 审查中，以下缺陷经读代码确认；涉及运行时语义的部分已用 Friflo 3.6.0 / .NET 10.0.12 探针在 x64 与 x86 上实测：

| 编号 | 级别 | 问题 | 证据 |
|---|---|---|---|
| R1 | P1 | Buff 型 DoT 永远不造成伤害：`BuffHelper.cs:66-77` 只给内层 `DamageBase.source/target` 赋值，`DamageResolveSystem`（`AbilityEffectSystems.cs:1089`）读外层 `request.target`，为空就删除请求。其余 6 个 `new DamageRequest` 都给外层赋了值 | 读代码 |
| R2 | P1 | `SpatialGridSystem`（Interval 99，默认 0.03125 s）才重建网格；两次重建之间删除的实体留在格子里。`SpatialGrid.QueryCircle/Rect/Line/Cone`（`:108,143,191,236`）对它直接调用 `TryGetComponent`，抛 NRE，本 tick 后续系统全部跳过。`AttackSimulationSystem`（Immediate 124，每 tick）的 `_resolved`/`_ranged` 只在成功后清空（`:70,74`），中断后下一 tick 会重放；同一实体再次 `DeleteEntity` 也抛 NRE | 探针：已删实体的 `TryGetComponent`、`GetRelations`、第二次 `DeleteEntity` 都抛 `NullReferenceException: entity is null` |
| R3 | P1 | 施法者或技能被删除后，在途效果（弹道飞行中、地面区域存续中）读取它们：`AbilityHelper.GetStat`（`AbilityHelper.Stat.cs:100-102`）不判空就 `GetRelations`；`AbilityEffectSystems.cs:707` 不判空就读施法者 `Position`。抛出发生在结算标记之前，效果一直待结算，之后每一轮都再抛 | 两个子代理各自追到同一调用链；NRE 语义同 R2 探针 |
| R4 | P2 | 资源属性 final 没有下限。final 为负时 `Math.Clamp(x, 0, final)`（`AttributeHelper.cs:192,207`）抛 `ArgumentException`；`DamageResolveSystem`/`HealResolveSystem` 在删除请求前调用 `ModifyCurrent`，请求每 tick 重放。`AttrCalculationSystem.cs:77-78` 已用 `MathF.Max(0f, final)`，这两个入口没有 | 探针：`Math.Clamp(5f, 0f, -1f)` 抛 `'0' cannot be greater than -1` |
| R5 | P2 | 同步数值按当前区域格式转换：`SyncHelper.cs:180,188`、`AsyncHelper.cs:82-83,93`。sv-SE、nb-NO、fi-FI 的负号是 U+2212，zh-CN/en-US 客户端 `int.Parse` 抛 `FormatException`，各客户端结果不同，锁步状态分叉。仓库没有设置 InvariantGlobalization | 探针：`(-15).ToString()` 在 sv-SE 为 `−15`；在 zh-CN、en-US 下 `int.Parse` 失败 |

## What Changes

| 编号 | 改动 | 文件 |
|---|---|---|
| R1 | `DealDamageTickAction` 同时写外层 `source`/`target`，与其余创建点一致 | `Src/Helpers/BuffHelper.cs` |
| R2 | 四个 `Query*` 跳过 `IsNull` 实体；`AttackSimulationSystem` 在 `OnUpdate` 开头清空实例列表，删除前判 `IsNull` | `Src/Helpers/SpatialGrid.cs`、`Src/Systems/Unit/AttackSimulationSystem.cs` |
| R3 | `GetStat` 对已删技能返回 `null`（与 `GetAttr` 的空实体约定一致）；效果系统读取施法者或来源技能前判 `IsNull`，已删除时按“无来源”跳过本步并标记完成，交由 `EffectLifecycleSystem` 回收 | `Src/Helpers/AbilityHelper.Stat.cs`、`Src/Systems/Ability/AbilityEffectSystems.cs` |
| R4 | `SetCurrent`/`ModifyCurrent` 的上界改为 `max(0, final)` | `Src/Helpers/AttributeHelper.cs` |
| R5 | 同步数值编解码统一用 `CultureInfo.InvariantCulture`；实施时排查 `Core/Sync` 及其消费方的其他数值转换点 | `Src/Core/Sync/SyncHelper.cs`、`Src/Core/Sync/AsyncHelper.cs` |

## Non-Goals

- 主 tick 异常隔离（架构项，另议）。
- 同步解码失败时丢弃并记录（会改变失败行为，列入 `framework-design-decisions/backlog.md`）。
- 子代理报告、未逐条复核的其余 P2/P3（见同一 backlog）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 受影响：5 个文件的局部修正；不新增原生调用，不改组件、系统 order 与生成器输出 |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/` | 不受影响 |
| `CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `Regression/` 的 `correctness` 组新增用例；`test`/`demo` 不改 |

R5 对 zh-CN、en-US 客户端的编码输出不变，不需要协议迁移。

## 验收标准

1. 先红：每项回归在未修复代码上失败，原因与缺陷一致。
   - R1：Buff tick 系统与 `DamageResolveSystem` 联动，DoT 每跳扣血并产生 `DamageEvent`。
   - R2：实体删除后、网格重建前查询不抛异常且结果不含它；`AttackSimulationSystem` 不重复结算。
   - R3：弹道飞行中删除技能与施法者，到达时不抛异常，效果被回收。
   - R4：负 PercentAdd 把 Health final 压到负数后，伤害与治疗请求被消费且不抛异常，current 为 0。
   - R5：sv-SE 下编码、zh-CN 下解码 `-1.5` 与 `-15`，结果一致。
2. War3Frame Debug Rebuild 0 error，警告不增；Debug/Release 全量回归通过。
3. `openspec validate fix-runtime-audit-defects --strict` 通过。

## 风险与回滚

- R3 改变“施法者或技能已删除”时的效果语义：从抛异常、管线停摆，改为跳过依赖它们的步骤。这沿用了 `DealDamageTickAction` 中“无有效来源则跳过”的既有约定，需要你确认。
- R2 只让查询跳过已删实体；格子里的旧条目仍保留到下一次重建。
- 五项相互独立，按文件回滚。
