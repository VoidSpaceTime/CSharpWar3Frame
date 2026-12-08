# 任务：harden-player-bounds

## 0. 提案

- [x] 0.1 盘点玩家/队伍模块
- [x] 0.2 用户同意删除 TeamHelper，InitializePlayers 保持开局一次

## 1. 实施

- [x] 1.1 `GetPlayer` 索引校验
- [x] 1.2 `SetAllianceBit` 目标索引校验
- [x] 1.3 `InitializePlayers` 先校验后替换镜像
- [x] 1.4 删除 `TeamHelper.cs`
- [x] 1.5 回归 `PLAYER-index-bounds`

## 2. 验证

- [x] 2.1 `correctness` 70/70
- [x] 2.2 Debug/Release 全量 173/173
- [x] 2.3 `openspec validate harden-player-bounds --strict`
