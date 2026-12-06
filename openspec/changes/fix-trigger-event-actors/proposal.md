# 提案：事件标记携带统一参与者字段（T1/T4）

- 状态：2026-12-06 已按既定顺序实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：触发器系统梳理 T1、T4；触发器保持 ECS 数据驱动，不引入 OOP 规则对象

## Why

触发器条件 `TargetIs` / `SourceIs` 依赖 `TriggerConditionRegistry.GetEventTarget/GetEventSource`，这两个方法是按事件类型手写的 switch，只覆盖：

- 目标：`DamageEvent`、`HealEvent`、`BuffAppliedEvent`、`ControlStateChangedEvent`
- 来源：`DamageEvent`、`HealEvent`、`BuffAppliedEvent`

`UnitDiedEvent`、`UnitAttackedEvent`、`UnitLeveledEvent`、`AbilityUpgradedEvent`、`ProjectileExpiredEvent` 取目标一律返回 `default`，`TargetIs` 对它们恒不成立。回归在旧代码上确认失败：`TargetIs matches the death event target`。

另外 `TriggerSystem` 用 `_store ??=` 只缓存第一个事件的 store，跨 tick 或换 store 后会拿旧引用建规则索引（T4）。

## What Changes

- `TriggerEventMarker` 增加 `source` / `target` 两个字段，约定：`source` = 行为发起者（无则 `default`），`target` = 事件受体/主体。
- 9 个事件创建点各填写一次：伤害/治疗/Buff/投射物过期填双方；被攻击填攻守；死亡填 `source`=击杀者、`target`=死者；控制跳变/升级事件只填 `target`；技能升级同样只填 `target`。
- `GetEventTarget/GetEventSource` 改为直接读标记字段，删除按事件类型分支的 switch。新增事件类型只要填好标记即可被条件使用。
- `TriggerSystem` 改为每 tick 用当前事件所属 store 刷新绑定（删除 `??=` 缓存语义）。
- 两个既有触发器验证场景（`TriggerValidationScenario`、`TriggerCooldownValidationScenario`）在手工创建伤害事件时补齐标记字段。

## Non-Goals

- 不合并事件类型，不改事件实体 1 tick 生命周期。
- 不新增动作（T2）、不加连锁护栏（T3）、不做事件命名空间重构。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `TriggerEventMarker` 增字段；1 个条件文件简化；9 个创建点补字段；TriggerSystem 刷新 store |
| `War3Frame.Generator/` | 不受影响（AOT schema 自动覆盖新字段） |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 T1 用例；两个既有场景补标记字段 |

## Capabilities

- Added Capabilities：`trigger-engine`，约定事件标记必须携带参与者字段。

## 验收标准

1. 先红：旧代码上 `T1-event-marker-carries-actors` 失败于 `TargetIs matches the death event target`。
2. 修复后 `correctness` 40/40；Debug/Release 全量 143/143。
3. `openspec validate fix-trigger-event-actors --strict` 通过。

## 风险与回滚

- 手工创建事件却不填标记字段的调用方会失去 `TargetIs`/`SourceIs` 匹配（旧实现也只对 4 种事件有效）；仓库内创建点已全部补齐。
- `TriggerSystem` 不再跨 tick 复用 store 绑定；规则与事件必须位于同一 `EntityStore`。
