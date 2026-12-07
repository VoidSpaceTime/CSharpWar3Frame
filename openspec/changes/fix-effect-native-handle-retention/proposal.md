# 提案：特效句柄先写回再同步（N3）

- 状态：已实施；SDK 与客户端均已验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：原生模块梳理 N3

## Why

`EffectNativeSystem` 在查询循环内创建原生句柄，循环外才把 `EffectNative` 写回 ECS。若同一轮里后续任一原生调用抛异常，已创建的句柄既不在 ECS 里、也没有销毁，形成泄漏；下一轮还会重新创建。

## What Changes

- `EffectNativeSystem` 改为三阶段：
  1. 收集缺少 `EffectNative` 的视觉实体（纯查询，不做结构变更）；
  2. 循环外创建句柄，成功则立即 `AddComponent(EffectNative)` 并挂全字段脏标记；失败（0 句柄）回收实体；
  3. 再执行位置/外观/动画/销毁同步。
- 移除 `_toAddNative` 延迟写回列表；同步阶段不再创建句柄。

## Non-Goals

- 不改原生调用本身与销毁链路。
- 不做异常隔离（单特效同步异常仍会中断本轮，但句柄已保留）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `EffectNativeSystem` 改为三阶段，句柄创建后立即写回 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | 无新增回归；客户端场景覆盖 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加"句柄先写回再同步"。

## 验收标准

1. SDK 全量 172/172。
2. 客户端 10 个场景全部 PASS，`handle ref: 1 -> 2 -> 1`。
3. `openspec validate fix-effect-native-handle-retention --strict` 通过。

## 风险与回滚

- 每轮多一次轻量查询（只收集缺句柄实体），正常路径开销可忽略。回滚恢复循环内创建 + 延迟写回即可。
