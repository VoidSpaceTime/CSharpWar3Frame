# 任务：add-multiplayer-lockstep-soak

## 0. 提案与审核

- [ ] 0.1 用户审核提案并确认归档

## 1. 实施

- [x] 1.1 `MultiplayerProbeScenario` 增加 `0` 键启动的 60 步 soak 自动动作
- [x] 1.2 同步 `README.md` 验证状态与已知限制

## 2. 验证

- [x] 2.1 `dotnet build Projects/test/test.csproj -c Debug` 通过
- [x] 2.2 双客户端 LAN soak：两端各收 60 条、digest 一致、`MPV-STATE` 一致、发送端 `SOAK-DONE`
- [x] 2.3 `openspec validate add-multiplayer-lockstep-soak --strict`，写 `summary.md`
