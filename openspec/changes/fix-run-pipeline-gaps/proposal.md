# 提案：run/new 链路的 callback 契约、JIT 桥运行库、WE 回同步与平台属性（fix-run-pipeline-gaps）

## 元信息

- **Change ID**：`fix-run-pipeline-gaps`
- **提案等级**：`full`（构建/发布契约；影响 `FrameBuild/`、`Projects/`、`War3Frame/`、`FastMDX/` 四个区域）
- **复盘强度**：`R2 Targeted`
- **状态**：`实施中`（B1 已实施并验证；B2–B4 未批准、未实施，已于 2026-11-27 移出本 change）
- **日期**：2026-11-01
- **目标一句话**：让 `run test`、`run demo` 与 `new` 出的项目能走完 Run 阶段，JIT 桥在没装 VS C++ 的机器上能加载，WE 回同步不再静默覆盖项目侧改动。
- **真实 War3 客户端验证**：B1、B2 需要（callback 在游戏内加载载荷）；B3、B4 不需要。

## Why

2026-11-01 全面审查中，以下问题经复现或读代码确认，现有回归都没有覆盖：

| 编号 | 级别 | 问题 | 证据 |
|---|---|---|---|
| B1 | P0 | `Run.cs:84` 要求 callback 含 `bool IsNative = `。`Projects/test/w3x/map/callback:4` 写的是 `boolean IsNative`；`Projects/demo/w3x/map/callback` 没有这一行，而 `New.cs:29-37` 以 demo 为复制源。`run test`、`run demo` 和 `new` 出的项目都在 `ProcessCallback` 抛 `InvalidDataException`。`FrameBuild/Template/callback:4` 的 `bool` 能通过校验，但 Jass 只有 `boolean`，这一行在游戏内很可能编译失败（需客户端确认） | 用同一正则校验三份 callback：Template 通过，test、demo 失败。校验由 461cb6e（2026-09-12）引入。回归夹具 `BuildRegression.cs:270` 用的是合成的 callback，不读真实文件 |
| B2 | P1 | `FrameBuild/Template/BridgeToJIT.dll` 与 `BridgeToJIT/.build/Debug/BridgeToJIT.dll` 都导入 `VCRUNTIME140D.dll`、`ucrtbased.dll`（调试版 CRT，不可再发行）。`Run.cs:117-119` 只找 `.build\Debug`，找不到就用 Template。没装 VS C++ 的机器上 `LoadLibraryA` 返回 0，callback 直接 `return`，游戏内没有提示 | dumpbin：Release\|Win32 构建导入 `VCRUNTIME140.dll`、`api-ms-win-crt-runtime-l1-1-0.dll` |
| B3 | P1 | `WE()` 只写一个空的 `.we` 标记。下次 `run`/`we` 时，`SyncW3xFile.cs:11-16` 无条件把 `.temp` 快照经 `SyncDirectory`（`DirectoryExtensions.cs:24` 删除目标侧多余文件）镜像回 `Projects/X/w3x`。WE 外的改动（手改 ini、`git pull`）被旧内容覆盖或删除，没有备份；WE 没保存时也照样回写 | 读代码确认。本机当前没有待回同步的 `.we` |
| B4 | P2 | `FastMDX.csproj` 的 `AllowUnsafeBlocks` 与 `War3Frame.csproj:11-17` 的 `IsAotCompatible` 只写在 `'…\|AnyCPU'` 条件块里。`-p:Platform=x86` 时 FastMDX 报 CS0227，War3Frame 的 `IsAotCompatible` 与 `EnableAotAnalyzer` 变成空值（AOT 分析器静默关闭）。slnx 声明了 x86/x64 平台 | 隔离副本实测 CS0227；`-getProperty` 求值：AnyCPU 为 `True`，x86 为空 |

B1 还阻塞了 `fix-handle-ref-fastcall` 的客户端验证（`run test -b`/`-r`）。

## What Changes

> **范围收缩（2026-11-27 治理整改）**：本 change 的 delta 只保留已实施的 B1。B2–B4 从未获批准、从未实施，已从 `specs/reliable-build/spec.md` 移除，改记入 `framework-design-decisions/backlog.md`，需要时另开 change。保留在下表的 B2–B4 行仅作历史记录，不构成本 change 的交付范围。

