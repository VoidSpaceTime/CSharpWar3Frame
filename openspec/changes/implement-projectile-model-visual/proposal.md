# 提案：弹道配置模型自动创建视觉（E2）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：效果管线梳理 E2

## Why

`ProjectileData.model` 全仓无消费者：作者在效果链里配了弹道模型，但只有手动传 `effectEntity` 时才会有视觉；直接配 `model` 看起来生效、实际没有表现。`ProjectileModel.scale` 同样没有接入点，`ProjectilePositionDirty` 是无引用的死 Tag。

## What Changes

- `ProjectileSystem` 在弹道启动帧（`PendingStart → InFlight`）发现 `model` 非空且 `effectEntity` 为空时，按起点自动创建一个位置型特效实体，并回写 `ProjectileData.effectEntity`。
- 自动创建走"查询内收集、循环外执行"，避免结构变更违规。
- 若发射器实体带 `ProjectileModel` 且 `scale > 0`，写入视觉的 `EffectBase.sizeScale`；`animateScale` 暂不接。
- 删除死 Tag `ProjectilePositionDirty`。
- 回归：配置 model 的弹道自动出现视觉、跟随位置、到达后收到 `EffectDestroyRequest`。

## Non-Goals

- 不改变已有 `effectEntity` 显式传入路径。
- 不接 `animateScale`，不处理 `ProjectileRuntimeState.phaseOffset`。
- 不处理 `EffectNativeSystem` 句柄丢失（E3，需客户端验证）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `ProjectileSystem` 增加自动视觉创建；删除 1 个死 Tag |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条 E2 回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加弹道视觉自动创建与销毁。

## 验收标准

1. 配 `model` 的弹道首帧出现视觉实体，模型与配置一致。
2. 视觉位置随弹道更新；到达后视觉收到销毁请求。
3. Debug/Release 全量回归全过；`openspec validate implement-projectile-model-visual --strict` 通过。

## 风险与回滚

- 只为 `model` 非空且未显式提供 `effectEntity` 的弹道新增视觉，旧路径不变；回滚删除自动创建分支即可。
