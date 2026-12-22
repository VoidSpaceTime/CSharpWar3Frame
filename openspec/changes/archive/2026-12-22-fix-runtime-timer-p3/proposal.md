# 提案：修复运行时 P3 计时契约

## 元信息

- **Change ID**：`fix-runtime-timer-p3`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`（生成注册契约 + 运行时回归）
- **状态**：已批准实施（2026-12-22 用户同意）
- **日期**：2026-12-22

## Why

2026-11-01 审查遗留两项运行时 P3：

- `CastRequestSystem` 注册为 `SystemKind.Immediate`，但实现 `ITimedSystem` 并声明 `Interval = 0.02`。生成器对 `Immediate` 直接以 `0f` 间隔加入 `TimedSystemRoot`，`Interval` 永远不会被读取，形成误导性契约。
- `TimerTaskSystem` 遇到 `timer.owner.IsNull` 时删除承载实体。`TimerTask` 实际挂在宿主单位上，调用方漏填或 `owner` 失效时会误删宿主，并绕过正常生命周期清理。

## What Changes

1. `CastRequestSystem` 移除 `ITimedSystem` 与 `Interval`，保留 `SystemKind.Immediate`。
2. `SystemGenerator` 对角标为 `SystemKind.Immediate` 且实现 `ITimedSystem` 的框架系统报 `WFGEN003`，并跳过注册生成。
3. `TimerTaskSystem` 遇到 `timer.owner.IsNull` 时只移除该实体的 `TimerTask` 组件，不再删除实体；同步更新 `TimerTask` 注释契约。
4. 增加生成器与运行时回归，覆盖上述行为。

## Capabilities

### Modified Capabilities

- `generated-registration`：Immediate 系统不得实现 `ITimedSystem`，违规在声明位置报错且不生成注册。
- `runtime-execution`：无效 owner 的 `TimerTask` 只回收计时组件，不删除承载实体。

## Impact

- `War3Frame/`：`Src/Systems/Ability/CastingSystem.cs`、`Src/Systems/Time/TimerTaskSystem.cs`、`Src/Components/Time.cs`。
- `War3Frame.Generator/`：`SystemGenerator.cs`。
- `Projects/Regression/`：生成器与运行时回归。
- `FrameBuild/`、`CSharpWar3Frame/`、`FastMDX/`、`ModelFormat/`、`Vendor/`：不受影响。

## 验收标准

1. `CastRequestSystem` 不再声明 `ITimedSystem`/`Interval`，既有施法回归通过。
2. 框架内 `Immediate + ITimedSystem` 系统在声明位置报 `WFGEN003` 且不生成注册；`Interval + ITimedSystem` 仍正常生成。
3. 带有空 owner 或已删除 owner 的 `TimerTask` 宿主在推进后仍存在且丢失 `TimerTask`；正常计时流程回归通过。
4. Release 重建与全量 SDK 回归通过，`openspec validate fix-runtime-timer-p3 --strict` 通过。
