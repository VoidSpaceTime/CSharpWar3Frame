# 提案：补齐触发器内置条件库

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：触发器条件/动作库补齐

## Why

内置条件只有 `DamageGreater` / `TargetIs` / `SourceIs`。常见规则（目标带某 Buff、血量低于阈值、目标已死/存活）必须自己 `Register` 写代码，无法纯数据配置。

## What Changes

- 条件注册表增加内置 id：
  - 4 `HasBuff`：目标身上存在 `paramS[0]` 指定的 buffId；
  - 5 `HealthBelow` / 6 `HealthAbove`：目标生命百分比（当前/最终）低于/高于 `paramF[0]`（0..1）；
  - 7 `TargetIsDead` / 8 `TargetIsAlive`：目标死亡/存活。
- 动作注册表增加内置 id：
  - 6 `RemoveBuff`：移除目标身上 `paramS[0]` 指定的 Buff；
  - 7 `PurgeDebuffs`：清除目标全部减益 Buff；
  - 8 `Kill`：把目标推进到死亡状态（只改 ECS 生命周期，原生移除交给既有系统），并透传触发链深；
  - 9 `InterruptCast`：给目标挂 `CastInterruptedTag`，由施法/吟唱系统收尾。
- `TriggerConditions` / `TriggerActions` 增加对应工厂。
- 注册校验补充：`HasBuff` 需要 `paramS[0]`，生命阈值需要 `paramF[0]`，`RemoveBuff` 需要 `paramS[0]`。
- `UnitHelper.KillUnit` 增加可选 `chainDepth`，死亡事件标记沿用该链深，避免击杀动作重置被动/触发器连锁深度。
- 回归 `TRIGGER-condition-library` / `TRIGGER-action-library`：新条件与新动作各命中一次，缺参数注册被拒绝。

## Non-Goals

- 不做基于距离/朝向的条件（需要位置上下文，另议）。
- 不新增请求组件：新动作只改 ECS 状态或复用既有请求/标签。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `TriggerConditionRegistry`、`TriggerActionRegistry`、`TriggerSpecBuilder`、`TriggerHelper`、`UnitHelper` |
| `War3Frame.Generator/` | 不受影响 |
| `Projects/` | `correctness` 组新增 2 条回归 |

## Capabilities

- Modified Capabilities：`trigger-engine` 增加内置条件与动作。

## 验收标准

1. 四个新条件在对应事件/状态下命中，未满足时不命中。
2. 四个新动作分别移除 Buff、驱散减益、击杀目标、打断施法。
3. 缺参数的 `HasBuff` / `RemoveBuff` 在注册时抛 `ArgumentException`。
4. `correctness` 81/81；全量 184/184。
5. `openspec validate extend-trigger-conditions --strict` 通过。

## 风险与回滚

- 新条件 id 从 4 起、动作 id 从 6 起，未占用自定义 id（≥100）。`Kill` 只推进 ECS 生命周期并透传链深，不直接调用原生 API。回滚删除注册项与工厂即可。
