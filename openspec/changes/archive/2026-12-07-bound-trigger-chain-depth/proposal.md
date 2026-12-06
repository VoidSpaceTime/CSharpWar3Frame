# 提案：触发链深度上限（T3）

- 状态：2026-12-06 已按既定路线（链深方案）实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：触发器系统梳理 T3

## Why：伤害触发伤害的完整链路

```text
DamageEvent(depth=N)  ← DamageResolveSystem(125) 创建
  → TriggerSystem(131) 命中规则
      → TriggerActionRegistry.Damage
          → DamageRequest + TriggerChain{depth=N+1}
  → 下一 tick DamageResolveSystem 消费
      → DamageEvent(marker.chainDepth=N+1)
      → DamagePostProcessRegistry：吸血 → HealRequest（无链，depth=0）
                                  反射 → DamageRequest（skipPostProcess=true，无链）
  → TriggerSystem 再次读取，超过上限后只等清理
```

链路本身没有一个全局计数器，规则只要带 `Damage` 动作且不限次数，就能一 tick 一跳无限持续。现有 `Count(n)` 需要规则作者自己写，不能作为引擎级保障。

## What Changes

- 新增 `TriggerChain : IComponent { depth }`：动作创建的请求实体携带下一跳深度。
- `TriggerEventMarker` 增加 `chainDepth`：结算系统把请求的链深抄进事件标记；系统/原生直接产生的事件为 0。
- `TriggerChainRules.MaxDepth = 16`，`TriggerSystem` 对 `chainDepth > MaxDepth` 的事件只等 `EventCleanupSystem` 清理，不再匹配规则。
- 内置动作 `Damage` / `Heal` / `BuffApply` 写 `TriggerChain{depth = 事件链深 + 1}`。
- `DamageResolveSystem` / `HealResolveSystem` / `BuffApplyResolveSystem` 在创建事件时写入链深。

## 已知边界

- 后处理产生的请求（吸血、反射）不继承链深：反射请求带 `skipPostProcess=true` 自身终止；吸血产生的治疗若被规则监听，会在下一跳从 0 重新计数，仍需靠上限收敛。
- `Move` / `Cast` 动作只向已有实体写意图组件，不产生请求实体，因此不携带链深；后续若为移动到达加事件，需要单独决定是否传播。
- 上限 16 是引擎级兜底，不是玩法参数；需要更长连锁的规则应显式拆成多段或调整常量。

## Non-Goals

- 不改变 `Count` / `Cooldown` / `Once` 语义。
- 不新增移动/到达事件（另议）。
- 不对后处理请求做链深传播。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 触发组件增 `TriggerChain` 与链深字段；三个结算系统写链深；`TriggerSystem` 增超限跳过 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 T3 用例 |

## Capabilities

- Added Capabilities：`trigger-engine` 增加连锁深度上限。

## 验收标准

1. `correctness` 43/43；Debug/Release 全量 146/146。
2. 深度低于上限的事件正常触发；动作请求带 `parent + 1`；结算后事件链深一致；超限事件不触发、不产生新请求。
3. `openspec validate bound-trigger-chain-depth --strict` 通过。

## 风险与回滚

- 正常玩法（链深 0–2）无行为变化；超过 16 跳的连锁会被截断，这是预期行为。
- 回滚只需移除链深写入与超限判断，组件字段可保留。
