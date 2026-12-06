# 提案：清理技能模块的空壳与死 Tag（S5/S7）

- 状态：2026-12-06 已按既定顺序实施并通过 SDK 验证
- 等级：`fast`（纯清理，无行为契约变化，归档用 `--skip-specs`）
- 来源：技能/施法模块梳理 S5、S7

## Why

- `AbilitySlotSystem` 是空 `OnUpdate` 的遗留壳，没有 `[SystemRegister]`，从不参与调度，也没有任何读取方。
- `MovingForCastTag` 全仓只有一处 `RemoveTag`（`ItemCompanionAbilityHelper` 清理走位施法时），没有添加点、没有读取方，属于永远不成立的状态描述。

两者都在误导阅读：一个像是"技能槽有系统在管"，一个是"有走位施法标记在流转"。

## What Changes

- 删除 `AbilitySlotSystem` 类（同文件中的 `AbilityAttachWorkflowSystem` / `AbilityRemoveWorkflowSystem` 保留）。
- 删除 `MovingForCastTag` 定义，以及 `ItemCompanionAbilityHelper` 中唯一一处 `RemoveTag<MovingForCastTag>()`。

## Non-Goals

- 不动 `ProjectilePositionDirty`（属效果管线模块，待该轮处理）。
- 不动 `CastInterruptedTag`（有明确的外部打断契约，只是缺少公开快捷入口，另行评估）。
- 不改任何系统调度、组件布局或行为。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 删除 1 个空系统类与 1 个死 Tag 及其唯一调用 |
| `War3Frame.Generator/` | 不受影响（`[SystemRegister]` 数量减少 0，空壳原本未注册） |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | 不受影响 |

## 验收标准

1. Debug/Release 构建 0 error。
2. Debug/Release 全量回归 142/142。
3. 全仓 grep 无 `MovingForCastTag`、无 `AbilitySlotSystem` 引用残留。

## 风险与回滚

- 若外部项目引用过这两个类型会编译失败；仓库内无引用。回滚即恢复两个类型定义。
