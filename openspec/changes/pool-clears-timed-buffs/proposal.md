# 提案：入池清理临时状态，死亡回收永久光环

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：单位模块 U1 + 光环死亡回收写法问题

## Why

1. 单位入池/出池只改生命周期与血量，带眩晕/减速/DoT 的单位入池后再取出会带着旧状态。
2. 地面区域/单位光环通过 AuraBinder 施加永久 Buff；若候选集只按 `UnitLifeState` 存在判断，死亡或入池单位仍可能留在成员集合里，永久 Buff 清理不掉，复活到范围外仍残留。

## What Changes

- `BuffHelper.RemoveTimedBuffs`：删除剩余时长 `>= 0` 的 Buff；永久 Buff（-1）保留。
- `UnitHelper.RequestPool`：入池时清有时长 Buff + 自身光环；装备、技能、永久 Buff 保留。
- `AuraBinder.Update` 候选循环统一跳过 `UnitHelper.IsDead` 单位：死亡/入池即退出成员集合，永久 Buff 由 `RemoveIfUncovered` 回收。
- 回归：
  - `UNIT-pool-clears-timed-buffs`：入池清限时 Buff 与光环，永久 Buff/技能/装备保留。
  - `AURA-permanent-buff-drops-on-death`：死亡移除成员与永久 Buff，复活仍在范围内重新获得。

## Non-Goals

- 不在出池时重放 `OnGranted`（永久 Buff 已保留，不需要重放）。
- 不清理装备/技能属性贡献。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `BuffHelper` 增加限时清理；`RequestPool` 调用；`AuraBinder` 跳过死亡候选 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 2 条回归 |

## Capabilities

- Modified Capabilities：`aura-domain` 与 `runtime-execution` 明确死亡/入池的状态回收。

## 验收标准

1. 入池清限时 Buff 与光环，永久 Buff 保留。
2. 死亡单位退出光环成员并回收永久 Buff；复活在范围内重新获得。
3. `correctness` 73/73；全量 176/176。
4. `openspec validate pool-clears-timed-buffs --strict` 通过。

## 风险与回滚

- 入池清限时 Buff 会移除"池前仍在生效"的临时增益，这是期望行为；回滚删除两处调用即可。
