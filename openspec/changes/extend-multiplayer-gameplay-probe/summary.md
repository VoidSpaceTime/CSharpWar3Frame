# 总结：extend-multiplayer-gameplay-probe

## 结论

扩展 `MultiplayerProbeScenario` 为双客户端玩法同步探针，覆盖键 `A`（key）与 `1..5`（move/cast/damage/item/ui）。单客户端等待 35 秒后全动作通过；双客户端 LAN 两端 `MPV-RECV` 顺序与最终摘要一致、`MPV-STATE` 序列逐行一致，并保持垂直切片 `SLICE DONE PASS`。

## 改动

| 文件 | 改动 |
|---|---|
| `Projects/test/Scripts/Process/MultiplayerProbeScenario.cs` | 新增 `mpv_unit` 模板、探针英雄/目标/技能/护符与 UI 文本；`1..5` 发送动作并在接收端执行；状态日志 `MPV-STATE x/y/move/targetHp/heroHp/ui`；就绪关闭自动索敌并重置初始血量；英雄 600,900、目标 1700,600、移动目标 600,600 |
| 无框架改动 | 生命周期缺陷修复见 `fix-native-callback-lifetime` |

## 验证证据

- 构建：`dotnet build Projects/test/test.csproj -c Debug` 通过；`run test -b -n` 打包通过。
- 单客户端（pid 25348，等待 35 秒后操作）：
  - `MPV-SEND/RECV` 6 条：`key|0|1`、`move|0|2`、`cast|0|3`、`damage|0|4`、`item|0|5`、`ui|0|6`
  - 状态变化：移动 y 900→~610、`move=1`；施法 `targetHp 600→550`；伤害 `550→520`；物品 `heroHp 300→360`；UI `ui=synced-6`
  - `SLICE DONE PASS`
- 双客户端 LAN（pid 38248 / 51140，双方操作）：
  - 两端各收到 36 条 `MPV-RECV`，顺序与 `digest` 完全一致，末尾 `n=36 digest=3971f4c4`
  - 两端各 59 条 `MPV-STATE` 逐行一致（含 `ui=synced-9/10/26` 等 UI 同步结果）
  - 两端均 `SLICE DONE PASS`
- `openspec validate extend-multiplayer-gameplay-probe --strict` 通过。

## 说明

- 验证期间发现原生具名回调约 20 秒后失效，已拆分到 `fix-native-callback-lifetime` 修复并验证；本探针依赖该修复才能在长时间等待后继续操作。
- 探针操作时按键会同时被客户端原生键位使用（如 `1` 也可能触发单位技能），但同步探针动作以 `mpv` 消息为准。
