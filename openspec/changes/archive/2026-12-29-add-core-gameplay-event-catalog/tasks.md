# 任务：add-core-gameplay-event-catalog

## 0. 提案与审核

- [x] 0.1 用户审核并批准提案

## 1. 实施

- [x] 1.1 定义并注册 15 个核心事件与 `BuffRemoveReason`
- [x] 1.2 施法生命周期：Started/Committed/Finished/Interrupted 在共享路径单次发出
- [x] 1.3 物品生命周期：Picked/Equipped/Unequipped/Used
- [x] 1.4 单位/Buff/技能生命周期：Born/Reborn/Pooled/Unpooled、BuffRemoved、AbilityGranted/Removed
- [x] 1.5 文档同步（事件目录说明）

## 2. 验证

- [x] 2.1 新增回归覆盖事件字段、单次广播、失败不广播、TriggerSpec 监听、清理、直接/跨域链深上限与 Async 守卫
- [x] 2.2 SDK Debug/Release 全量回归通过（274/274）
- [x] 2.3 `openspec validate add-core-gameplay-event-catalog --strict`，写 `summary.md`
- [x] 2.4 reviewer + critic 复核并修复链深/漏发/一致性/契约问题，复跑回归
- [x] 2.5 归档提交（用户确认后）
