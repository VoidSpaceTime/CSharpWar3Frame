# 提案：施法请求校验技能归属

- 状态：已实施并通过 SDK 验证
- 等级：`fast`；复盘：`R0 Direct`
- 来源：backlog P3（`CastingSystem.cs:145-148`）

## Why

`CastRequestSystem` 只校验技能存在、就绪、消耗与控制状态，不校验技能是否属于施法者。任何单位都能为另一个单位拥有的技能写入 `CastRequest`，造成越权施法或错误消耗他人技能。物品技能已由 `IsValidItemCast` 校验 owner，普通技能没有对应检查。

## What Changes

- `CastRequestSystem.Process` 增加 `IsAbilityOwnedBy` 校验：技能登记了 `AbilityOwner` 时，只有 owner 能发起施法；无 owner 的共享技能保持可施放。
- 回归 `ABILITY-cast-request-ownership`：非 owner 请求被拒绝且技能保持 Ready；owner 可以正常施法。

## Non-Goals

- 不改变物品技能的既有 owner/链接校验。
- 不校验“技能是否在当前技能槽”，槽位一致性仍由技能装配流程负责。
- 不处理网络层伪造请求；本校验只约束本地 ECS 请求实体。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `CastRequestSystem` 增加归属校验 |
| `War3Frame.Generator/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`cast-move-workflow` 增加施法请求归属约束。

## 验收标准

1. 非 owner 对登记了 `AbilityOwner` 的技能发起 `CastRequest` 被拒绝，技能保持 Ready。
2. owner 可正常施法。
3. `correctness` 84/84；Debug/Release 全量 187/187。
4. `openspec validate fix-cast-request-ownership --strict` 通过。

## 风险与回滚

- 若业务上存在“共享技能由非 owner 施放”的设计，需要在技能上不登记 `AbilityOwner`；当前装配流程都会登记 owner，因此行为符合预期。
- 回滚删除校验调用与回归即可。
