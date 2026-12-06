# 任务：fix-channel-target-loss

## 0. 提案

- [x] 0.1 读码确认引导阶段缺少目标复查、前摇复查跳过已删除目标
- [x] 0.2 用户批准 S1（2026-12-06「同意 一步步来……先做S1」）

## 1. 回归先行（先红）

- [x] 1.1 `correctness` 组新增 `S1-channel-stops-when-target-lost`（目标死亡、目标删除、点目标不受影响）
- [x] 1.2 未修复代码上确认失败：`target death clears the channel`

## 2. 实施

- [x] 2.1 `CastState` 增加 `hasUnitTarget` 快照；`CastRequestSystem` 两处创建点写入
- [x] 2.2 `CastingSystem.IsUnitTargetLost` 统一判定；前摇完成点改用它
- [x] 2.3 `ChannelingSystem` 增加目标丢失检查，走 `InterruptChannel`

## 3. 验证

- [x] 3.1 `correctness` 38/38
- [x] 3.2 Debug/Release 全量 141/141，构建 0 error
- [x] 3.3 `openspec validate fix-channel-target-loss --strict`
