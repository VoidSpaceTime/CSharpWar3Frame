# 任务：fix-item-attach-validation

## 0. 提案

- [x] 0.1 读代码确认 `EquipToUnit` 先变更后校验、`Attach` 抛异常逃出系统
- [x] 0.2 短提案经用户批准（2026-12-06「同意」）

## 1. 回归先行（先红）

- [x] 1.1 `item-ground` 组新增 `EquipRejectsOutOfRangeSlot`、`EquipRejectsOccupiedSlot`、`FailedAttachDoesNotStopBatch`
- [x] 1.2 未修复代码上确认失败：`Attach` 抛 `InvalidOperationException`，同批第二条请求未执行

## 2. 实施

- [x] 2.1 `ItemHelper.EquipToUnit` 先 `ItemLifecycleOperations.CanAttach` 校验，失败返回 `false` 且不改动物品
- [x] 2.2 `ItemLifecycleOperations.Attach` 状态性失败返回 `false`，跨 Store 仍抛
- [x] 2.3 `ItemAttachWorkflowSystem` 忽略 `false`，坏请求不中断同批

## 3. 验证

- [x] 3.1 `item-ground` 9/9 通过
- [x] 3.2 Debug/Release 全量回归 140/140，构建 0 error
- [x] 3.3 `openspec validate fix-item-attach-validation --strict`
