# 提案：Aura 成员进入/离开事件（阶段 4）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：`refactor-aura-domain` 阶段 4

## Why

Aura 领域已经有成员差分，但差分结果只落成 `AuraMemberLink`，触发器/剧情无法感知"单位进入或离开光环/地面区域"。阶段 4 把差分结果广播成事件，复用现有事件实体与清理链路。

## What Changes

- 新增 `AuraEnteredEvent` / `AuraExitedEvent`（携带 `aura` 与 `unit`），登记到 `EventTypeRegistry`。
- `AuraPolicy` 增加 `emitMembershipEvents`（默认关闭，按玩法开启），避免所有光环无条件产生事件。
- `AuraBinder` 在新建成员、移除成员、发射器释放时广播对应事件；标记 `source` 取跟随 owner（无 owner 为 `default`），`target` 为成员单位。
- 事件实体由 `EventCleanupSystem`（order 132）统一清理，消费窗口 1 tick。

## Non-Goals

- 不改变 Aura 施加/刷新/离开的 Buff 语义。
- 不为地面区域/单位光环默认开启事件。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 新增 2 个事件组件、1 个策略字段、Binder 广播 3 处 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条 AURA 回归 |

## Capabilities

- Modified Capabilities：`aura-domain` 增加成员事件。

## 验收标准

1. 开启 `emitMembershipEvents` 后，进入、离开、发射器释放各广播一次，标记携带发射器与单位。
2. 重复刷新不重复广播；未开启时不产生事件。
3. Debug/Release 全量回归全过；`openspec validate add-aura-membership-events --strict` 通过。

## 风险与回滚

- 事件为可选输出，默认关闭；回滚只需删除广播调用与事件组件。
