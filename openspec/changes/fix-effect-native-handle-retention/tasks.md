# 任务：fix-effect-native-handle-retention

## 0. 提案

- [x] 0.1 读码确认循环内创建、循环外写回
- [x] 0.2 用户要求继续 N3 并客户端验证

## 1. 实施

- [x] 1.1 收集阶段（无结构变更）
- [x] 1.2 循环外创建并立即写回 `EffectNative` + 全字段脏标记
- [x] 1.3 0 句柄回收实体
- [x] 1.4 同步阶段不再创建句柄

## 2. 验证

- [x] 2.1 Debug/Release 全量 172/172
- [x] 2.2 客户端 10 场景 PASS，`handle ref: 1 -> 2 -> 1`
- [x] 2.3 `openspec validate fix-effect-native-handle-retention --strict`
