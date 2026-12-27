# 任务：add-multiplayer-sync-probe

## 0. 提案与审核

- [x] 0.1 用户批准提案

## 1. 实施

- [x] 1.1 新增 `MultiplayerProbeScenario`（`mpv` 前缀、键盘订阅、发送/接收日志与摘要；方法名 `Register` 避免回归自动收集）
- [x] 1.2 `Projects/test/Program.cs` 接入探针，`War3Init` 前开启 `EnableKeyEvents`，后设置根控件
- [x] 1.3 `Projects/test/w3x` 测试地图改为 2 玩家槽并重命名 `War3Frame Test`
- [x] 1.4 构建测试项目验证编译

## 2. 验证

- [x] 2.1 SDK 全量回归 260/260
- [x] 2.2 单客户端 `run test -b` 验证 `MPV-SEND` / `MPV-RECV` 回环
- [x] 2.3 双客户端 LAN 验证（KKWE 两客户端进入 `War3Frame Test`，两端按 A，接收序列与摘要一致）
- [x] 2.4 `openspec validate add-multiplayer-sync-probe --strict`
- [x] 2.5 写 `summary.md`，归档
