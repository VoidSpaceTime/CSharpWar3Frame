# 提案：UI 鼠标焦点按上下文管理（C 第一片）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 C

## Why

焦点状态此前不存在：无法知道当前指针落在哪个控件上，也无法在控件销毁时清理。`DzGetMouseFocus` 已可用，可以先把"鼠标焦点"做成上下文状态，键盘导航仍保持 opt-in。

## What Changes

- `UIContext` 增加 `Focused` 与 `Focus(control)`；切换时清除旧控件焦点。
- `UIComponent` 增加 `Focused` 与 `FocusChanged` 事件；销毁持有焦点的控件时清空上下文焦点。
- `UIInput.PollFocus()`：读取 `DzGetMouseFocus`，按命中表句柄映射到控件；`Pump` 收到输入批次时刷新一次。
- 回归 `UI-focus-context`：同上下文焦点切换、事件次数、销毁清焦点、默认上下文不受影响。

## Non-Goals

- 不做键盘焦点/导航（YDWE 1.27 按键事件仍会 `0xc0000005`）。
- 不做焦点视觉样式（由主题/控件自行决定）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIContext`/`UIComponent`/`UIInput` 增加焦点状态与轮询 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条焦点回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加鼠标焦点状态。

## 验收标准

1. 焦点在上下文内切换，`FocusChanged` 次数正确；销毁清空焦点。
2. `correctness` 64/64；Debug/Release 全量 167/167。
3. `openspec validate add-ui-focus --strict` 通过。

## 风险与回滚

- 默认上下文与现有控件无焦点逻辑，行为不变；回滚删除焦点状态与轮询调用即可。
