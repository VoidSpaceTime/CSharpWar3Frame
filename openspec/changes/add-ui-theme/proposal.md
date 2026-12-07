# 提案：UI 主题应用到文本控件（B 收尾）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-ui-godot-layout` 阶段 B

## Why

字体与颜色此前只能逐控件设置，没有统一主题；新增控件要么重复写样式，要么漏设。Godot 的 Theme 是集中样式 + 控件覆盖，这里先落地文本部分。

## What Changes

- 新增 `UITheme`：文本颜色（ARGB）、可选字体文件与高度；`UITheme.Default` 保持白色、不指定字体。
- `UIContext` 增加 `Theme`；控件挂入上下文时调用 `OnThemeApplied`。
- `UIText` 记录最近应用的颜色/字体，并区分"主题应用"与"显式设置"：显式 `SetColor` / `SetFont` 后主题不再覆盖。
- 回归 `UI-theme-text`：主题颜色在挂入上下文时生效；显式颜色保持不变。

## Non-Goals

- 不覆盖按钮/面板纹理、边距与状态样式（后续按需扩展）。
- 不支持运行期换主题后自动刷新（重新挂入上下文时才应用）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 `UITheme`；`UIContext` 挂主题；`UIText` 应用主题并记录覆盖 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条主题回归 |

## Capabilities

- Modified Capabilities：`ui-control` 增加主题应用与控件覆盖语义。

## 验收标准

1. 主题颜色在控件加入上下文后应用到 `UIText`。
2. 显式设置的颜色不被主题覆盖。
3. `correctness` 63/63；Debug/Release 全量 166/166。
4. `openspec validate add-ui-theme --strict` 通过。

## 风险与回滚

- 默认主题与现有表现一致；回滚删除主题应用调用即可。
