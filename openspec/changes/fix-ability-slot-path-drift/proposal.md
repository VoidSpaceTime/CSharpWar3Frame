# 提案：技能挂载/移除行为两条路径收敛（S4）

- 状态：2026-12-06 已按既定顺序实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：技能/施法模块梳理 S4

## Why

技能挂载存在两套实现：

- `AbilitySlotHelper.AttachAbilityToSlot` / `RemoveAbilityFromSlot`：同步直改组件，**不触发** `OnGranted` / `OnRemoved`。
- `AbilityAttachWorkflowSystem` / `AbilityRemoveWorkflowSystem`：消费请求，**会触发**这两个行为。

两套逻辑重复且已经漂移。`Projects/test/Scripts/Template/Ability.cs:355-361` 的 `talent_wings` 依赖 `OnGranted`/`OnRemoved`，走同步入口时永远不会触发。回归在旧代码上确认失败：`OnGranted effect is created when attaching through the helper`。

## What Changes

- 抽出共享实现 `AbilitySlotHelper.TryAttachCore` / `TryRemoveCore`：校验、写归属与槽位、触发 `OnGranted`/`OnRemoved`、按需销毁。
- 同步入口保留原签名（`AttachAbilityToSlot` 返回 `Entity` 并抛异常、`RemoveAbilityFromSlot` 返回 `bool`），内部改为调用共享实现。
- 两个请求工作流删除重复的私有实现，改为调用共享实现。
- 挂载请求失败（槽位越界/被占/技能已归属）不再从工作流抛异常中断同批，而是按 `false` 忽略。

## Non-Goals

- 不删除 `AbilityAttachRequest` / `AbilityRemoveRequest`（回归场景在用，保留为可选异步路径）。
- 不清理空壳 `AbilitySlotSystem` 与死 Tag（S5/S7 另做）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `AbilitySlotHelper` 增加共享实现；两个工作流改为调用它 |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `Regression` 的 `correctness` 组新增 S4 用例 |

## Capabilities

- Modified Capabilities：`cast-move-workflow` 增加“挂载/移除行为在同步入口与请求工作流上必须一致”的约束。

## 验收标准

1. 先红：旧代码上 `S4-slot-behaviors-fire` 失败于 `OnGranted effect is created when attaching through the helper`。
2. 修复后 `correctness` 39/39；Debug/Release 全量 142/142。
3. `openspec validate fix-ability-slot-path-drift --strict` 通过。

## 风险与回滚

- `OnGranted` 现在会在同步挂载时创建效果实体；依赖“挂载不产生效果”的调用方需显式去掉行为配置。
- 错误语义：同步入口仍在挂载失败时抛异常；请求工作流改为忽略失败。
