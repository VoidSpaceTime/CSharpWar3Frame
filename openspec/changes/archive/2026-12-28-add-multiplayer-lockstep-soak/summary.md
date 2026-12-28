# 总结：add-multiplayer-lockstep-soak

## 结论

为 `MultiplayerProbeScenario` 增加 `0` 键启动的 60 步自动 soak：每秒发送一条 `cast/item/ui` 循环动作，约 60 秒内完成，用于长时双端锁步一致性验证。双客户端 LAN 实测两端 60 条 `MPV-RECV` 的 digest 序列和 60 条 `MPV-STATE` 逐行一致，发送端输出 `SOAK-DONE`。

## 改动

| 文件 | 改动 |
|---|---|
| `Projects/test/Scripts/Process/MultiplayerProbeScenario.cs` | 新增 `UIKey.D0` 启动 soak；每秒按 `cast`（每 10 步）/`item`（第 5 步）/`ui`（其余）发送，共 60 步；输出 `SOAK-START` / `SOAK-DONE`；`SendAction` 复用于手动与 soak |
| `README.md` | 更新验证状态（263/263、完整玩法探针、60 秒 soak、原生回调生命周期修复）与已知限制（手动拖边 resize 接受为限制、真实 WAN 未验证） |

## 验证证据

- 构建：`dotnet build Projects/test/test.csproj -c Debug` 通过。
- 双客户端 LAN（发送端 pid 41264 / 接收端 pid 51296，同一 `War3Frame Test` 房间）：
  - 发送端 `SOAK-START t=19.80` → `SOAK-DONE steps=60 t=80.13`，共发送 60 条（`cast` 6、`item` 6、`ui` 48）
  - 两端各收到 60 条 `MPV-RECV`，`n=1..60` 与每条 `digest` 序列完全一致；末尾 `n=60 digest=72df050b`
  - 两端各 60 条 `MPV-STATE` 逐行一致
  - 两端均 `SLICE DONE PASS`
- `openspec validate add-multiplayer-lockstep-soak --strict` 通过。

## 剩余

- 真实 WAN 延迟/丢包/跨平台网络环境不在本机 LAN soak 覆盖范围，继续记录为未验证风险。
