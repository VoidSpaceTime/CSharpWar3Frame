## ADDED Requirements

### Requirement: 控件挂入上下文时应用主题
`UIContext` SHALL 持有 `UITheme`；控件通过 `AddChild` 或 `SetContext` 挂入上下文时 SHALL 应用该主题。`UITheme` SHALL 提供文本颜色（ARGB）与可选字体文件/高度；默认主题 MUST 保持现有表现（白色文字、不指定字体）。控件显式设置颜色或字体后，主题 MUST NOT 覆盖该样式。

#### Scenario: 应用主题颜色
- **WHEN** 控件加入带自定义文本颜色的上下文
- **THEN** 文本控件应用主题颜色

#### Scenario: 显式覆盖
- **WHEN** 文本控件在加入上下文前已显式设置颜色
- **THEN** 主题不覆盖该颜色

#### Scenario: 默认主题
- **WHEN** 使用默认上下文与默认主题
- **THEN** 文本表现与重构前一致
