# 提案：技能被动链深护栏

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：技能被动触发后续：被动连锁无上限

## Why

`AbilityPassiveTriggerSystem` 读取 `DamageEvent` 触发被动；被动行为造成的伤害会生成新的 `DamageEvent`，下一 tick 再触发，形成无限连锁。全局触发器已有 `TriggerChainRules.MaxDepth=16`，但被动系统没有接入。

## What Changes

- `AbilityEffectHelper.TriggerBehaviorEffect` 增加可选 `chainDepth`：大于 0 时给新建效果实体挂 `TriggerChain`。
- 被动触发读取事件标记的 `chainDepth`：超过 `MaxDepth` 直接跳过；否则以 `depth + 1` 触发。
- 效果管线创建 `DamageRequest` / `HealRequest` / `BuffApplyRequest` 时复制效果实体的链深；三个 Resolve 系统继续把请求链深写入下一跳事件。
- `OnDeath` 同样读取死亡事件链深；装备/周期被动从 0 起算。
- 回归 `ABILITY-passive-chain-depth`：超限事件不触发；低深度事件触发且效果、请求、下一跳事件都保留递增后的链深。

## Non-Goals

- 不改全局 `TriggerSystem` 的链深语义。
- 不对装备/周期被动额外增加独立深度来源。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 被动触发与效果管线传递链深 |
| `War3Frame.Generator/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加技能被动链深上限。

## 验收标准

1. 超过上限的伤害事件不再触发被动。
2. 未超限事件的被动效果、请求与下一跳事件链深依次 +1。
3. `correctness` 79/79；全量 182/182。
4. `openspec validate bound-ability-passive-chain --strict` 通过。

## 风险与回滚

- 正常连锁（0–2）无行为变化；超过 16 跳会被截断。回滚删除链深传递即可。
