# 任务：implement-projectile-model-visual

## 0. 提案

- [x] 0.1 确认 `ProjectileData.model` 无消费者、显式 `effectEntity` 路径已可用
- [x] 0.2 用户确认按建议实施

## 1. 实施

- [x] 1.1 `ProjectileSystem` 启动帧自动创建视觉并回写 `effectEntity`
- [x] 1.2 `ProjectileModel.scale` 可选写入 `EffectBase.sizeScale`
- [x] 1.3 删除死 Tag `ProjectilePositionDirty`
- [x] 1.4 回归：`E2-projectile-model-visual`

## 2. 验证

- [x] 2.1 `correctness` 50/50
- [x] 2.2 Debug/Release 全量 153/153
- [x] 2.3 `openspec validate implement-projectile-model-visual --strict`