| 编号 | 改动 | 状态 |
|---|---|---|
| B1 | 三份 callback 统一为 `boolean IsNative = false`；demo 的 `ExportFileFromMpq(GetStringAddress("war3map.dll"), …)` 改为与 Template 相同的 `ExportFileFromMpq(GetStringAddress(ModuleName), …) and IsNative`。`Run.cs` 的三个正则只匹配到行尾、不吞 `\r`；`IsNative` 识别 `bool`/`boolean`，一律写出 `boolean`；校验失败时报出缺失的具体声明与期望写法 | **已实施**，文件：`FrameBuild/CommandManager/Run.cs`、`FrameBuild/Template/callback`、`Projects/demo/w3x/map/callback`、`Projects/test/w3x/map/callback` |
| B2 | 以 Release\|Win32 重新构建 BridgeToJIT，替换 Template 中的 `BridgeToJIT.dll`；`runtimeconfig.json`/`deps.json` 与 Release 产物不一致时一并替换。`Run.cs` 的查找顺序不变（本机 `.build\Debug` 优先，便于调试 C++ 桥） | 未批准、未实施，移出本 change |
| B3 | `.we` 标记改为记录打包地图与项目 `w3x/` 的 SHA256 摘要。回同步时：地图未变则只消费标记，不解包也不回写；地图已变且项目侧也变了，先把项目 `w3x/` 复制到 `.temp/<project>.backup-<时间戳>/` 再回写，并在日志给出路径；旧格式（空文件）标记按“项目侧已变”处理。设计见 design.md §2 | 未批准、未实施，移出本 change |
| B4 | `AllowUnsafeBlocks`（FastMDX）与 `IsAotCompatible`（War3Frame）移入无条件 `PropertyGroup`。FastMDX 的 `PlatformTarget`、`OutputPath` 不动 | 未批准、未实施，移出本 change |

## Non-Goals

- 不让 `Run.cs` 优先使用 `.build\Release`：本机过期的 Release 产物会静默覆盖正在调试的 Debug 桥。
- 启动器 30 秒超时与杀进程树、`-p:` 值中的 `;` 转义、`-b` 帮助文字、Ctrl+C 残留：子代理报告、未复核，记录在 `framework-design-decisions/backlog.md`。
- 不迁移仓库外已有用户项目的 callback；B1 的报错会指出缺失声明与期望写法。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 只改 csproj 一个属性的条件；源码不变 |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/` | 受影响：`Run.cs`、`WE.cs`、`SyncW3xFile.cs`、Template 的 callback 与 BridgeToJIT 二进制 |
| `CSharpWar3Frame/` | 无代码改动；`run`/`we`/`new` 行为按上表变化 |
| `Projects/` | demo、test 的 callback；`Regression/` 新增 4 个用例；README 的 `build`/`integration` 组说明 |
| `BridgeToJIT/`、`FastMDX/` | BridgeToJIT 源码不变，只重新构建；FastMDX 改 csproj |

## 验收标准

> 仅针对 B1。B2–B4 的验收标准随其移出本 change 一并失效，保留在历史记录中供后续 change 引用。

1. 先红：新增的 4 个回归在未修复代码上失败，失败原因与缺陷一致（见 tasks.md §1）。
2. 9 个 C# 项目 Debug/Release 0 error，警告不增；Debug/Release 全量回归通过。
3. Template 的 `BridgeToJIT.dll` 导入表不含 `VCRUNTIME140D.dll`、`ucrtbased.dll`。（B2，已移出）
4. `-p:Platform=x86` 构建 FastMDX 与 War3Frame 0 error，War3Frame `IsAotCompatible` 在 AnyCPU/x86/x64 下都为 `True`。（B4，已移出）
5. 客户端：`run test -b` 与 `run test -r` 走完 Run 阶段，游戏内 callback 加载载荷（控制台出现 `War3 test client started`）。与 `fix-handle-ref-fastcall` 4.1/4.2 一起执行。
6. `openspec validate fix-run-pipeline-gaps --strict` 通过。

## 风险与回滚

- B1 把 Template 的 `bool` 改成 `boolean`：Jass 只有 `boolean`，这只会让原先不合法的声明变合法；游戏内表现由验收 5 确认。
- B2 是二进制替换，回滚用 `git checkout` 恢复旧 DLL。
- B3 的备份目录不自动清理，长期使用会累积；日志给出路径，由用户删除。
- B4 只把 AnyCPU 下已生效的属性推广到其他平台，AnyCPU 构建结果不变。
- 四项相互独立，按文件回滚。
