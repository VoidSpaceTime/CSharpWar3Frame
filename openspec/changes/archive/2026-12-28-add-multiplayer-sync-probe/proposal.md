# 提案：最小双客户端联机同步探针（键盘 → 同步 → 双端日志）

## 元信息

- **Change ID**：`add-multiplayer-sync-probe`
- **提案等级**：`fast`（仅 `Projects/test` 验证场景，无框架行为变更）
- **状态**：待审核
- **创建**：2026-12-28
- **来源**：`production-readiness` P2.1 / P1.4（联机锁步与键盘同步复验）

## Why

当前只有单客户端 SDK 回归与单客户端 `DzSyncData` 回环验证；还没有可在真实双客户端 LAN 环境执行的最小探针。P2 与 P1.4 需要一个可重复执行的场景：

- 验证键盘事件（事件驱动）经 `UISyncBridge.Send` 提交的同步意图能被两个客户端按相同顺序收到
- 为后续扩展移动/施法/伤害/物品/UI 同步探针提供骨架

## What Changes

1. 新增 `Projects/test/Scripts/Process/MultiplayerProbeScenario.cs`：
   - 注册前缀 `mpv`：`UISyncBridge.Consume("mpv", (sender, data) => ...)`
   - 初始化时（或 `Program.cs`）设置 `UIInput.EnableKeyEvents = true`，创建并持有 `UIFrame(0)` 作为 `UIInput.Root`
   - 订阅 `UIInput.KeyDown`：按 `A` 时通过 `UISyncBridge.Send("mpv", SyncHelper.Encode(...))` 发送 `key|<playerIndex>|<seq>`，日志输出 `MPV-SEND pid=<pid> player=<index> seq=<n> data=<data>`
   - 接收处理器只记录与更新本地探针计数，日志输出 `MPV-RECV pid=<pid> sender=<sender> data=<data> seq=<n> state=<digest>`（`digest` 为已收消息按顺序拼接/简短的确定性摘要）
2. `Projects/test/Program.cs`：在 `War3Init` 前开启 `EnableKeyEvents`，在 `War3Init` 后设置探针根控件并注册场景；保留现有场景输出。
3. `Projects/test` 地图模板（`w3x/map/war3map.j`、`w3x/table/w3i.ini`）改为 2 个玩家槽（Player 0/1）并把地图名称改为 `War3Frame Test`，便于 LAN 列表识别与双客户端加入；玩家 0/1 同一队伍，出生点区分。
4. 手工双客户端步骤：`run test -b -n` 重建地图 → `multi 2` 启动两个客户端 → LAN 地图列表选 `War3Frame Test`，一个创建游戏、另一个加入 → 分别在两端按 A → 比对 `%TEMP%\war3frame-client-<pid>.log` 的 `MPV-RECV`/`digest`。

## Non-Goals

- 不改框架 `War3Frame/` 代码；不改变同步协议/按键实现。
- 本步只做键盘 → 同步 → 双端接收探针；移动/施法/伤害/物品/UI 同步探针后续扩展。
- 不自动启动 War3；不自动操作 LAN 菜单。

## Impact

| 区域 | 影响 |
|---|---|
| `Projects/test/` | 新增探针场景并接入 `Program.cs` |
| `War3Frame/`、`FrameBuild/`、`CSharpWar3Frame/`、`Projects/Regression/` | 不受影响 |
| `Vendor/`、模型/资源 | 不受影响 |

## 验收标准

1. `Projects/test` 构建（Debug/Release JIT）通过；SDK 回归不下降（基线 260/260）。
2. 单客户端日志至少出现 `MPV-SEND` 与一次 `MPV-RECV`（回环）且格式正确。
3. 真实双客户端 LAN 运行时，两端日志的 `MPV-RECV` 顺序与 `data` 一致（人工/用户确认）。
4. `openspec validate add-multiplayer-sync-probe --strict` 通过。

## 风险与回滚

- `Projects/test` 总是启用 `EnableKeyEvents`，若用户不启动 War3 则只影响测试项目客户端；当前测试项目仅用于客户端验证。
- 探针日志会增加日志正文，但每按一次键只产生一行 send + 两行 recv，不影响现有场景判定。
- 回滚：删除探针文件与 `Program.cs` 接线。
