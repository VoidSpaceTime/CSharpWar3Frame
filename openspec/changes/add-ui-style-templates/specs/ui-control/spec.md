## ADDED Requirements

### Requirement: 基础文字与面板样式模板
最小模板集 SHALL 提供 `WF_TEXT`、`WF_TEXT_SMALL`、`WF_TEXT_TITLE` 与 `WF_PANEL`：文字模板定义固定字号、颜色与阴影；面板模板定义底板纹理与内边距。`UILoader` SHALL 暴露这些模板名常量。`UIText` 与 `UIFrame` SHALL 支持可选模板参数：传入时按模板创建，未传入时 MUST 保持原有创建路径。

#### Scenario: 按模板创建文字
- **WHEN** 以 `WF_TEXT` 模板创建 `UIText`
- **THEN** 原生环境使用模板创建，未传模板时退回原有 `CreateText`

#### Scenario: 非原生环境
- **WHEN** 原生未就绪时以模板参数创建控件
- **THEN** 控件仍可参与树与布局，句柄为空
