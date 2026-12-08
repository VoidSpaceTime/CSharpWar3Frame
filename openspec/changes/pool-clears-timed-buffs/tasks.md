# 任务：pool-clears-timed-buffs

## 0. 提案

- [x] 0.1 用户确认方案 A：清限时 Buff + 光环，保留永久/装备/技能
- [x] 0.2 用户指出区域永久 Buff 死亡清理的写法问题

## 1. 实施

- [x] 1.1 `BuffHelper.RemoveTimedBuffs`
- [x] 1.2 `RequestPool` 清理限时 Buff 与光环
- [x] 1.3 `AuraBinder` 候选跳过死亡单位
- [x] 1.4 回归 `UNIT-pool-clears-timed-buffs`、`AURA-permanent-buff-drops-on-death`

## 2. 验证

- [x] 2.1 `correctness` 73/73
- [x] 2.2 Debug/Release 全量 176/176
- [x] 2.3 `openspec validate pool-clears-timed-buffs --strict`
