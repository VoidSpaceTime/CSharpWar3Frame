# 提案：玩家索引边界校验并删除死队伍 Helper

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：玩家/队伍模块盘点 P2–P4

## Why

- `PlayerHelper.GetPlayer(index)` 无越界检查，未初始化或索引错误时直接 `IndexOutOfRangeException`。
- `SetAllianceBit` 直接 `state.bits[target.index]`，目标索引越界会崩溃。
- `InitializePlayers` 在中途抛异常时已经把静态镜像替换掉，后续所有玩家查询都会落到坏数据。
- `TeamHelper` 0 调用点、半数方法被注释，且依赖无保护的 `GetPlayer`，属于遗留死代码。

## What Changes

- `GetPlayer`：索引不在 `[0, Players.Length)` 时抛 `ArgumentOutOfRangeException`。
- `SetAllianceBit`：目标索引不在联盟位数组范围内时抛 `ArgumentOutOfRangeException`。
- `InitializePlayers`：先整体校验所有 `player.index` 在 `[0,16)`，再替换静态镜像；文档注明"只在游戏开始调用一次，重复调用会重置联盟状态"。
- 删除 `TeamHelper.cs`（仓库内无引用）。
- 回归 `PLAYER-index-bounds`：越界/负数索引、越界结盟目标、非法初始化均被拒绝，且失败不替换静态镜像。

## Non-Goals

- 不改玩家同步系统（`PlayerNativeSyncSystem`）的增量同步逻辑。
- 不把 `InitializePlayers` 改成幂等（按用户确认：它只在开局调用一次）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `PlayerHelper` 增加边界校验；删除 `TeamHelper` |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`runtime-execution` 增加玩家索引边界约束。

## 验收标准

1. 越界/负数玩家索引与越界结盟目标抛 `ArgumentOutOfRangeException`。
2. 非法初始化不替换静态镜像。
3. `correctness` 70/70；Debug/Release 全量 173/173。
4. `openspec validate harden-player-bounds --strict` 通过。

## 风险与回滚

- 之前依赖裸 `IndexOutOfRangeException` 的调用方会看到更明确的异常类型；回滚删除校验即可。
