# 提案：启动器退出码不作为客户端启动判据（fix-launcher-exit-code）

## 元信息

- **Change ID**：`fix-launcher-exit-code`
- **提案等级**：`light`
- **复盘强度**：`R2 Targeted`（构建/启动契约）
- **状态**：`实施中`（代码与回归已完成，待真实客户端验证）
- **日期**：2026-11-04
- **批准记录**：2026-11-04 批准按进程核实方案；2026-11-27 用户要求“按规划执行”，对已实施范围（`tasks.md` §2）追溯批准。原 `tasks.md` 0.2 未及时勾选属登记遗漏，非越权实施。
- **真实 War3 客户端验证**：需要（一次 `run test` 确认日志无 Error、CLI 退出 0、客户端正常启动）

## Why

2026-11-04 `run test` 的实际日志：

> `D:/Games/kkwe\bin\YDWEConfig.exe 失败，exit=42704`

此时 publish、w2l 打包、地图替换都已完成，客户端也确实启动，但 `LaunchAdditionalAsync` 返回 false，`Run` 随之返回 false，CLI 退出 1。

根因：`FrameBuild/Execution/ProcessResult.Success` 只认 `ExitCode == 0`，而 `YDWEConfig.exe -launchwar3` 的退出码不是“游戏是否启动”的契约。可查的公开调用方都忽略这个退出码：

| 项目 | 调用方式 |
|---|---|
| h-lua | `exec.Command(YDWE+"/bin/YDWEconfig.exe", "-launchwar3", ...)`，`_ = cmd.Run()` |
| singluar | 同上，忽略结果 |
| xlik-jade | `_, _ = cmd.Output()` |
| warcraft-vscode | 只负责拼参数，不检查退出码 |

本机 KKWE `YDWEConfig.exe`（2.0.11.2580）在成功拉起客户端后返回 `42704`，与游戏状态无关。

## What Changes

1. `LaunchAdditionalAsync` 的成功判据改为：启动器退出码为 0，**或** 启动后观察到新的客户端进程；两者都不满足才失败并停止批次。
2. 新增 `FrameBuild/Execution/ClientProcessProbe.cs`：按可执行文件名取进程 ID 快照；不读取命令行、模块路径等需要额外权限的信息。
3. `CommandManager` 增加可注入的 `ClientProcessIds` 与 `LaunchVerifyTimeout`（默认 10 s），回归可确定性验证；探针异常时按“无法核实”处理，只告警不失败，避免再次出现同类误报。
4. 启动器非零退出码从 Error 降为 Warning，保留代码与 stderr；真正的启动失败仍输出 Error。

## Non-Goals

- 不改变 `ProcessRunner` 对普通工具（`dotnet`、`w2l`）的 `ExitCode == 0` 语义。
- 不用 WMI/命令行校验地图是否真的加载；这属于客户端功能验证。
- 不处理 `framework-design-decisions/backlog.md` 中“启动器 30 s 超时杀进程树”的 P2 项。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 不受影响：不触碰运行时 ECS/Native 层 |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/` | 受影响：`CommandManager/Run.cs` 启动段、新增 `Execution/ClientProcessProbe.cs`；`ProcessRunner` 不改 |
| `CSharpWar3Frame/` | 无代码改动；`run`/`multi` 的退出码语义按 spec 修正 |
| `Projects/` | `Regression/BuildRegression.cs` 的 `config-and-bounded-multi` 扩展 |

## 验收标准

1. 新增回归先红：退出码 42704 且没有新进程 → 失败；42704 且出现新进程 → 成功；退出码 0 且无新进程 → 仍成功（兼容旧行为）。
2. `build` 回归全绿；FrameBuild / Regression Debug 与 Release 0 error，警告不增。
3. 真实 `run test`：不再出现 `YDWEConfig.exe 失败，exit=42704` 的 Error，CLI 退出 0，客户端正常启动。
4. `openspec validate fix-launcher-exit-code --strict` 通过。

## 风险与回滚

- 进程名按 `Config.War3/war3.exe` 推导；若改用其他客户端名，探针可能看不到新进程。由于退出码 0 仍算成功，且探针异常只告警不失败，不会重新引入阻塞。
- 多开时每轮要求出现一个新进程；若启动器复用已有客户端（非 `-launchwar3` 语义）可能误判失败。KKWE 的 `-launchwar3` 是新建进程，现有 `multi` 行为不变。
- 回滚：只改 `Run.cs` 并新增 `ClientProcessProbe.cs`，按文件回滚即可。
