# 提案：弹道模板视觉每次发射克隆

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：效果管线剩余 P2：模板级 `effectEntity` 被多枚弹道共享

## Why

`EffectChainBuilder.Projectile(effectEntity: ...)` 把视觉实体写进效果规格；规格是模板级数据，每次施法复用。运行时 `ProjectileData.effectEntity` 直接指向同一实体，导致：

- 多枚弹道共用一个视觉，位置互相覆盖；
- 首枚到达时 `DestroyProjectileVisual` 删除共享实体，后续弹道失去视觉。

## What Changes

- 新增 `ProjectileVisualOwner`：标记视觉实体属于哪枚弹道。
- `ProjectileSystem` 启动帧判断视觉是否归当前弹道所有；不是则克隆一份视觉（复制模板 `EffectBase` 外观，模型优先用弹道配置），挂 `ProjectileVisualOwner` 后写回。
- 模板实体保留，不被弹道生命周期删除。
- 回归 `PROJECTILE-template-visual-cloned`：两枚弹道共享模板启动后各自拥有独立视觉，模板外观被复制且模板保留。

## Non-Goals

- 不改 `ProjectileSystem` 的轨迹/命中/到达逻辑。
- 不处理 `ProjectileRuntimeState.phaseOffset` 等未使用字段。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 `ProjectileVisualOwner`；`ProjectileSystem` 启动帧克隆模板视觉 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加弹道视觉归属与克隆。

## 验收标准

1. 两枚弹道使用同一模板启动后 `effectEntity` 不同且都不等于模板。
2. 克隆视觉复制模板外观；模板实体保留。
3. `correctness` 76/76；全量 179/179。
4. `openspec validate clone-projectile-template-visual --strict` 通过。

## 风险与回滚

- 之前依赖"模板实体即弹道视觉"的调用方会看到模板不再被移动/销毁；这正是修复目标。回滚删除归属判断即可。
