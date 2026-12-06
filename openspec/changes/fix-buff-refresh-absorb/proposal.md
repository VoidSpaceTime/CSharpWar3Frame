# 提案：控制 Buff 刷新遵守无敌/免疫吸收，并清理死 API

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：Buff 模块梳理 B1、B2

## Why

- 施加控制 Buff 时，`CreateBuffInternal` 会通过 `ControlHelper.ShouldAbsorbControl` 把无敌/免疫期间的贡献压成 0；但刷新路径 `RefreshCore` 直接写 `spec.value`，不复查吸收。
- 后果：单位开着无敌时被刷新一次眩晕/沉默，贡献仍是满值；无敌结束后控制按完整时长生效，违反"无敌期间施加的控制不在结束后延迟爆发"的约定。
- `AddPermanentBuff` 在 Aura 领域重构后已无调用方，是死公共 API。

## What Changes

- 新增 `BuffHelper.ResolveContribution(buff, value)`：控制属性在无敌/免疫期间返回 0；非 Attribute 型或无法解析所属单位时原样返回。
- `RefreshCore` 的非叠层值更新与叠层总值写回都经过该解析；值未变化时仍不打脏。
- 删除无调用方的 `BuffHelper.AddPermanentBuff`。
- 回归 `B1-buff-refresh-respects-absorb`：无敌中施加 → 0；解除后刷新 → 80；再次进入无敌后刷新 → 0。

## Non-Goals

- 不改变 `GetEffectiveValue` 的读取期压制语义。
- 不处理 Buff 其它待办（如叠层控制、UI 展示）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `BuffHelper` 增加贡献解析并在刷新路径使用；删除 1 个死方法 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条 B1 回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加"控制 Buff 刷新同样遵守吸收"。

## 验收标准

1. 先红：旧代码上 `B1-buff-refresh-respects-absorb` 失败于 `refreshing during invulnerability is absorbed again`。
2. 修复后 `correctness` 51/51；Debug/Release 全量 154/154。
3. 全仓无 `AddPermanentBuff` 引用。
4. `openspec validate fix-buff-refresh-absorb --strict` 通过。

## 风险与回滚

- 刷新控制 Buff 时若目标正处于无敌/免疫，贡献会从满值降为 0；这是本次要修的行为。非控制 Buff 与 DoT 不受影响。
