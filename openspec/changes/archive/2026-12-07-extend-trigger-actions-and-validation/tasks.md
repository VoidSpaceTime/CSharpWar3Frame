# 任务：extend-trigger-actions-and-validation

## 0. 提案

- [x] 0.1 确认动作库仅 Damage/Heal/BuffApply，注册无校验
- [x] 0.2 按触发器 todo（T2/T5）实施

## 1. 实施

- [x] 1.1 内置动作 id 4 `Move`：写 `MoveCommand`
- [x] 1.2 内置动作 id 5 `Cast`：写 `CastRequest`
- [x] 1.3 `TriggerActions.Move/Cast` 工厂
- [x] 1.4 `TriggerHelper.Register` 校验策略、id 与内置参数长度

## 2. 验证

- [x] 2.1 `correctness` 42/42
- [x] 2.2 Debug/Release 全量 145/145，构建 0 error
- [x] 2.3 `openspec validate extend-trigger-actions-and-validation --strict`
