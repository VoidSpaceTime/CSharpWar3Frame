# 提案：施法打断标签生命周期收敛

- 状态：已实施并通过 SDK 验证
- 等级：`fast`；复盘：`R0 Direct`
- 来源：backlog ECS P2（`CastState.cs:113`）+ 新增 `InterruptCast` 触发器动作

## Why

`CastInterruptedTag` 是意图型 `ITag`。若单位空闲时被挂上，现有系统只在施法推进阶段清除它，空闲期没有任何清理点；该单位下一次施法会立即读到旧标签并被打断。新增的 `InterruptCast` 触发器动作直接给事件目标挂标签，使这个问题更容易被触发。

## What Changes

- `TriggerActionRegistry.InterruptCast` 只对拥有 `CastState` 的目标挂 `CastInterruptedTag`；空闲目标直接忽略。
- `CastRequestSystem.Process` 在有效请求开始时清除残留的 `CastInterruptedTag`，空闲期遗留标签不再打断新施法。
- 回归 `ABILITY-interrupt-tag-lifetime`：空闲残留标签可正常起手；空闲目标不被动作打标签；施法中的目标会被打标签。

## Non-Goals

- 不改变 `CastInterruptedTag` 的既有语义（一次性打断意图）。
- 不新增空闲期清理系统；标签只在施法开始时清理，空闲期不承载行为。
- 不改变打断后的冷却/`OnInterrupted` 规则。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `CastingSystem.CastRequestSystem`、`TriggerActionRegistry` |
| `War3Frame.Generator/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`cast-move-workflow` 增加打断标签生命周期约束。

## 验收标准

1. 空闲单位残留 `CastInterruptedTag` 时，新 `CastRequest` 仍能正常进入施法并清除标签。
2. `InterruptCast` 对空闲目标不产生标签，对施法中的目标产生标签。
3. `correctness` 83/83；Debug/Release 全量 186/186。
4. `openspec validate fix-cast-interrupt-tag-lifetime --strict` 通过。

## 风险与回滚

- 若同一 tick 既收到打断标签又收到新施法请求，新请求会被视为更新的意图，旧标签被清除；这与“新有效请求替换当前施法”的既有语义一致。
- 回滚删除两处清除/守卫与回归即可。
