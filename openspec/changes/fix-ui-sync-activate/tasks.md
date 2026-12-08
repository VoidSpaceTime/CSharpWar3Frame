# 任务：fix-ui-sync-activate

## 0. 提案

- [x] 0.1 确认 Consume 早于原生就绪不会补注册
- [x] 0.2 用户要求提交并继续

## 1. 实施

- [x] 1.1 `SyncHelper.IsInitialized`
- [x] 1.2 `UISyncBridge.RegisterNativePrefix/Activate/IsPrefixRegistered`
- [x] 1.3 `War3Init` 调用 `Activate`
- [x] 1.4 回归 `SYNC-consume-before-native-defers`

## 2. 验证

- [x] 2.1 `correctness` 75/75
- [x] 2.2 Debug/Release 全量 178/178
- [x] 2.3 客户端 10 场景 PASS，`UI sync activate: True`，`handle ref: 1 -> 2 -> 1`
- [x] 2.4 `openspec validate fix-ui-sync-activate --strict`
