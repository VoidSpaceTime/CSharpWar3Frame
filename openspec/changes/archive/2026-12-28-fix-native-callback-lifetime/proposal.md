# 提案：修复原生具名回调与注册字符串生命周期

## 元信息

- **Change ID**：`fix-native-callback-lifetime`
- **提案等级**：`light`（原生桥生命周期缺陷修复 + 回归断言）
- **状态**：已实施并通过客户端验证，待用户审核归档
- **创建**：2026-12-28
- **来源**：`extend-multiplayer-gameplay-probe` 验证中发现原生键盘/鼠标回调约 20 秒后全部失效

## Why

KKWE 下 `DzTriggerRegisterKeyEvent` / 鼠标 / 滚轮 / 移动 / 窗口缩放事件注册使用 `War3.GetOrCreateNamedCodeName` 生成的具名 JASS 函数，天然函数名通过 `JassVM.CreateJassFunction` 传入。原实现用 `fixed (byte* namePtr = utf8Bytes)` 把**托管临时字节数组**的指针交给原生 `CreateFunction`，原生层保存该指针；.NET GC 回收数组后，具名函数无法再按名字解析，约 20 秒后所有原生输入回调静默失效（触发器仍 enabled、句柄引用数仍为 2）。

同类问题：`War3.CallNative` 对 `string` 参数创建临时原生字符串对象并在调用返回后立即释放；`DzTriggerRegister*Event`、`DzTriggerRegisterSyncData` 等会把字符串保留到之后的原生接口不应接收这种悬空指针。

诊断证据：
- 每 5 秒注册一个新 A 键触发器并记录年龄：年龄 15 秒的具名回调可被 `ExecuteFunc` 执行，年龄 ≥20 秒无法执行；触发器始终 `enabled=True`、`ref=2`。
- 改为非托管持久函数名缓冲后，`ExecuteFunc` 在年龄 25 秒仍成功；单客户端等待 35 秒后 `A`/`1..5` 全部触发。
- 双客户端 LAN 36 条同步消息 `digest` 一致、59 条 `MPV-STATE` 逐行一致。

## What Changes

1. `War3Frame/Library/JassVM/JassVM.cs`：`CreateJassFunction` 使用按函数名缓存的非托管 UTF-8 缓冲区（`Marshal.StringToCoTaskMemUTF8`）传给原生 `CreateFunction`，不再传托管临时数组指针。
2. `War3Frame/Library/JassVM/Native.cs`：新增 `War3.GetPersistentNativeString`，按内容缓存非托管原生字符串对象，供原生层长期保存字符串参数的注册/配置接口使用。
3. `War3Frame/Library/Api/DzApi.cs`：`DzTriggerRegisterKeyEvent` / `MouseEvent` / `MouseMoveEvent` / `MouseWheelEvent` / `WindowResizeEvent` 的 `func` 与 `DzTriggerRegisterSyncData` 的 `prefix` 改传持久原生字符串；立即消费字符串的接口保持原临时字符串行为。
4. `Projects/Regression/BacklogRuntimeRegression.cs`：新增 `JASS-named-function-name-buffer-persistent` 与 `NATIVE-persistent-string-registration` 回归断言。

## Spec Delta

- `jassvm-native-call`：新增 `Requirement: 原生注册字符串与具名函数名必须持久存活`。

## Non-Goals

- 不改 `DzTriggerRegister*ByCode` 路线选择。
- 不改变立即消费字符串参数的原生调用封送与释放行为。
- 不引入运行时反射/动态卸载机制。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/Library/JassVM/`、`War3Frame/Library/Api/DzApi.cs` | 原生字符串/函数名缓冲区生命周期修复 |
| `Projects/Regression/` | 新增 2 条回归（261→263） |
| `Projects/test/` | 验证用探针扩展（另见 `extend-multiplayer-gameplay-probe`） |
| `FrameBuild/`、`War3Frame.Generator/`、`CSharpWar3Frame/` | 不受影响 |

## 验收标准

1. SDK 全量回归 Debug/Release 263/263。
2. 单客户端启动 ≥35 秒后 `A` 与 `1..5` 仍能触发原生按键回调并驱动探针动作。
3. 双客户端 LAN 可互收 `mpv` 动作消息，各动作（移动/施法/伤害/物品/UI）`MPV-RECV` 顺序与 `digest` 一致，两端 `MPV-STATE` 序列一致。
4. 两端垂直切片仍 `SLICE DONE PASS`。
5. `openspec validate fix-native-callback-lifetime --strict` 通过。

## 风险与回滚

- 持久化字符串/函数名缓冲区不释放：数量为事件回调名与同步前缀等注册项，数量有界；若需回收可后续增加销毁 API。回滚：还原 `JassVM.CreateJassFunction`、移除 `GetPersistentNativeString` 与 `DzApi` 包装。
