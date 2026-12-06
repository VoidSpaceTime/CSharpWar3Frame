# 任务：remove-dead-ability-slot-artifacts

## 0. 提案

- [x] 0.1 确认 `AbilitySlotSystem` 无 `[SystemRegister]` 且 `OnUpdate` 为空
- [x] 0.2 确认 `MovingForCastTag` 无添加点、无读取方

## 1. 实施

- [x] 1.1 删除空壳 `AbilitySlotSystem`
- [x] 1.2 删除 `MovingForCastTag` 定义与唯一 `RemoveTag` 调用

## 2. 验证

- [x] 2.1 Debug/Release 构建 0 error
- [x] 2.2 Debug/Release 全量回归 142/142
- [x] 2.3 全仓 grep 无引用残留
