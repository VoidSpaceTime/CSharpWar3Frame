# 总结：guard-native-zero-handles

## 结论

原生创建路径的 0 句柄防护已补齐：UI 输入触发器、玩家单位事件桥、同步初始化、预置实体枚举、原生计时器在创建返回 0 时不再驱动后续原生 API；降级路径输出一次诊断并继续启动，计时器 0 句柄按初始化失败处理（销毁已创建计时器并抛 `InvalidOperationException`）。Debug/Release 全量回归 258/258。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Core/UI/UIInput.cs` | 新增 `TryCreateTrigger(label)`：0 句柄输出诊断并返回 null；鼠标按键/移动/滚轮/缩放/按键注册统一走该入口 |
| `War3Frame/initialization/War3Init/NativePlayerEventBridge.cs` | trigger 或 condition 0 句柄时告警（每类一次）并跳过；condition 失败时销毁已建 trigger |
| `War3Frame/Src/Core/Sync/SyncHelper.cs` | `Initialize` 创建 trigger 返回 0 时置 `_syncTrigger = null`、告警、保持 `_initialized=true`；`Register` 改为 `UIRuntime.NativeReady && !_initialized` 才抛"未初始化"，允许降级登记本地处理器；重置新告警标记 |
| `War3Frame/Src/Systems/Native/PresetEntityAdoption.cs` | `GetWorldBounds` 为 0 跳过全部；`CreateGroup` 为 0 跳过单位枚举但继续可破坏物；仅在非 0 时 `DestroyGroup`/`RemoveRect` |
| `War3Frame/Src/Systems/Native/War3NativeBootstrap.cs` | `StartTimers` 检查两个 `CreateTimer` 结果，0 则销毁已创建非 0 句柄并抛异常；`StartPeriodicTimer` 0 句柄抛异常 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 `NATIVE-zero-handle-creation-paths`（源码级分支断言）与 `SYNC-register-after-trigger-failure`（反射模拟 trigger 失败后本地 Register/Dispatch 仍可用） |

## 验证

- SDK：Debug 258/258、Release 258/258
- `openspec validate guard-native-zero-handles --strict` 通过；`--all --strict` 21/21
- 未启动 War3；本变更只影响 0 句柄失败分支与同步降级逻辑，正常路径不变。

## 剩余风险

- 0 句柄分支仅在 SDK 通过源码断言与同步降级行为回归覆盖；真实原生创建失败（`CreateTrigger`/`CreateGroup`/`CreateTimer` 返回 0）无法在正常 KKWE 客户端复现，未做客户端故障注入验证。
- 计时器 0 句柄改为抛异常会使 `War3Init` 回滚初始化标记并向上抛出；需调用方在异常后重试或报错（正常环境不会发生）。
- `NativePlayerEventBridge` 的告警/失败标记为进程级一次，测试隔离未重置（仅启动一次路径使用）。
