# 任务：add-ui-scroll

## 0. 提案

- [x] 0.1 C 第一片（焦点）已归档
- [x] 0.2 裁剪未验证，采用不裁剪降级

## 1. 实施

- [x] 1.1 `ScrollContainer`（Measure/Arrange/ScrollStep/钳制）
- [x] 1.2 滚轮消费与 `InvalidateLayout`
- [x] 1.3 回归 `UI-scroll-clamp`

## 2. 后续

- [ ] 2.1 裁剪能力客户端探针
- [ ] 2.2 横向滚动与滚动条视觉

## 3. 验证

- [x] 3.1 `correctness` 65/65
- [x] 3.2 Debug/Release 全量 168/168
- [x] 3.3 `openspec validate add-ui-scroll --strict`
