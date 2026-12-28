# 总结：fix-native-callback-lifetime

## 结论

修复 KKWE 下原生输入事件（键盘/鼠标/滚轮/移动/窗口缩放）与具名 JASS 回调约 20 秒后全部失效的问题。根因是 `JassVM.CreateJassFunction` 把托管临时字节数组的指针交给原生 `CreateFunction`，原生保存该指针，.NET GC 回收后具名函数无法再按名字解析。修复后具名函数名使用按名缓存的非托管持久缓冲区；同时将 `DzTriggerRegister*Event` / `DzTriggerRegisterSyncData` 保存的字符串参数改为持久原生字符串对象。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Library/JassVM/JassVM.cs` | `CreateJassFunction` 使用 `PersistentFunctionNameAddresses` 缓存 `Marshal.StringToCoTaskMemUTF8(name)` 结果；不再传 `fixed` 托管数组指针 |
| `War3Frame/Library/JassVM/Native.cs` | 新增 `War3.GetPersistentNativeString`（按内容缓存、不释放的伪造原生字符串对象） |
| `War3Frame/Library/Api/DzApi.cs` | `DzTriggerRegisterKeyEvent` / `MouseEvent` / `MouseMoveEvent` / `MouseWheelEvent` / `WindowResizeEvent` / `SyncData` 字符串参数改传持久原生字符串 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 `JASS-named-function-name-buffer-persistent`、`NATIVE-persistent-string-registration`（总数 261→263） |

## 诊断证据

- 每 5 秒注册新 A 键触发器并记录具名回调年龄：`ExecuteFunc` 在年龄 15 秒可执行，年龄 20/25 秒不执行；`INPUT-DIAG` 显示触发器仍 `enabled=True ref=2`、命名 HashId 仍存在，排除触发器句柄回收。
- 修复前日志：`DIAG-EXEC __cs_10 age=20.02` 无回调输出；修复后：`DIAG-EXEC __cs_10 age=20.02`、`age=25.03` 均输出 `TIMED-KEY-CB`。
- 期间验证过 UI/窗口焦点/聊天框/控制台窗口/延迟布局并非主因；相关临时诊断与布局改动已全部撤销。

## 验证

- SDK：Debug/Release 全量 263/263（含新增 2 条）
- 单客户端（pid 25348，等待 35 秒后操作）：`A`、`1..5` 全部触发，移动/施法/伤害/物品/UI 状态正确变化，`SLICE DONE PASS`
- 双客户端 LAN（pid 38248 / 51140）：36 条 `MPV-RECV` 两端顺序与 digest 一致（末尾 `n=36 digest=3971f4c4`），59 条 `MPV-STATE` 逐行一致，两端 `SLICE DONE PASS`
- `openspec validate fix-native-callback-lifetime --strict`、`--all --strict` 通过

## 剩余风险

- 持久函数名/字符串缓冲区按内容缓存且不释放；数量受事件回调名与同步前缀数量限制，正常地图有界。
- `War3.GetPersistentNativeString` 目前只覆盖会保存字符串的原生注册接口；后续新增会保存字符串指针的原生 API 必须使用它（或等价持久缓冲）。
- 回归为源码/缓存行为断言，无法在 SDK 环境直接验证原生函数名在 .NET GC 后的存活；真实客户端证据已记录。
