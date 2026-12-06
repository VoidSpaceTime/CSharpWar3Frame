# 提案：引导期间目标丢失必须打断

- 状态：2026-12-06 已获批准、实施并通过 SDK 验证（S1）
- 等级：`light`；复盘：`R0 Direct`
- 来源：技能/施法模块梳理 S1

## Why

`ChannelingSystem` 只检查施法者死亡、受控与技能实体删除，不检查 `CastState.targetUnit`：

- 目标在引导中死亡，引导继续走完并继续触发 `OnChannelTick` 效果。
- 目标实体被删除后 `CastState.targetUnit` 变成 `IsNull`，旧的前摇复查 `!targetUnit.IsNull && !IsAlive(...)` 会整条跳过，等于没查。

回归在旧代码上确认失败：`target death clears the channel`。

## What Changes

- `CastState` 增加 `hasUnitTarget`：施法开始时快照是否带单位目标，用于区分“本来就是点/无目标”和“目标已被删除”。
- 新增 `CastingSystem.IsUnitTargetLost(cast)`：`hasUnitTarget && (targetUnit.IsNull || !UnitHelper.IsAlive(targetUnit))`。
- 前摇完成点与引导推进统一使用该判定：前摇走 `InterruptCast`（不提交效果），引导走 `InterruptChannel`（触发 `OnInterrupted` 并按规则进冷却）。
- 点目标与无目标施法行为不变。

## Non-Goals

- 不改走位施法途中目标丢失的处理（到达后由完成点判定）。
- 不实现被动触发、挂载请求收敛等 S2/S4 项。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `CastState` 新增字段；`CastingSystem` / `ChannelingSystem` 增加目标复查 |
| `War3Frame.Generator/` | 不受影响（AOT schema 自动覆盖新字段） |
| `FrameBuild/` | 不受影响 |
| `CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `Regression` 的 `correctness` 组新增 S1 用例 |

## Capabilities

- Modified Capabilities：`cast-move-workflow` 增加“单位目标丢失必须结束施法与引导”。

## 验收标准

1. 先红：旧代码上 `S1-channel-stops-when-target-lost` 失败于 `target death clears the channel`。
2. 修复后 `correctness` 38/38；Debug/Release 全量 141/141。
3. `openspec validate fix-channel-target-loss --strict` 通过。

## 风险与回滚

- `hasUnitTarget` 默认 `false`，只由 `CastRequestSystem` 的两处 `CastState` 创建点写入；不影响走位阶段的结构拷贝。
- 前摇复查由“目标非空才查”改为“有目标快照才查”，对已删除目标的处理从跳过变为打断；这是本次要修的行为。
