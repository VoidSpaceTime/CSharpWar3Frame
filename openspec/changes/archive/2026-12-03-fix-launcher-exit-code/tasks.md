# 任务：fix-launcher-exit-code

## 0. 提案

- [x] 0.1 `openspec new change fix-launcher-exit-code`
- [x] 0.2 用户审核提案（2026-11-04 批准按进程核实方案）
  - 登记说明：0.2 在提案批准后长期未勾选，属登记遗漏而非缺少批准（`proposal.md` 元信息在 2026-11-04 即记为“实施中”）。2026-11-27 用户批准本治理整改规划，其中一项为“保留已实施范围并补记批准记录”，据此补勾。
  - 本补勾只覆盖 `tasks.md` §2 已实施范围，不构成对新增范围的预先批准。

## 1. 回归先行（先红）

- [x] 1.1 扩展 `build/config-and-bounded-multi`：非零退出（42704）+ 新 PID → 成功；非零退出 + 无新 PID → 失败且批次停止；退出码 0 + 无新 PID → 成功（兼容）
- [x] 1.2 在未修复代码上确认新增断言失败：`non-zero launcher exit accepted when a new client appears`

## 2. 实施

- [x] 2.1 `CommandManager`：新增可注入的 `ClientProcessIds` 与 `LaunchVerifyTimeout`
- [x] 2.2 `Run.cs`：启动成功判据改为“退出码 0 或出现新客户端进程”；非零退出码降为 Warning
- [x] 2.3 新增 `Execution/ClientProcessProbe.cs`：进程 ID 快照，异常返回不可核实

## 3. 验证

- [x] 3.1 `dotnet build FrameBuild/War3FrameBuild.csproj -c Debug` 与 `-c Release` 0 error
- [x] 3.2 回归 `build` 组全绿（Debug 9/9、Release 9/9），本次文件无新增警告
- [x] 3.3 真实 `run test`：日志无 Error，CLI 退出 0，客户端启动（2026-12-03 22:51 实测：YDWE 启动器返回 38528，被识别为「已由新客户端进程确认启动」，Warning 一条，CLI 退出 0，`war3.exe` 38528 存活且无崩溃事件）
- [x] 3.4 `openspec validate fix-launcher-exit-code --strict`
- [x] 3.5 端到端替身验证（临时目录，已清理）：伪装 `YDWEConfig` 拉起 `war3.exe` 后返回 42 → CLI 退出 0（0.44 s，Warning 含 42）；只返回 42 不拉起 → CLI 退出 1（10.4 s）

## 4. 归档

- [x] 4.1 `summary.md`（含 R2 两个视角证据）
- [x] 4.2 `openspec archive fix-launcher-exit-code --yes`
