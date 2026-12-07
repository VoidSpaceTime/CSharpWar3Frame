# 提案：删除死标记 TimerExpired

- 状态：已实施并通过 SDK 验证
- 等级：`fast`（无行为契约变化，归档用 `--skip-specs`）
- 来源：时间模块梳理 T1

## Why

`TimerTaskSystem` 在计时到期时给计时实体打 `TimerExpired`，但全仓没有消费方：

- 单位身上的计时器会把该 Tag 永久留在单位上（只有复活路径曾经顺带移除）。
- `UnitHelper.CleanupFinalizeEntityDispose` 还要专门移除它。
- 唯一“使用”是 `QueryStructuralSafetyScenario` 的断言。

它是一个只有写入、没有读取的噪声标记。

## What Changes

- 删除 `TimerExpired` 定义，以及 `TimerTaskSystem` / `UnitHelper` 中的写入与清理。
- 更新 `QueryStructuralSafetyScenario`：不再断言该 Tag，只断言 `TimerTask` 被移除。
- 在 `TimerTask` 文档中补充"每实体单计时槽"的已知限制：同一实体需要并行计时时应使用独立计时实体并以 `owner` 指回。

## Non-Goals

- 不改 `DurationSystem` 的推进语义。
- 不重构单计时槽限制（现有单位流程不冲突）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 删除 1 个 Tag 及 4 处读写 |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | 既有结构安全场景少一条断言 |

## 验收标准

1. 全仓无 `TimerExpired` 引用。
2. Debug/Release 全量回归 155/155，构建 0 error。
3. `openspec validate remove-timer-expired-tag --strict` 通过。

## 风险与回滚

- 若外部代码依赖该 Tag 作为“计时到期”观测点会失效；仓库内无消费方。回滚恢复定义与写入即可。
