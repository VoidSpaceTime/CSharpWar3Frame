# 提案：同步模块加固（S1/S2/S3/S4/S6）

- 状态：已实施并通过 SDK 验证
- 等级：`light`；复盘：`R0 Direct`
- 来源：同步模块盘点，用户要求按顺序全部落地

## Why

- `SyncHelper.Register` 重复调用会重复注册原生同步事件；未 `Initialize` 时会把空 trigger 传给原生；也没有注销入口。
- `OnSyncReceived` 直接调用处理器，处理器异常会穿透到原生回调。
- `DecodeFloat` / `Base36ToInt` 是抛异常 API，损坏数据会打断消费方。
- `UISyncBridge` 丢弃发送者，消费方无法按玩家校验。

## What Changes

- `SyncHelper.Register`：校验参数；同前缀重复注册只更新处理器、不重复注册原生事件；`_syncTrigger` 为空时原生环境抛 `InvalidOperationException`（非原生只登记处理器）。
- 新增 `SyncHelper.Unregister(prefix)`。
- 新增 `SyncHelper.Dispatch(prefix, data, player)`：处理器异常只记录日志，不穿透；`OnSyncReceived` 改走它。
- `TryDecodeFloat` 与公开 `TryBase36ToInt`；`DecodeFloat` 改为内部委托并在失败时抛 `FormatException`。
- `UISyncRequest` 增加 `player`；`UISyncBridge.Consume` 增加 `Action<JPlayer,string>` 重载（旧签名保留为包装）；`UISyncResolveSystem` 把发送者传入消费方。
- 回归 `SYNC-module-hardening`：重复注册取最新、异常隔离、可反注册、非抛解析、发送者透传。

## Non-Goals

- 不做发送端限流/批量（S5 与 `batched-sync-send` 协议冲突一起处理）。
- 不做 `SyncContext` 断言（仍挂起）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `SyncHelper` / `UISyncBridge` / `UISyncRequest` / `UISyncResolveSystem` |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`entity-sync-identity` 与 `runtime-execution` 增加同步注册/隔离/发送者语义。

## 验收标准

1. 重复注册只保留最新处理器；处理器异常不外泄；可反注册。
2. 损坏数值可被 `TryDecode*` 拒绝而不抛异常。
3. 消费方能拿到发送者。
4. `correctness` 74/74；全量 177/177。

## 风险与回滚

- 处理器异常由"抛出"改为"记录后继续"，依赖异常中断同步的调试方式会变化；日志保留 prefix 与发送者。回滚恢复直接调用即可。
