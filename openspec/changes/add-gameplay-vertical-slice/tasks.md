# 任务：add-gameplay-vertical-slice

## 0. 提案与审核

- [ ] 0.1 用户审核提案（用户休息期间预备实施，待审核后提交归档）

## 1. 实施

- [x] 1.1 新增 `GameplayVerticalSliceScenario`（模板单位/移动/施法/伤害/Buff/死亡复活/入池/物品/UI 点击与键盘）
- [x] 1.2 `Projects/test/Program.cs` 接入 `Register()`

## 2. 验证

- [x] 2.1 SDK 全量回归 Debug/Release 260/260
- [x] 2.2 KKWE 客户端 JIT `run test -b` 完整 SLICE PASS（pid 47836）
- [x] 2.3 KKWE 客户端 AOT `run test -r` 完整 SLICE PASS（pid 32700，isAot=True）
- [x] 2.4 `openspec validate add-gameplay-vertical-slice --strict`
- [x] 2.5 写 `summary.md`
