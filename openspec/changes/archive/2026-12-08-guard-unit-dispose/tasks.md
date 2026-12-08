# 任务：guard-unit-dispose

## 0. 提案

- [x] 0.1 确认公开方法可绕过原生移除链
- [x] 0.2 用户要求继续单位模块

## 1. 实施

- [x] 1.1 `CleanupFinalizeEntityDispose` 增加 Disposing 阶段校验
- [x] 1.2 文档说明必须在原生移除之后调用
- [x] 1.3 回归 `UNIT-dispose-requires-disposing`

## 2. 验证

- [x] 2.1 `correctness` 71/71
- [x] 2.2 Debug/Release 全量 174/174
- [x] 2.3 `openspec validate guard-unit-dispose --strict`
