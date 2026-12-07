# 任务：add-ui-layout-engine

## 0. 提案

- [x] 0.1 A2 前两片已归档
- [x] 0.2 用户确认继续 A2 收尾

## 1. 实施

- [x] 1.1 `ILayout`（Measure/Arrange）
- [x] 1.2 `MinSize` / `ExpandWidth` / `ExpandHeight` / `LayoutMinSize`
- [x] 1.3 `UIBoxContainer` 两阶段排布与剩余空间分配
- [x] 1.4 `CenterContainer` / `MarginContainer` 实现 `ILayout`
- [x] 1.5 `AddChild` 同时入队父容器
- [x] 1.6 回归 `UI-layout-min-expand`

## 2. 验证

- [x] 2.1 `correctness` 61/61
- [x] 2.2 Debug/Release 全量 164/164
- [x] 2.3 `openspec validate add-ui-layout-engine --strict`
