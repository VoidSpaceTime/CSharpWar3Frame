# 任务：bound-trigger-chain-depth

## 0. 提案

- [x] 0.1 梳理伤害触发伤害的完整链路（动作 → 请求 → 结算 → 事件 → 匹配）
- [x] 0.2 用户选择链深方案（2026-12-06）

## 1. 实施

- [x] 1.1 `TriggerChain` 组件与 `TriggerChainRules.MaxDepth`
- [x] 1.2 `TriggerEventMarker.chainDepth`
- [x] 1.3 动作 `Damage`/`Heal`/`BuffApply` 写 `parent + 1`
- [x] 1.4 三个结算系统把链深写入事件
- [x] 1.5 `TriggerSystem` 跳过超限事件

## 2. 验证

- [x] 2.1 `correctness` 43/43
- [x] 2.2 Debug/Release 全量 146/146，构建 0 error
- [x] 2.3 `openspec validate bound-trigger-chain-depth --strict`
