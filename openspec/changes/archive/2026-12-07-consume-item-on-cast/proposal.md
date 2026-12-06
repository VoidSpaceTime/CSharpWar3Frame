# 提案：消耗品在施法生效点消耗，并删除死 Tag

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：物品模块盘点 I1、I3

## Why

- `ItemBase.isConsumable` 只有 `ItemSpecBuilder` 写入，全仓没有读取者：消耗品用掉后仍留在背包。
- `ItemStoredTag` 只有 `RemoveTag` 和 `ItemUseSystem` 的一次读取，没有任何添加点，"仓库状态"永远不会成立。

## What Changes

- 新增 `ItemHelper.ConsumeOnCast(item)`：仅当物品带 `isConsumable` 且未进入销毁流程时发起 `RequestDestroy`。
- `CastingSystem.TryCommitEffect` 在扣费后、触发 `OnEffect` 前调用该入口：被前摇打断的施法不会消耗物品。
- 删除 `ItemStoredTag` 及 `ItemSystem` / `ItemUseSystem` 中的相关读写。
- 回归 `I1-consumable-consumed-at-cast`：消耗品在生效点产生销毁请求；非消耗品不产生。

## Non-Goals

- 不做堆叠（`stackCount`）与物品冷却/充能，另开。
- 不改变 `ItemDestroyRequest` 的既有受控销毁链路。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `ItemHelper` 增加消耗入口；`CastingSystem` 生效点调用；删除 1 个死 Tag |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条 I1 回归 |

## Capabilities

- Added Capabilities：`item-lifecycle`（消耗品在施法生效点消耗）。

## 验收标准

1. 先红：旧代码上 `I1-consumable-consumed-at-cast` 失败（无销毁请求）。
2. 修复后 `correctness` 52/52；Debug/Release 全量 155/155。
3. 全仓无 `ItemStoredTag` 残留。
4. `openspec validate consume-item-on-cast --strict` 通过。

## 风险与回滚

- 消耗发生在生效点：施法被前摇打断不扣物品；引导/后摇期间物品已在销毁流程中，属预期。回滚删除调用与入口即可。
