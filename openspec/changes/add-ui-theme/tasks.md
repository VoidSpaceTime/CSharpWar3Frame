# 任务：add-ui-theme

## 0. 提案

- [x] 0.1 B 第一片（adaptive）已归档

## 1. 实施

- [x] 1.1 `UITheme`（文本颜色/字体）
- [x] 1.2 `UIContext.Theme` 与控件挂入时应用
- [x] 1.3 `UIText` 记录颜色/字体并支持显式覆盖
- [x] 1.4 回归 `UI-theme-text`

## 2. B 后续（可选）

- [ ] 2.1 按钮/面板纹理、边距与状态样式
- [ ] 2.2 运行期换主题刷新

## 3. 验证

- [x] 3.1 `correctness` 63/63
- [x] 3.2 Debug/Release 全量 166/166
- [x] 3.3 `openspec validate add-ui-theme --strict`
