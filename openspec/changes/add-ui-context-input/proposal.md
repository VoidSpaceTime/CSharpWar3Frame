# 提案：UI 输入派发按 UIContext 隔离（A1 剩余）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`implement-ui-context` 后续任务 2.1

## Why

A1 核心只隔离了命中表与根容器；捕获、悬停、双击候选仍是 `UIInput` 的静态字段，多套 UI 同时存在时会互相顶掉捕获/悬停，`Destroy` 清理也只会清默认上下文。

## What Changes

- `UIContext` 增加 `Capture` / `Hover` 与内部双击候选状态，并提供 `ResetInputState`。
- `UIInput` 新增公开 `DispatchTo(root, input, time)`：按根容器所属上下文派发，捕获/悬停/双击全部读写该上下文。
- `UIInput.CapturePointer` 写入控件所属上下文；`NotifyDestroyed` 只清该控件所属上下文。
- `UIInput.Capture` 保留为默认上下文门面；`ResetDispatch` 清默认上下文状态与 `Root`。
- 回归 `UI-context-input-isolation`：A 上下文捕获自己的按钮，不影响 B；销毁只清所属上下文。

## Non-Goals

- 不改原生事件注册；`Pump` 仍只驱动默认上下文。
- 不做键盘焦点与导航（保持 opt-in）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIContext` 增加输入状态；`UIInput` 改为按上下文派发 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条 UI 输入隔离回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加输入派发的上下文隔离。

## 验收标准

1. 两个上下文各自捕获自己的控件，互不影响；销毁只清所属上下文。
2. `correctness` 59/59；Debug/Release 全量 162/162。
3. `openspec validate add-ui-context-input --strict` 通过。

## 风险与回滚

- 默认上下文行为不变；回滚恢复静态捕获/悬停字段即可。
