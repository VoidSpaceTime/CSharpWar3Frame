# 总结：add-hotkey-command-binding

## 结论

新增 `HotkeyHelper` 快捷键命令层：本地按键经 `UISyncBridge` 同步到全客户端在同步 tick 执行处理器；支持 `Shift/Control/Alt + 主键` 组合键、玩家本地自定义键位（默认键位与本地键位分离，同步消息只带 `commandId`）、改键冲突 `Reject/Swap`、恢复默认、键位快照导入导出，以及游戏内热键捕获（含 Esc 取消、捕获时暂停派发）。

## 改动

| 文件 | 改动 |
|---|---|
| `War3Frame/Src/Helpers/HotkeyHelper.cs`（新增） | `HotkeyModifiers`/`HotkeyKey`/`HotkeyCommandContext`/`HotkeyConflictPolicy`；`Register/Bind`、`Unregister/Unbind/Clear`、`Rebind`、`ResetKeymap/ResetAllKeymaps`、`TryGetKey/TryGetCommand`、`ExportKeymap/ImportKeymap`、`BeginCapture/CancelCapture`、`ResetModifiers`、`FormatKey`、`ResetForTests` |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增 `HOTKEY-command-binding` 与 `HOTKEY-customize-and-capture`（263→265） |
| `README.md` | 使用要点补充快捷键命令、组合键与游戏内改键说明 |

## 行为要点

- 本地 `UIInput` 按键只发 `UISyncBridge` 前缀 `hky` 的 `hotkey|player|commandId`；不直接写 ECS/原生。
- 所有客户端在 `UISyncResolveSystem` 同步 tick 查本地命令表执行 handler；handler 抛异常由 `UISyncBridge` 隔离，未知 `commandId` 忽略并输出一次诊断。
- 键位唯一按完整组合判断；同一主键可绑定不同修饰键组合；`Rebind` 冲突支持拒绝/互换；一个键只对应一个命令。
- 改键/键位表纯本地，不影响其他客户端与同步结果；`ImportKeymap` 忽略未知/非法条目并返回应用数。
- 捕获模式暂停普通过按键派发；非修饰键结束捕获并可携带当前修饰键；单独 Esc 取消；仅按修饰键不结束捕获。

## 验证

- SDK Debug 265/265；Release 265/265。
- `openspec validate add-hotkey-command-binding --strict` 与 `--all --strict` 通过。
- 真实双客户端 LAN 未执行（本次为可选验证；底层 `UIInput`/`UISyncBridge` 已有 JIT/AOT + LAN 验证）。

## 剩余风险

- handler 必须在所有客户端以相同 `commandId` 注册；缺失端会忽略并记录诊断。
- `Alt/Ctrl/Shift` 可能同时触发 War3 原生行为，默认键位需实测规避。
- 窗口失焦丢失 KeyUp/修饰键状态时可能残留按下态，可通过 `ResetModifiers` 或重新捕获恢复。
