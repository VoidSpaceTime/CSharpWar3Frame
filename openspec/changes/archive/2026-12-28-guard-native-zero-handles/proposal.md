# 提案：补齐原生创建 0 句柄防护（Trigger / Group / Timer）

## 元信息

- **Change ID**：`guard-native-zero-handles`
- **提案等级**：`light`
- **复盘强度**：`R2 Targeted`（技术正确性 + 原生边界）
- **状态**：待审核
- **创建**：2026-12-28
- **来源**：`production-readiness` P0.2（backlog：原生创建路径 0 句柄未逐一校验）

## Why

`UnitCreateNativeSystem`（`CreateUnit`）与 `EffectNativeSystem`（特效）已有 0 句柄防护，`HandleHelper` / `NativeEntityIndex` 也会忽略 0。但其余原生创建路径仍未校验，创建失败返回 0 时会把 0 句柄传给后续原生 API 或保留无效对象：

1. `UIInput.RegisterNative`：鼠标按键 / 移动 / 滚轮 / 窗口缩放共 7 个 `CreateTrigger`，0 句柄仍会调用 `DzTriggerRegister*ByCode` 并加入保活表。
2. `NativePlayerEventBridge.RegisterPlayerUnitAttacked`：`CreateTrigger` / `Condition` 0 句柄仍调用 `TriggerAddCondition` / `TriggerRegisterPlayerUnitEvent`。
3. `SyncHelper.Initialize`：`CreateTrigger` 返回 0 时 `_syncTrigger` 非 null，后续 `TryRegisterNativePrefix` 仍调用 `DzTriggerRegisterSyncData`（无效句柄），且 `Register` 在原生环境下无法区分"未初始化"与"初始化但创建失败"。
4. `PresetEntityAdoption.AdoptAll`：`GetWorldBounds` / `CreateGroup` 返回 0 仍调用枚举 API；`RemoveRect` / `DestroyGroup` 无保护。
5. `War3NativeBootstrap.StartTimers` / `StartPeriodicTimer`：`CreateTimer` 返回 0 仍调用 `TimerStart`，且失败回滚只处理异常不处理 0 句柄。

## What Changes

1. **UI 输入**：`UIInput` 统一触发器创建入口；`CreateTrigger` 返回 0 时输出一次诊断并跳过该组注册，不调用 `DzTriggerRegister*ByCode`、不加入 `_triggers`。
2. **原生事件桥**：`NativePlayerEventBridge` 在 trigger 或 condition 为 0 时输出一次诊断并跳过该玩家注册，不调用后续原生 API。
3. **同步初始化**：`SyncHelper.Initialize` 在 `CreateTrigger` 返回 0 时把 `_syncTrigger` 置 null、输出诊断、保持 `_initialized = true`；`Register` 用 `_initialized` 判定"已初始化但原生订阅不可用"，允许仅登记本地处理器；`TryRegisterNativePrefix` / `HasNativeSyncRegistration` 继续按 `_syncTrigger` null 跳过原生订阅。
4. **预置实体枚举**：`PresetEntityAdoption.AdoptAll` 对 `GetWorldBounds` 与 `CreateGroup` 的 0 句柄做保护：缺失 world 直接跳过并告警；缺失 group 跳过单位枚举但仍可枚举可破坏物；仅在句柄非 0 时调用 `RemoveRect` / `DestroyGroup`。
5. **原生计时器**：`War3NativeBootstrap.StartTimers` 检测两个 `CreateTimer` 结果为 0 时销毁已创建的非 0 计时器并抛 `InvalidOperationException`；`StartPeriodicTimer` 返回 0 时抛 `InvalidOperationException`。
6. **回归**：新增 SDK 回归断言上述路径存在 0 句柄分支与跳过行为（源码级检查 + 既有零句柄行为回归）；现有 `N2-native-zero-handle` 保持通过。

## Non-Goals

- 不改 `War3.CallNative` 的参数封送、null 检查与 fastcall 逻辑。
- 不改 `UnitCreateNativeSystem` / `EffectNativeSystem` 既有 0 句柄行为。
- 不为其他 JassApi 创建函数（如 CreateUnit 的地图脚本调用方）新增统一封装。
- 不改界面布局/同步协议/构建流程。

## Capabilities

### Modified Capabilities

- `jassvm-native-call`：扩展"0 句柄不登记、不写回"覆盖 Trigger / Condition / Group / Rect / Timer 及同步/UI/事件桥初始化路径。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIInput`、`NativePlayerEventBridge`、`SyncHelper`、`PresetEntityAdoption`、`War3NativeBootstrap` |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/Regression/` | 新增零句柄路径回归 |
| `Vendor/`、模型/资源 | 不受影响 |

## 验收标准

1. 上述五处创建路径在 0 句柄时不再调用后续原生 API 或保留无效对象；输出一次诊断并继续启动流程（除计时器按初始化失败处理）。
2. `SyncHelper.Initialize` 创建 trigger 失败时仍允许本地 `Register`/`Dispatch`（原生订阅关闭），不误抛"必须先 Initialize"。
3. Debug/Release 全量回归不下降（基线 256/256）；`openspec validate guard-native-zero-handles --strict` 与 `--all --strict` 通过。

## 风险与回滚

- 初始化告警改为一次输出，避免无宿主环境重复刷屏；不影响正常路径。
- 计时器创建失败从"静默用 0 继续"改为抛出 `InvalidOperationException` 使 `War3Init` 回滚初始化标记；正常 War3 环境 `CreateTimer` 不会返回 0。
- 回滚：移除各路径的 0 句柄分支，恢复原调用。
