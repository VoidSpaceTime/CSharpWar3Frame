# 任务：remove-timer-expired-tag

## 0. 提案

- [x] 0.1 确认 `TimerExpired` 无消费方
- [x] 0.2 用户同意只做 T1，T2 记为已知限制

## 1. 实施

- [x] 1.1 删除 `TimerExpired` 定义
- [x] 1.2 删除 `TimerTaskSystem` / `UnitHelper` 的写入与清理
- [x] 1.3 更新 `QueryStructuralSafetyScenario` 断言与注释
- [x] 1.4 `TimerTask` 文档补充单计时槽限制

## 2. 验证

- [x] 2.1 全仓无引用残留
- [x] 2.2 Debug/Release 全量 155/155
- [x] 2.3 `openspec validate remove-timer-expired-tag --strict`
