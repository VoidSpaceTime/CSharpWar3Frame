# 提案：UI 命中过滤与销毁指针状态

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：UI 模块梳理

## Why

- `MouseFilter` 的文档约定是 `Ignore` 不参与命中，但 `UILayout.Hit` 的胜者选择遍历命中注册表时不区分过滤值：只要控件 `Interactive=true` 且在注册表中，即使 `MouseFilter=Ignore` 也能成为点击胜者。`Interactive` 与 `MouseFilter` 是两个独立属性（`MouseFilter` 还是公开可写），运行期把按钮改成 `Ignore` 仍会吞点击。
- `UIComponent.Destroy` 不会清理 `UIInput` 的捕获/悬停/双击候选：销毁正在拖拽的控件后，静态状态仍指向已销毁对象。

## What Changes

- `UILayout.Hit` 在选胜者与判断吞点击前跳过 `MouseFilter.Ignore` 的控件。
- 新增 `UIInput.NotifyDestroyed(control)`：销毁时清理指向该控件的捕获、悬停与双击候选。
- `UIComponent.Destroy` 调用该入口。
- 回归 `UI-ignore-control-not-hit`、`UI-destroy-clears-pointer-state`。

## Non-Goals

- 不改 `FlushLayout` 的全树遍历/投影成本（需要脏根标记，另开）。
- 不改按键事件默认关闭的设计决定。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UILayout.Hit` 增加忽略过滤；`UIInput` 增加销毁通知；`UIComponent.Destroy` 调用 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 2 条 UI 回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加命中过滤与销毁清理约束。

## 验收标准

1. 先红：旧代码上 `UI-ignore-control-not-hit` 失败（Ignore 按钮成为胜者）。
2. 修复后 `correctness` 55/55；Debug/Release 全量 158/158。
3. `openspec validate fix-ui-pointer-hit-and-state --strict` 通过。

## 风险与回滚

- `Pass` 仍参与命中但不吞世界点击，语义不变；只有 `Ignore` 被排除。销毁清理只清空同引用，不影响其它控件。
