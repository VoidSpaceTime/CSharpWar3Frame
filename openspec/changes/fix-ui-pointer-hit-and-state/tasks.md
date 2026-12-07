# 任务：fix-ui-pointer-hit-and-state

## 0. 提案

- [x] 0.1 确认 `Ignore` 控件可成为命中胜者
- [x] 0.2 确认销毁不清理捕获/悬停

## 1. 回归先行（先红）

- [x] 1.1 新增 `UI-ignore-control-not-hit`、`UI-destroy-clears-pointer-state`
- [x] 1.2 旧代码确认失败：`an Ignore control does not win the hit`

## 2. 实施

- [x] 2.1 `UILayout.Hit` 跳过 `Ignore`
- [x] 2.2 `UIInput.NotifyDestroyed` + `UIComponent.Destroy` 调用

## 3. 验证

- [x] 3.1 `correctness` 55/55
- [x] 3.2 Debug/Release 全量 158/158
- [x] 3.3 `openspec validate fix-ui-pointer-hit-and-state --strict`
