# 提案：UI 主 tick 脏投影与子控件原生父节点（D5 spec 方案）

## 元信息

- **Change ID**：`define-ui-tick-projection`
- **提案等级**：`full`（UI 投影时序与层级契约）
- **复盘强度**：计划 `R2 Targeted`
- **状态**：已实施并验证（2026-12-23 用户批准）
- **关联**：`framework-design-decisions` D5 用户已同意

## Why

当前 `FlushLayout` 只在 `UIInput.Pump` 收到鼠标/键盘/窗口大小输入时调用：

- ECS 系统或 `Game.Tick` 扩展点修改 UI 控件（`Position`/`Size`/`Alpha`/`Text`/`Visible`）后，如果玩家没有移动鼠标，原生 Frame 不会更新，界面停留在旧状态。
- `UITooltip`、`UIButton`、`UISlot` 等复合控件创建子控件时仍把构造参数 `parent`（外层父节点）传给子控件，导致原生 Frame 的父节点与 ECS 逻辑父子关系不一致，层级与销毁边界容易错位。

## What Changes

1. 主 tick 在每个活动 `UIContext` 的根控件上执行一次 dirty-gated 投影，不再依赖输入事件触发；无变化时不调用原生 setter。
2. 输入派发前仍先执行一次 `FlushLayout`，保证命中测试使用最新布局。
3. 复合控件的子 Frame 使用父控件自身的原生 `Handle` 作为原生父节点；层/根宿主仍挂在自身上级。
4. 本次先建立 spec delta 与实施任务，不修改运行时代码。

## Capabilities

### Modified Capabilities

- `ui-control`：主 tick 驱动 UI 脏投影；复合控件子 Frame 原生父节点使用父控件 Handle。

## Impact（计划实施时）

- `War3Frame/`：`Core/UI/UIContext.cs`、`Core/UI/UIInput.cs`、`Core/UI/UIKit.cs`、`Core/UI/UIComponent.cs`、`initialization/War3Init.cs`。
- `Projects/Regression/`：无输入投影、无变化零原生调用、子 Frame 原生父节点回归。
- `FrameBuild/`、`CSharpWar3Frame/`、`FastMDX/`、`ModelFormat/`、`Vendor/`：不受影响。

## 验收标准（实施阶段）

1. 修改 UI 控件属性后即使没有任何输入，下一 tick 原生投影一次生效；无变化时零原生调用。
2. 输入命中前布局已刷新，既有 UI 回归保持通过。
3. `UITooltip`/`UIButton`/`UISlot` 等子控件原生父节点为复合控件自身 Handle。
4. 全量回归与 OpenSpec 严格校验通过。
