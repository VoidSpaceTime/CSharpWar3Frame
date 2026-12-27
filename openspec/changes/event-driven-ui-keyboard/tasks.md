# 任务：event-driven-ui-keyboard

## 0. 提案与审核

- [x] 0.1 用户批准提案

## 1. 实施

- [x] 1.1 `War3` 暴露具名回调函数名（复用缓存，`GetOrCreateNamedCodeName`）
- [x] 1.2 `UIInput` 改为字符串函数名版 `DzTriggerRegisterKeyEvent` 事件注册（trigger action 内、94 键、两个固定回调名）
- [x] 1.3 原生回调窗口/聊天框/键码过滤后入队；移除 `PollKeys` 与键状态数组
- [x] 1.4 更新 SDK 回归断言（`UI-key-event-registration-path`）

## 2. 验证

- [x] 2.1 Debug/Release 全量回归 256/256
- [x] 2.2 `openspec validate event-driven-ui-keyboard --strict` 与 `--all --strict` 通过
- [x] 2.3 KKWE 客户端验证按键按下/松开、聊天框过滤；清理临时验证代码
- [x] 2.4 写 `summary.md`，归档
