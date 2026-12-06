# 任务：consume-item-on-cast

## 0. 提案

- [x] 0.1 确认 `isConsumable` 无读取者、`ItemStoredTag` 无生产者
- [x] 0.2 用户选择"生效点消耗"并同意删除死 Tag

## 1. 回归先行（先红）

- [x] 1.1 `correctness` 组新增 `I1-consumable-consumed-at-cast`
- [x] 1.2 旧代码确认失败：无 `ItemDestroyRequest`

## 2. 实施

- [x] 2.1 `ItemHelper.ConsumeOnCast`
- [x] 2.2 `CastingSystem.TryCommitEffect` 生效点调用
- [x] 2.3 删除 `ItemStoredTag` 及相关读写

## 3. 验证

- [x] 3.1 `correctness` 52/52
- [x] 3.2 Debug/Release 全量 155/155
- [x] 3.3 无 `ItemStoredTag` 残留
- [x] 3.4 `openspec validate consume-item-on-cast --strict`
