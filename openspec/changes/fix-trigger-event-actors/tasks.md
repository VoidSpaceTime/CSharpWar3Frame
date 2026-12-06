# 任务：fix-trigger-event-actors

## 0. 提案

- [x] 0.1 确认条件层只覆盖 4/3 种事件，其余取目标为 default
- [x] 0.2 用户批准按 ECS 方案（标记带参与者字段）推进

## 1. 回归先行（先红）

- [x] 1.1 `correctness` 组新增 `T1-event-marker-carries-actors`
- [x] 1.2 未修复代码上确认失败：`TargetIs matches the death event target`

## 2. 实施

- [x] 2.1 `TriggerEventMarker` 增加 `source` / `target`
- [x] 2.2 9 个事件创建点补齐字段
- [x] 2.3 条件层删除按类型的 switch
- [x] 2.4 `TriggerSystem` 每 tick 刷新 store 绑定
- [x] 2.5 两个既有触发器验证场景补齐标记字段

## 3. 验证

- [x] 3.1 `correctness` 40/40
- [x] 3.2 Debug/Release 全量 143/143，构建 0 error
- [x] 3.3 `openspec validate fix-trigger-event-actors --strict`
