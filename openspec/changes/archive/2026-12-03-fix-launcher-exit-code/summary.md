# 总结：fix-launcher-exit-code

## 结论

启动器退出码不再作为唯一判据：`YDWEConfig -launchwar3` 成功拉起客户端后仍可能返回非零（实测 38528、39100、13608 均为 PID 或环境相关码），现以「出现新客户端进程」确认启动成功，非零退出降为 Warning。

## 改动

| 文件 | 改动 |
|---|---|
| `FrameBuild/CommandManager/CommandManager.cs` | 新增可注入的 `ClientProcessIds` 与 `LaunchVerifyTimeout` |
| `FrameBuild/CommandManager/Run.cs` | 启动成功判据改为「退出码 0 或出现新客户端进程」 |
| `FrameBuild/Execution/ClientProcessProbe.cs` | 进程 ID 快照，异常返回不可核实 |

## 验证

- `build` 组 Debug/Release 全绿，含「非零退出 + 新 PID → 成功」「非零退出 + 无新 PID → 失败」用例。
- 2026-12-03 真实 `run test -b`：启动器退出码 38528，CLI 退出 0，客户端 38528 启动并存活，日志仅一条 Warning。
- 端到端替身：伪 YDWEConfig 返回 42 并拉起 war3 → CLI 退出 0；只返回 42 不拉起 → CLI 退出 1。

## 剩余风险

- 「无法核验进程」时按已发起处理，属于保守放行；若启动器静默失败，CLI 不会报错。
- 多开时每次启动都做一次进程快照，进程数很多时略有开销。
