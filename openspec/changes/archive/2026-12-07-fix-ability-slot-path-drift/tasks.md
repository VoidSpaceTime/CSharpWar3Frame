# 任务：fix-ability-slot-path-drift

## 0. 提案

- [x] 0.1 读码确认同步入口缺 `OnGranted`/`OnRemoved`，请求工作流有
- [x] 0.2 用户批准技能模块顺序（2026-12-06：S4 → S7/S5 → S2）

## 1. 回归先行（先红）

- [x] 1.1 `correctness` 组新增 `S4-slot-behaviors-fire`
- [x] 1.2 未修复代码上确认失败：`OnGranted effect is created when attaching through the helper`

## 2. 实施

- [x] 2.1 `AbilitySlotHelper.TryAttachCore`：校验 + 写组件 + 触发 `OnGranted`
- [x] 2.2 `AbilitySlotHelper.TryRemoveCore`：扣计数 + 触发 `OnRemoved` + 解除归属 + 按需销毁
- [x] 2.3 两个请求工作流删除重复实现，改为调用共享实现

## 3. 验证

- [x] 3.1 `correctness` 39/39
- [x] 3.2 Debug/Release 全量 142/142，构建 0 error
- [x] 3.3 `openspec validate fix-ability-slot-path-drift --strict`
