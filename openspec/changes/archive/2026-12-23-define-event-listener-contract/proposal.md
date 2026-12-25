# 提案：事件监听系统默认节拍与生成器诊断（D4 spec 方案）

## 元信息

- **Change ID**：`define-event-listener-contract`
- **提案等级**：`full`（系统注册契约、生成器诊断与运行时行为）
- **复盘强度**：计划 `R2 Targeted`
- **状态**：已实施并验证（2026-12-23 用户批准）
- **关联**：`framework-design-decisions` D4 用户已同意

## Why

`EventCleanupSystem`（order 132）每 tick 清理由 `TriggerEventMarker` 标记的事件实体。当前 `KillRewardSystem`、`AbilityPassiveTriggerSystem`、`AbilityPassiveDeathSystem`、事件相关 `ItemSystem` 与 `TriggerSystem` 等监听系统都没实现 `ITimedSystem`，恰好同用 Root 默认 0.03125s 节拍并保持同相位，所以暂时不丢事件。但没有任何契约或编译期约束：后续若监听系统声明自定义 `Interval`、改为 `Immediate` 或 order ≥ 132，会静默漏掉一 tick 生命周期内的原始事件。

## What Changes

1. 新增显式标记 `[EventListenerSystem]`，事件监听系统必须标注。
2. 编译器契约：标记系统必须是 `SystemKind.Interval`、order < 132，且不得实现 `ITimedSystem` 声明正间隔（必须跟随 Root 默认节拍）。
3. `SystemGenerator` 增加诊断：`[EventListenerSystem]` 仅作编译期诊断标记，不改变运行时注册/调度；对标记系统校验非 `Interval`、order ≥ 132、实现 `ITimedSystem` 或缺少 `[SystemRegister]`，均报编译错误且不生成注册。
4. AGENTS 增加对应契约说明；现有事件监听系统在实施阶段补标记并通过回归。
5. 本次先建立 spec delta 与实施任务，不修改运行时代码。

## Capabilities

### Modified Capabilities

- `runtime-execution`：定义事件监听系统的默认节拍与 order < 132 契约。
- `generated-registration`：定义 `[EventListenerSystem]` 的编译期诊断与错误行为。

## Impact（计划实施时）

- `War3Frame/`：新增 `EventListenerSystemAttribute`；为现有事件监听系统补标记。
- `War3Frame.Generator/`：`SystemGenerator` 校验与诊断。
- `Projects/Regression/`：生成器诊断回归与监听系统相位回归。
- `FrameBuild/`、`CSharpWar3Frame/`、`FastMDX/`、`ModelFormat/`、`Vendor/`：不受影响。

## 验收标准（实施阶段）

1. 带 `[EventListenerSystem]` 的系统若为 `Immediate`、order ≥ 132、自定义 `Interval` 或缺少 `[SystemRegister]`，均在声明位置报错且不生成注册。
2. 合法默认节拍监听系统正常注册并保持同一 root 相位。
3. 全量回归与 OpenSpec 严格校验通过。
