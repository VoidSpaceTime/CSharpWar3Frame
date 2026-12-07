# 提案：UI 布局用脏节点队列替代全树遍历（A2 第二片）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 A2

## Why

上一片只做到"没有脏状态就不刷新"，但只要有一个节点变脏，`ResolveDirty` 仍从根 `Collect` 整棵树来找出它。1000 个控件移动 1 个按钮，依然访问 1000 个节点。

## What Changes

- `UIContext` 增加布局队列（`HashSet` 去重）与两个入口：
  - `EnqueueLayoutClosure(control)`：自身 + LowNodes 依赖闭包，并置 `AnchorDirty`。
  - `EnqueueLayoutTree(control)`：整棵子树（新增子树 / 窗口 resize）。
- `UIComponent.MarkDirty` / `AddChild` / `Destroy`、`UIKit.Build`、`UILayout.MarkResize` 改为入队。
- `UILayout.ResolveDirty` 只取队列、按父深度排序后解析，不再 `Collect` 全树；`LastLayoutResolveNodes` 记录本次处理节点数。
- 回归扩展 `UI-layout-dirty-flush`：修改一个控件后处理节点数必须为 1。

## Non-Goals

- 不引入 `ILayout` / min size / size flags（A2 后续）。
- 不改锚点计算公式与命中语义。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIContext` 增加布局队列；`UIComponent/UILayout/UIKit` 改为入队与队列消费 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | 既有 UI 回归扩展断言 |

## Capabilities

- Modified Capabilities：`ui-control` 增加"布局只处理脏节点"。

## 验收标准

1. 修改一个控件后 `LastLayoutResolveNodes == 1`，不再全树遍历。
2. 队列为空时不解析；resize 时整树入队一次。
3. `correctness` 60/60；Debug/Release 全量 163/163。
4. `openspec validate add-ui-layout-queue --strict` 通过。

## 风险与回滚

- 新增几何写入入口必须走 `MarkDirty`/`AddChild`/`MarkResize`，否则不会入队；现有公开入口已覆盖。回滚恢复 `Collect` 全树实现即可。
