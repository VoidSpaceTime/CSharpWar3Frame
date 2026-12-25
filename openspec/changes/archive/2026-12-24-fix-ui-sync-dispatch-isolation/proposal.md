# 提案：UI 同步处理器异常隔离（R6 剩余信任边界）

## 元信息

- **Change ID**：`fix-ui-sync-dispatch-isolation`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`
- **状态**：已实施并验证（2026-12-24 用户批准继续处理 backlog）
- **日期**：2026-12-24
- **来源**：backlog 候选 R6「同步数据来自其他玩家，属于信任边界」

## Why

`SyncHelper.Dispatch` 已捕获处理器异常并记录，但 `UISyncBridge.Dispatch` 直接调用消费处理器。UI 同步数据来自其他玩家，恶意或损坏的字段导致处理器抛异常时，异常会从 `UISyncResolveSystem` 穿透到整个 `Root.Update`，中断当帧同步 tick。安全解码辅助 `TryDecodeFloat`/`TryBase36ToInt`/`TryDecodeEntity` 已存在；抛异常的 `DecodeFloat`/`Base36ToInt` 仍保留既有 API 契约。

## What Changes

1. `UISyncBridge.Dispatch` 捕获处理器异常并记录 prefix/player，不向同步 tick 传播。
2. `UISyncResolveSystem` 保持 finally 删除请求；同批后续请求继续分发。
3. 增加回归：UI 处理器抛异常不穿透 Root.Update，多个请求都被消费删除。

## Capabilities

### Modified Capabilities

- `entity-sync-identity`：UI 同步处理器异常隔离契约。

## Impact

- `War3Frame/`：`Src/Core/Sync/UISyncBridge.cs`。
- `Projects/Regression/`：新增回归。
- 其他区域不受影响。

## 验收标准

1. UI 同步处理器抛异常时 `UISyncResolveSystem` 不向 `Root.Update` 抛出异常。
2. 请求实体仍被删除，后续请求继续处理。
3. 全量 SDK 回归与严格校验通过。
