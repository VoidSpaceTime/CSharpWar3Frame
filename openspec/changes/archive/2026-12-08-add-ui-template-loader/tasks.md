# 任务：add-ui-template-loader

## 0. 提案

- [x] 0.1 用户选择行为优先、最小模板、不直接复用 xlik
- [x] 0.2 删除 xlik FDF/TOC 资产

## 1. 实施

- [x] 1.1 新增 `War3Frame.fdf` / `War3Frame.toc`（仅 WF_TEXTAREA + 滚动条）
- [x] 1.2 新增 `UILoader` 并在 `War3Init` 调用
- [x] 1.3 新增 `UITextArea`（模板创建）
- [x] 1.4 `ScrollContainer.AttachTextArea`（托管模式）
- [x] 1.5 回归 `UI-textarea-template`

## 2. 后续

- [ ] 2.1 客户端探针：TEXTAREA 裁剪/滚动条、`DzGetMouseFocus`
- [ ] 2.2 业务 UI 开工时补 WF_TEXT/WF_BACKDROP/WF_BUTTON 样式模板

## 3. 验证

- [x] 3.1 Debug/Release 全量 169/169
- [x] 3.2 `openspec validate add-ui-template-loader --strict`
