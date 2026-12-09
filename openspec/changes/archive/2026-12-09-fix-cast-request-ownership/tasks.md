# 任务：fix-cast-request-ownership

## 0. 提案

- [x] 0.1 backlog 指出普通技能请求不校验归属
- [x] 0.2 物品技能已有 owner 校验，普通技能缺失

## 1. 实施

- [x] 1.1 `CastRequestSystem` 增加 `IsAbilityOwnedBy`
- [x] 1.2 回归 `ABILITY-cast-request-ownership`

## 2. 验证

- [x] 2.1 `correctness` 84/84
- [x] 2.2 Debug/Release 全量 187/187
- [x] 2.3 `openspec validate fix-cast-request-ownership --strict`
