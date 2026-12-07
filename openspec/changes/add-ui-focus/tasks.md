# 任务：add-ui-focus

## 0. 提案

- [x] 0.1 B 已归档，开始 C 第一片

## 1. 实施

- [x] 1.1 `UIContext.Focused` / `Focus`
- [x] 1.2 `UIComponent.Focused` / `FocusChanged` / 销毁清焦点
- [x] 1.3 `UIInput.PollFocus`（`DzGetMouseFocus`）
- [x] 1.4 回归 `UI-focus-context`

## 2. C 后续

- [ ] 2.1 裁剪能力探针（需客户端验证）
- [ ] 2.2 ScrollContainer（裁剪不可用时降级）

## 3. 验证

- [x] 3.1 `correctness` 64/64
- [x] 3.2 Debug/Release 全量 167/167
- [x] 3.3 `openspec validate add-ui-focus --strict`
