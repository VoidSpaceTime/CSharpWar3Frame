# 任务：fix-buff-refresh-absorb

## 0. 提案

- [x] 0.1 读码确认施加吸收、刷新不吸收
- [x] 0.2 用户同意 B1+B2 一起做

## 1. 回归先行（先红）

- [x] 1.1 `correctness` 组新增 `B1-buff-refresh-respects-absorb`
- [x] 1.2 旧代码确认失败：`refreshing during invulnerability is absorbed again`

## 2. 实施

- [x] 2.1 `ResolveContribution` 统一贡献解析
- [x] 2.2 `RefreshCore` 非叠层值更新与叠层总值写回都经过解析
- [x] 2.3 删除无调用方的 `AddPermanentBuff`

## 3. 验证

- [x] 3.1 `correctness` 51/51
- [x] 3.2 Debug/Release 全量 154/154
- [x] 3.3 无 `AddPermanentBuff` 残留
- [x] 3.4 `openspec validate fix-buff-refresh-absorb --strict`
