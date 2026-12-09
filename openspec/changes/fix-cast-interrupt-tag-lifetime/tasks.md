# 任务：fix-cast-interrupt-tag-lifetime

## 0. 提案

- [x] 0.1 backlog 指出空闲期标签永不清理
- [x] 0.2 新 `InterruptCast` 动作使问题可达

## 1. 实施

- [x] 1.1 `InterruptCast` 仅对带 `CastState` 的目标打标签
- [x] 1.2 有效 `CastRequest` 开始时清除残留标签
- [x] 1.3 回归 `ABILITY-interrupt-tag-lifetime`

## 2. 验证

- [x] 2.1 `correctness` 83/83
- [x] 2.2 Debug/Release 全量 186/186
- [x] 2.3 `openspec validate fix-cast-interrupt-tag-lifetime --strict`
