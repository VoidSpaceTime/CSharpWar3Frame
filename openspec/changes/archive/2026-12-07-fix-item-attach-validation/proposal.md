# 提案：物品挂载先校验后变更

- 状态：2026-12-06 已获批准、实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 对应 `framework-design-decisions/backlog.md` 的物品挂载 P2

## Why

`ItemHelper.EquipToUnit`（`War3Frame/Src/Helpers/ItemHelper.cs`）先拆地面视觉、再发 `ItemAttachRequest`，槽位校验全部落在下一轮的 `ItemLifecycleOperations.Attach` 里，失败直接抛异常：

- 调用方传入越界槽位或槽位已被占用时，地面视觉已经被拆掉、请求已经写出，物品停在“有 `ItemGroundTag`、没有有效视觉”的不一致状态。
- 异常从 `ItemAttachWorkflowSystem.OnUpdate` 逃出，同轮后续请求全部不执行，整条 tick 链路被拖断。

旧行为已用回归确认：同批两条挂载请求中第一条指向已占槽位时，`Attach` 抛 `InvalidOperationException`，第二条有效请求不生效。

## What Changes

- `ItemHelper.EquipToUnit` 改为先复用现有 `ItemLifecycleOperations.CanAttach` 校验，通过后才拆视觉、写请求；返回 `bool`，失败时不改动物品。
- `ItemLifecycleOperations.Attach` 对状态性失败（空实体、缺 `ItemBase`、`ItemDestroyPendingTag`、无 `ItemSlotContainer`、槽位越界、槽位被占）返回 `false`；跨 Store 仍视为调用方错误抛异常。
- `ItemAttachWorkflowSystem` 忽略 `false`，一条坏请求不再中断同批。
- `item-ground` 组新增三条回归：越界槽位、已占槽位、失败请求不中断同批。

## Non-Goals

- 不新增失败事件或结果组件，不为物品挂载引入日志通道。
- 不改拾取工作流的距离/去重规则，不改 `Detach`、销毁链与视觉句柄配对。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `ItemHelper.EquipToUnit`、`ItemLifecycleOperations.Attach`、`ItemAttachWorkflowSystem` 的局部修正；不新增原生调用 |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/` | 不受影响 |
| `CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `Regression` 的 `item-ground` 组新增用例；demo/test 不改 |

## Capabilities

- Modified Capabilities：`item-ground` 明确“先校验槽位、再拆视觉”，并要求无效挂载请求不中断同批。

## 验收标准

1. 先红：未修复代码上，越界槽位与已占槽位两条回归失败，失败请求不中断同批的回归抛 `InvalidOperationException`。
2. 修复后 `item-ground` 9/9；Debug/Release 全量回归 140/140。
3. `openspec validate fix-item-attach-validation --strict` 通过。

## 风险与回滚

- `EquipToUnit` 返回值从 `void` 改为 `bool`，现有调用方忽略返回值仍可编译；语义变化限于“失败不再半途改状态”。
- `Attach` 不再为状态性失败抛异常；依赖该异常做流程判断的调用方（仓库内不存在）需改为读返回值。
