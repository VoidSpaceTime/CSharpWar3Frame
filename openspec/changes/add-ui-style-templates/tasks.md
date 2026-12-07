# 任务：add-ui-style-templates

## 0. 提案

- [x] 0.1 行为模板已归档，补样式模板

## 1. 实施

- [x] 1.1 FDF 增加 WF_TEXT / WF_TEXT_SMALL / WF_TEXT_TITLE / WF_PANEL
- [x] 1.2 `UILoader` 模板名常量
- [x] 1.3 `UIText` / `UIFrame` 可选模板参数
- [x] 1.4 回归 `UI-style-template-creation`

## 2. 验证

- [x] 2.1 Debug/Release 全量 170/170
- [x] 2.2 客户端探针：模板解析与句柄非 0（四类模板均可见）
- [x] 2.3 `openspec validate add-ui-style-templates --strict`
