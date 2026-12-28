# 任务：extend-multiplayer-gameplay-probe

## 0. 提案与审核

- [ ] 0.1 用户审核提案并确认归档

## 1. 实施

- [x] 1.1 扩展 `MultiplayerProbeScenario`：`1..5` 动作发送、接收端执行与 `MPV-STATE` 输出
- [x] 1.2 探针单位/技能/物品创建与就绪检测（关闭自动索敌、重置初始血量）

## 2. 验证

- [x] 2.1 `dotnet build Projects/test/test.csproj -c Debug` 与 `run test -b -n` 构建通过
- [x] 2.2 单客户端等待 35 秒后 `A`/`1..5` 触发，状态变化与 `SLICE DONE PASS`
- [x] 2.3 双客户端 LAN 实测：两端 `MPV-RECV` 顺序/digest 一致、`MPV-STATE` 序列一致、含 UI 同步
- [x] 2.4 `openspec validate extend-multiplayer-gameplay-probe --strict`，写 `summary.md`
