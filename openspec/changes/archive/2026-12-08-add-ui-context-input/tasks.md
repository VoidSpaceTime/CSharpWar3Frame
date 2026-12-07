# 任务：add-ui-context-input

## 0. 提案

- [x] 0.1 A1 核心已归档，继续输入派发隔离

## 1. 实施

- [x] 1.1 `UIContext` 增加 Capture/Hover/双击候选与重置
- [x] 1.2 `UIInput.DispatchTo` 按上下文派发
- [x] 1.3 `CapturePointer` / `NotifyDestroyed` 按所属上下文处理
- [x] 1.4 `UIInput.Capture` 保留默认门面
- [x] 1.5 回归 `UI-context-input-isolation`

## 2. 验证

- [x] 2.1 `correctness` 59/59
- [x] 2.2 Debug/Release 全量 162/162
- [x] 2.3 `openspec validate add-ui-context-input --strict`
