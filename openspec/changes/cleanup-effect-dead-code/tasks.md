# 任务：cleanup-effect-dead-code

## 0. 提案

- [x] 0.1 确认 `EffectHelper.GetAttachPointString` 无调用方
- [x] 0.2 确认 Attach 特效位置由 `EffectRuntimeSystem` 覆盖

## 1. 实施

- [x] 1.1 删除未使用的私有方法
- [x] 1.2 补充 `SetPosition` 对 Attach 特效无效的文档

## 2. 验证

- [x] 2.1 构建 0 error
- [x] 2.2 Debug/Release 全量回归通过
- [x] 2.3 无残留引用
