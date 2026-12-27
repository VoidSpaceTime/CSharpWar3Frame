# 总结：add-multiplayer-sync-probe

## 结论

最小双客户端联机同步探针已落地并在 KKWE 真实 LAN 双客户端验证通过：两端按键经事件驱动键盘 → `UISyncBridge.Send` → `DzSyncData` → 双端按相同顺序收到，`MPV-RECV` 的 `data`、`n` 与 FNV-1a `digest` 完全一致。SDK 回归 260/260。

## 改动

| 文件 | 改动 |
|---|---|
| `Projects/test/Scripts/Process/MultiplayerProbeScenario.cs`（新增） | 注册 `mpv` 前缀；订阅 `UIInput.KeyDown`，按 A 时发送 `key|<playerIndex>|<seq>` 并日志 `MPV-SEND`；接收日志 `MPV-RECV`（含 sender、data、n、digest）；`Register` 而非 `Initialize` 避免被 `Projects/Regression` 自动收集 |
| `Projects/test/Program.cs` | `War3Init` 前调用 `MultiplayerProbeScenario.Register`，之后 `AttachRoot()` 设置 `UIFrame(0)` 根控件 |
| `Projects/test/w3x/table/w3i.ini`、`Projects/test/w3x/map/war3map.j` | 地图名称改为 `War3Frame Test`；改为 2 玩家槽（Player 0/1，同队伍，独立出生点），支持 LAN 双客户端 |

## 验证

- SDK：Debug 260/260、Release 260/260（本变更只改 `Projects/test` 与地图模板，不影响 War3Frame 运行时）
- `openspec validate add-multiplayer-sync-probe --strict` 通过
- 单客户端：KKWE pid 9772 按 A → `MPV-SEND player=0 seq=1 data=key|0|1`，回环 `MPV-RECV sender=1048584 data=key|0|1 n=1 digest=a082504f`
- 真实双客户端 LAN（KKWE，地图 `War3Frame Test`，pid 42476 与 40516）：
  - 42476：`MPV-SEND player=0 seq=1 data=key|0|1` → `MPV-RECV sender=1048584 data=key|0|1 n=1 digest=a082504f` → `MPV-RECV sender=1048585 data=key|1|1 n=2 digest=a88c3b64`
  - 40516：`MPV-RECV sender=1048584 data=key|0|1 n=1 digest=a082504f` → `MPV-SEND player=1 seq=1 data=key|1|1` → `MPV-RECV sender=1048585 data=key|1|1 n=2 digest=a88c3b64`
  - 两端接收顺序、data 与 digest 一致
- 已关闭两个客户端

## 剩余风险 / 未验证

- 探针只覆盖 键盘 → 同步 → 双端接收顺序；移动/施法/伤害/物品/UI 同步的端到端行为探针尚未扩展（P2.1 后续）。
- 真实多客户端网络延迟/乱序场景未测试（本机 LAN 无丢包/延迟）；`MPV-SEND` 无时间戳，仅比较接收顺序与摘要。
- 测试地图现在固定 2 玩家与名称 `War3Frame Test`；若其他单客户端场景依赖原 1 玩家/`xlik` 名称需注意（已检索无）。
- 地图中旧测试文件（keytest/probe/WorldEditTestMap/xzq）保留在 `C:/Games/war3/Maps/Test`，未清理。
