# 提案：单位终态收尾只允许 Disposing 阶段

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：单位模块盘点 U2

## Why

`UnitHelper.CleanupFinalizeEntityDispose` 是公开方法，直接删除 ECS 实体并回收附属对象。若被业务代码在 Alive/Death 等阶段调用，会绕过 `UnitRemoveNativeSystem` 的原生移除链，造成原生句柄泄漏或原生单位残留。

## What Changes

- `CleanupFinalizeEntityDispose` 增加阶段校验：只有 `UnitLifecyclePhase.Disposing` 才允许执行；其他阶段抛 `InvalidOperationException`，实体保持不变。
- 文档明确：必须在原生移除之后调用。
- 回归 `UNIT-dispose-requires-disposing`：Alive 单位被拒绝且不删除；Disposing 单位正常收尾并删除。

## Non-Goals

- 不改 `UnitLifecycleDisposeSystem` 的调度与顺序。
- 不处理单位池清 Buff（U1，另议）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UnitHelper.CleanupFinalizeEntityDispose` 增加阶段校验 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加单位终态收尾的阶段约束。

## 验收标准

1. 非 Disposing 阶段调用抛异常且不删除实体。
2. Disposing 阶段正常收尾。
3. `correctness` 71/71；全量 174/174。
4. `openspec validate guard-unit-dispose --strict` 通过。

## 风险与回滚

- 若有外部代码此前在其它阶段直接调用该方法，会从"静默删除"变为显式异常；这是期望的收紧。回滚删除校验即可。
