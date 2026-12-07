# 提案：UI 垂直滚动容器（未裁剪降级版）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 C

## Why

业务面板需要滚动列表，但 War3 Frame 的裁剪能力尚未验证。先提供可用的滚动容器：只移动子控件、不裁剪，行为可预测；等客户端探针确认裁剪后再决定是否升级。

## What Changes

- 新增 `ScrollContainer`（`ILayout`）：按子节点最小高度纵向排布，内容超出容器时钳制滚动偏移。
- `ScrollStep` 控制滚轮步长；`Scroll` 写入自动钳制到 `[0, MaxScroll]` 并触发重新布局。
- 容器 `MouseFilter=Stop`、可命中，滚轮事件由自身消费。
- `UIComponent` 增加受保护的 `InvalidateLayout()`，供派生控件修改布局状态后标脏。
- 回归 `UI-scroll-clamp`：内容高度、首次位置、滚动位移、越界钳制。

## Non-Goals

- 不做裁剪（降级实现，超出部分可见）。
- 不做横向滚动与滚动条视觉。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 `ScrollContainer`；`UIComponent` 增加 `InvalidateLayout` |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条滚动回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加滚动容器的偏移与钳制语义（明确不裁剪）。

## 验收标准

1. 内容高于容器时可滚动，偏移钳制在 `[0, MaxScroll]`。
2. 滚动后子控件位置按偏移更新。
3. `correctness` 65/65；Debug/Release 全量 168/168。
4. `openspec validate add-ui-scroll --strict` 通过。

## 风险与回滚

- 不裁剪意味着内容可能溢出到可视区外；这是显式降级。回滚删除容器即可。
