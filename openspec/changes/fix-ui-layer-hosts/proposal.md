# 提案：UI 固定层级宿主树与动态面板挂载

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：UI 重构前置（A0）

## Why

`UIKit.Build` 把 `UIInput.Root` 设为"最后注册面板的 Root"（原 `UIKit.cs:127-128`），而命中与布局都以这个 Root 的子树为准：

- 两个以上面板时，先构建的面板不在命中树里，点击永远落到最后一个面板。
- `Build()` 之后 `Add` 的面板不会初始化（`_built` 已为 true），`Root` 为空。
- 依赖"创建序即层序"却只有一个根，动态新增会越过更高层。

## What Changes

- 新增 `UIRootFrame`：只承载树与原生父子顺序，`MouseFilter=Ignore`、不参与命中。
- `UIKit.Build` 构建固定层级树：`GameUI → 根 → Background/Panel/Popup/Modal/Tooltip 五个层容器 → 面板`。
- 面板创建时原生父节点为所属层容器，逻辑上 `AddChild` 到同一容器；Tooltip 挂到 Tooltip 层。
- `UIInput.Root` 改为根容器，所有面板共享同一命中/布局树。
- `Add` 在已构建后立即初始化并挂到对应层，保持隐藏。
- `Destroy` 依次销毁面板、Tooltip、层容器与根，并清空 `UIInput.Root`。
- 回归：`UI-multi-panel-hit`（两个面板各自按钮都能命中）、`UI-dynamic-panel-after-build`（构建后新增面板可初始化并显示）。

## Non-Goals

- 不引入动态置顶（`DzFrameSetPriority` 仍不暴露）。
- 不改命中/布局的其它语义。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIComponent` 增内部 `UIRootFrame`；`UIKit` 构建层级宿主树 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 2 条 UI 回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加固定层级宿主树与动态面板挂载约束。

## 验收标准

1. 先红：旧代码上 `UI-multi-panel-hit` 与 `UI-dynamic-panel-after-build` 失败。
2. 修复后 `correctness` 57/57；Debug/Release 全量 160/160。
3. `openspec validate fix-ui-layer-hosts --strict` 通过。

## 风险与回滚

- 原生会多出 6 个全屏 Ignore 容器，开销可忽略；回滚恢复单根逻辑即可。
