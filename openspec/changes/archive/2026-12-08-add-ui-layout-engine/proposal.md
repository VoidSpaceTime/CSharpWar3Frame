# 提案：UI 布局引擎接口与两阶段容器（A2 收尾）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 A2

## Why

容器此前直接用子控件当前尺寸顺序摆放，没有"最小尺寸 / 剩余空间分配"的概念；控件也无法声明"我要占满剩余空间"。这与 Godot 的 Container + size flags 语义差距最大。

## What Changes

- 新增 `ILayout`：`Measure()` 返回子节点所需最小尺寸，`Arrange()` 按当前矩形排布。
- `UIComponent` 增加 `MinSize`、`ExpandWidth`、`ExpandHeight` 与 `LayoutMinSize`（当前尺寸与最小尺寸取大）。
- `UIBoxContainer` 重写为两阶段：先测量主轴需求与扩展项数量，再把剩余空间均分给扩展项；交叉轴填满容器。
- `CenterContainer` / `MarginContainer` 实现 `ILayout`，提供测量与排布。
- `AddChild` 除子树上行标脏外，也把父容器入队，保证容器自身先完成批算。
- 回归 `UI-layout-min-expand`：固定项保持最小高度、扩展项获得剩余高度、交叉轴填满、二次刷新稳定。

## Non-Goals

- 不实现 Godot 的 `size_flags_stretch_ratio`、wrap、clip、scroll（后续阶段）。
- 不改变锚点/相对定位公式。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 `ILayout`；`UIComponent` 增加最小尺寸/扩展；三个容器改为测量+排布 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条容器布局回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加两阶段容器与最小尺寸/扩展语义。

## 验收标准

1. 竖排容器中固定项保持最小高度，扩展项获得剩余高度；交叉轴填满。
2. 连续两次刷新结果稳定。
3. `correctness` 61/61；Debug/Release 全量 164/164。
4. `openspec validate add-ui-layout-engine --strict` 通过。

## 风险与回滚

- 容器排列从"按当前尺寸"改为"按最小尺寸 + 剩余分配"，行为更接近 Godot；依赖旧行为的自定义容器需要改实现。回滚恢复旧 `Arrange` 即可。
