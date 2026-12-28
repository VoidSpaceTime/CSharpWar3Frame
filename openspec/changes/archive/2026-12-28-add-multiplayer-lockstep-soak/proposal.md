# 提案：增加双客户端长时锁步 soak 自动动作

## 元信息

- **Change ID**：`add-multiplayer-lockstep-soak`
- **提案等级**：`fast`（仅测试场景扩展与验证文档同步，无框架行为变更）
- **状态**：实施中
- **创建**：2026-12-28
- **来源**：`production-readiness` 剩余项：多客户端长时间锁步验证

## Why

现有 `mpv` 探针需要人工逐次按键；需要一种可自动运行约 60 秒、持续产生确定性同步动作的 soak 路径，用于验证长时间运行下同步顺序/摘要与 ECS 状态仍保持一致（尤其覆盖刚修复的原生回调 20 秒生命周期问题）。

## What Changes

1. `Projects/test/Scripts/Process/MultiplayerProbeScenario.cs`：
   - 按 `0`（`UIKey.D0`）启动 soak：发送方每秒发送一条动作，共 60 步；动作按 `cast`（每 10 步）/`item`（每 10 步中的第 5 步）/`ui`（其余）循环，避开会杀死目标的 `damage` 循环。
   - 发送方输出 `SOAK-START` / `SOAK-DONE`，两端继续输出 `MPV-SEND` / `MPV-RECV` / `MPV-STATE`。
2. `README.md`：同步当前验证状态与已知限制（完整玩法同步探针已完成、手动拖边 resize 作为已接受限制记录、补充原生回调生命周期修复说明）。

## Non-Goals

- 不模拟 WAN 延迟/丢包（本机 LAN 环境）。
- 不修改框架逻辑。

## Impact

| 区域 | 影响 |
|---|---|
| `Projects/test/` | 探针新增 soak 启动键与自动发送 |
| `README.md` | 验证状态与已知限制同步 |
| `War3Frame/` 等 | 不受影响 |

## 验收标准

1. `dotnet build Projects/test/test.csproj -c Debug` 通过。
2. 双客户端 LAN 中在一个客户端按 `0` 后，约 60 秒内两端各收到 60 条 soak 动作，`digest` 序列一致，`MPV-STATE` 序列一致，发送端输出 `SOAK-DONE`。
3. `openspec validate add-multiplayer-lockstep-soak --strict` 通过。
