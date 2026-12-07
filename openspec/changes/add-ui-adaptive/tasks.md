# 任务：add-ui-adaptive

## 0. 提案

- [x] 0.1 A2 已归档，开始 B 第一片
- [x] 0.2 确认照搬 xlik 的 4:3 逻辑空间

## 1. 实施

- [x] 1.1 `UIAdaptive`（缩放/反算/宽屏判定/回退）
- [x] 1.2 原生客户区尺寸读取与 resize 刷新
- [x] 1.3 回归 `UI-adaptive-scale`

## 2. B 后续

- [ ] 2.1 Theme（字体/颜色/纹理/边距 + overrides）

## 3. 验证

- [x] 3.1 `correctness` 62/62
- [x] 3.2 Debug/Release 全量 165/165
- [x] 3.3 `openspec validate add-ui-adaptive --strict`
