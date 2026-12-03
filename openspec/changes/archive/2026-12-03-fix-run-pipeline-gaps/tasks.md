# 任务：fix-run-pipeline-gaps

> **范围收缩（2026-11-27 治理整改）**：本 change 只交付 B1。B2–B4 从未获批准、从未实施，已从 delta 移除，其原始条目移入文末「移出范围」段，不计入本 change 完成度。

## 0. 提案

- [x] 0.1 `openspec new change fix-run-pipeline-gaps`
- [x] 0.2 写 `proposal.md` / `design.md` / `tasks.md` / spec delta
- [x] 0.3 用户批准范围（2026-11-04：B1 已批准；B2–B4 未批准）
- [x] 0.4 2026-11-27 治理整改：delta 收缩至 B1，B2–B4 移出

## 1. 回归先行（先红）

- [x] 1.1 `build/real-callback-contract`：把 demo、test、Template 的真实 callback 放进夹具，以 Build 与 Release 模式经 `FakeRunner` 走 `Run`；断言成功，输出含 `boolean IsNative = false/true`、不含 `bool IsNative`、CRLF 保持不变
- [x] 1.2 在未修复代码上确认 1.1 失败（`template/Test writes legal boolean IsNative`）

## 2. 实施

- [x] 2.1 B1：三份 callback 与 `Run.cs` 正则、报错信息

## 3. 验证

- [x] 3.1 9 个 C# 项目 Debug/Release 0 error，警告不增（见 `summary.md`）
- [x] 3.2 Debug/Release 全量回归通过（见 `summary.md`：115/115）
- [x] 3.3 R2：视角 1 MSBuild/发布语义，视角 2 回归覆盖，各有证据与 verdict（见 `summary.md`）
- [x] 3.4 `openspec validate fix-run-pipeline-gaps --strict`；写 `summary.md`；清理临时目录

## 4. 客户端（阻塞归档）

- [x] 4.1 `run test -b` 与 `run test -r` 走完 Run 阶段，游戏内载荷启动（2026-12-03：两条 CLI 均退出 0，客户端启动，等价载荷在游戏内完成初始化与场景断言）
- [x] 4.2 用户确认后归档（2026-12-03）

## 移出范围（B2–B4，未批准、未实施）

> 以下条目不再属于本 change；变更意图保留在 `framework-design-decisions/backlog.md`，需要时另开 change 承接。

- 原 1.2 / 2.2 **B2**：`build/bridge-template-release-crt` 回归 + Release\|Win32 构建 BridgeToJIT、替换 Template 二进制（含 `runtimeconfig.json`/`deps.json` 对比）
- 原 1.3 / 2.3 **B3**：`build/we-sync-back-conflict` 回归 + `WE.cs` 写摘要标记、`SyncW3xFile.cs` 按 design §2 状态表处理
- 原 1.4 / 2.4 **B4**：`integration/platform-independent-properties` 回归 + `AllowUnsafeBlocks`/`IsAotCompatible` 移出条件块
- 原 2.5：`Projects/Regression/README.md` 的 `build`/`integration` 组说明中与 B2–B4 相关的部分
