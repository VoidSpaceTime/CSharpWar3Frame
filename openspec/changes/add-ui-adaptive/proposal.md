# 提案：UI 自适应换算（B 第一片）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 B

## Why

xlik 的 `UIAdaptive/UIAdaptiveY` 不是 JAPI 扩展，是纯数学：以 `clientWidth/4 × clientHeight/3` 为 4:3 逻辑空间，把按比例设计的数值换算到当前客户区。当前 C# UI 没有这层换算，宽屏下按像素/比例混用的偏移会失真。

## What Changes

- 新增 `UIAdaptive`：`SetClientSize` / `RefreshFromNative` / `ScaleX` / `ScaleY` / `UnscaleX` / `UnscaleY` / `IsWideScreen`。
- 尺寸来自 `DzApi.DzGetClientWidth/DzGetClientHeight`；非原生环境或非法尺寸回退 4:3（换算为单位 1）。
- `UIInput.RegisterNative` 初始化时刷新一次；窗口 resize 分支每次刷新。
- 回归 `UI-adaptive-scale`：16:9 下横向换算为 0.075、纵向保持 0.1、反算还原、非法尺寸回退单位换算。

## Non-Goals

- 本片不引入 Theme。
- 不改现有锚点的比例语义（锚点本来就是屏幕比例）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 `UIAdaptive`；`UIInput` 在初始化与 resize 时刷新客户区尺寸 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条自适应回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加 4:3 逻辑空间的自适应换算。

## 验收标准

1. 16:9 客户区下 `ScaleX(0.1) == 0.075`、`ScaleY(0.1) == 0.1`，`UnscaleX` 可还原。
2. 非法客户区尺寸回退为单位换算。
3. `correctness` 62/62；Debug/Release 全量 165/165。
4. `openspec validate add-ui-adaptive --strict` 通过。

## 风险与回滚

- 换算只在新 API 上生效，现有控件未使用；回滚删除 `UIAdaptive` 与两处刷新调用即可。
