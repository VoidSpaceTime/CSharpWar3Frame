# 任务：bound-ability-passive-chain

## 0. 提案

- [x] 0.1 被动连锁无上限，全局触发器已有 MaxDepth
- [x] 0.2 用户要求补护栏

## 1. 实施

- [x] 1.1 `TriggerBehaviorEffect` 支持 `chainDepth`
- [x] 1.2 被动触发读取/递增事件链深，超限跳过
- [x] 1.3 效果管线请求复制链深
- [x] 1.4 回归 `ABILITY-passive-chain-depth`

## 2. 验证

- [x] 2.1 `correctness` 79/79
- [x] 2.2 Debug/Release 全量 182/182
- [x] 2.3 `openspec validate bound-ability-passive-chain --strict`
