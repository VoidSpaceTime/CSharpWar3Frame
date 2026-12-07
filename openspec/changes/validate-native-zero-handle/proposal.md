# 提案：原生 0 句柄不写回、不登记

- 状态：已实施并通过 SDK 验证（正常路径需客户端回归）
- 等级：`light`；复盘：`R0 Direct`
- 来源：原生模块梳理 N2

## Why

原生创建失败时返回 0 句柄，现有代码仍继续：

- `UnitCreateNativeSystem` 对 0 句柄执行 `HandleAdd`、登记反查索引、写 `UnitNative`，后续系统会用 0 驱动移动/属性/移除。
- `EffectNativeSystem` 创建失败仍写 `EffectNative`，同步调用拿 0 句柄。
- `HandleHelper` / `NativeEntityIndex` 本身也不防 0 或 null（`JHandle` 是类，`default` 为 null）。

## What Changes

- `HandleHelper.HandleAdd/HandleRemove`：null 或 0 句柄直接返回。
- `NativeEntityIndex.Register/Unregister/TryGetByNative`：null 或 0 句柄不登记、不反查。
- `UnitCreateNativeSystem`：`CreateUnit` 返回 0 时保留 ECS 实体但不写 `UnitNative`、不登记、仅移除请求并输出警告。
- `EffectNativeSystem`：原生特效创建返回 0 时回收视觉实体，不写 `EffectNative`。
- 回归 `N2-native-zero-handle`：0/null 句柄不进入反查索引，helper 不抛异常。

## Non-Goals

- 不改变正常创建路径。
- 不处理 `EffectNativeSystem` 创建成功但后续同步抛异常的句柄丢失（N3，客户端相关）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 句柄 helper、反查索引、单位/特效创建系统增加 0 句柄防护 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`jassvm-native-call` 增加 0 句柄不登记/不写回。

## 验收标准

1. 先红：0 句柄测试抛 NRE（`JHandle` 为 null）。
2. 修复后 0/null 句柄被忽略；`correctness` 69/69；全量 172/172。
3. `openspec validate validate-native-zero-handle --strict` 通过。

## 风险与回滚

- 创建失败时实体保留但无原生句柄，业务可据此跳过原生表现；回滚删除防护即可（会恢复 0 句柄驱动）。
