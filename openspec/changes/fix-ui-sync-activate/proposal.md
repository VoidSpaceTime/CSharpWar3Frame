# 提案：原生就绪后补注册 UI 同步前缀

- 状态：已实施；SDK 与客户端均已验证（原生就绪前 Consume → Activate 后 `IsPrefixRegistered=True`）
- 等级：`light`；复盘：`R0 Direct`
- 来源：同步模块加固后发现的遗留缺口

## Why

`UISyncBridge.Consume` 在 `War3Init` 之前调用时，`NativeReady=false`，只保存处理器，**不会补注册原生同步事件**。例如测试里的 `HeroSelectExample` 在场景初始化阶段就 `Consume("hero")`，之后原生就绪也不会真正接入，同步数据永远不会到达。

## What Changes

- `SyncHelper` 暴露 `IsInitialized`。
- `UISyncBridge` 抽出 `RegisterNativePrefix`：仅在原生就绪且 `SyncHelper` 已初始化时注册，并记录已注册前缀。
- `Consume` 调用该入口；新增 `Activate()` 遍历已登记 prefix 补注册；新增 `IsPrefixRegistered` 诊断。
- `War3Init` 在 `SyncHelper.Initialize`、`NativeReady=true` 之后调用 `UISyncBridge.Activate()`。
- 回归 `SYNC-consume-before-native-defers`：原生未就绪时 `Consume` 不会被错误标记为已注册。

## Non-Goals

- 不做发送端限流/批量（S5 与 `batched-sync-send` 一起处理）。
- 不做 `SyncContext` 断言（仍挂起）。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `SyncHelper.IsInitialized`；`UISyncBridge` 补注册；`War3Init` 调用 `Activate` |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `correctness` 组新增 1 条回归 |

## Capabilities

- Modified Capabilities：`entity-sync-identity` 增加"原生就绪后补注册"。

## 验收标准

1. 原生未就绪时 Consume 不标记已注册；`Activate` 幂等。
2. `correctness` 75/75；全量 178/178。
3. 客户端启动正常（无崩溃）。
4. `openspec validate fix-ui-sync-activate --strict` 通过。

## 风险与回滚

- 补注册只对已登记 prefix 执行一次；回滚删除 `Activate` 调用即可恢复原行为。
