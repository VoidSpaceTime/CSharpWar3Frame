# Tasks

## 1. Spec 方案确认

- [x] 1.1 审核 `runtime-execution` 与 `generated-registration` 的 spec delta。
- [x] 1.2 确认 `[EventListenerSystem]` 标记名称与诊断复用 `WFGEN003`。

## 2. 实施（待 spec 批准后）

- [x] 2.1 新增 `EventListenerSystemAttribute` 并为现有事件监听系统补标记。
- [x] 2.2 `SystemGenerator` 增加 `[EventListenerSystem]` 校验与诊断，违规不生成注册。
- [x] 2.3 增加生成器诊断回归与监听/清理同相位运行时回归。
- [x] 2.4 更新 AGENTS 的事件监听系统契约说明。

## 3. 验证与归档

- [x] 3.1 Release 重建、全量 SDK 回归、`openspec validate --all --strict` 通过。
- [x] 3.2 写 `summary.md` 并归档。
