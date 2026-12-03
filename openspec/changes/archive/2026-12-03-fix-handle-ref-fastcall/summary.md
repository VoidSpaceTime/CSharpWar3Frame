# 实施总结：fix-handle-ref-fastcall

- **等级 / 复盘强度**：`full` / `R3 Comprehensive`
- **授权**：2026-11-01 用户选定“运行时转换桩”方案并授权夜间自主推进；提案文本待次日审阅。未提交、未归档。

## 1. 改动

| 编号 | 内容 | 文件 |
|---|---|---|
| H1 | `FastcallThunk`：21 字节 x86 转换桩，stdcall 进入、ECX/EDX 放参数后 `jmp`；页 RW 写入后改 RX 并刷新指令缓存；非 x86 进程抛 `PlatformNotSupportedException` | `War3Frame/Library/JassVM/FastcallThunk.cs`（新增） |
| H2 | `SetHandleReference` 改经转换桩；新增 `War3.GetHandleReference(nint)` | `War3Frame/Library/JassVM/JassVM.cs` |
| H3 | `runtime/handle-ref-fastcall-x86`、`runtime/handle-ref-non-x86-rejected` | `Projects/Regression/HandleRefFastcallRegression.cs`（新增）、`Program.cs`、`README.md` |
| H4 | test 客户端启动时打印 `handle ref: N -> N+1 -> N` | `Projects/test/Program.cs` |

## 2. 验证

| 项 | 结果 |
|---|---|
| 先红 | 两个用例都失败：x86 与 64 位子进程均报 `TypeLoadException: Unsupported unmanaged calling convention`。首次构建因整个类标 `unsafe` 后含 `await` 报 CS4004，改为方法级 `unsafe` 后才得到有效的先红结果 |
| War3Frame Debug Rebuild | 0 error；CS8625 346、CS8601 12、CS8618 4（日志原始计数），与基线相同；`FastcallThunk.cs` 0 警告 |
| 全量回归 | Debug 114/114（18 秒）、Release 114/114（17 秒） |
| 隔离副本按 `Run.cs` 的 publish 参数发布 | test：EXIT 0，`project.dll` 9.0 MB，`14C machine (x86)`，导出 `DotNetRuntimeDebugHeader, main`；demo：EXIT 0，8.8 MB，x86，导出相同。两者 0 error，指向 War3Frame 的 IL 警告 0 条 |
| MASM 交叉核对 | `ml.exe` 汇编同样 6 条指令，`dumpbin /disasm` 的 21 字节与 `FastcallThunk.Code` 逐字节一致 |
| `openspec validate --strict` | valid |

### R3 五视角

| 视角 | 证据 | verdict |
|---|---|---|
| 1 目标与约束 | 不新增 War3 原生调用；新增的 kernel32 调用只在 `Library/JassVM` 互操作层；公共 API 只加 `War3.GetHandleReference`；系统、组件、order 与生成器输出不变 | 通过 |
| 2 技术质量（ABI） | x86 子进程 1000 轮 Add/Sub：ECX=handle、EDX=0/1、`[esp+4]`=handleContext、调用次数逐次相符且全部正常返回；MASM 字节一致；Game.dll 静态证据确认 fastcall 与 `ret 4`（design §1）；独立复核见下 | 有条件通过 |
| 3 安全 | 运行时核对转换桩页 AllocationProtect=`PAGE_READWRITE`、Protect=`PAGE_EXECUTE_READ`；字节固定、无外部输入、每进程一页；64 位进程在调用目标前抛 PNSE，目标调用 0 次；只有回归子进程里的伪目标页是 RWX（测试代码，不进框架） | 通过 |
| 4 QA | 先红后绿；Debug/Release 全量回归；test 与 demo 的 AOT 发布 | 通过 |
| 5 上下文 | 影响范围见 proposal §4；FrameBuild、CLI、BridgeToJIT、生成器无改动；`new` 新建项目引用仓库内 War3Frame，自动使用修复；README 补 x86 运行时前置条件 | 通过 |

### 独立技术复核（2026-11-01，只读）

结论：**有条件通过**。转换桩没有 P0/P1 问题。

- 转换桩 21 字节按字节手工解码与 design §2 一致：跳转时 ESP=E+12，目标 `ret 4` 后 ESP=E+20，满足 stdcall 16 字节；只改 EAX/ECX/EDX。
- Game.dll 1.27.0.52240 的 `6F2698B0` 与两个游戏自身调用点 `6F7EC95F`（EDX=1）、`6F7EDAE0`（EDX=0）都是 ECX=句柄、压 1 个参数、调用后不清栈，确认 `ret 4`；`+0x28A4`/`+0x28A0` 与 `JassVM.cs:189/195` 一致。
- CFG：原 design 的理由不准确（x86 coreclr.dll 与 dotnet.exe 带 CFG 编译），已改为“War3.exe 无 GUARD_CF（`0x8140`），且可执行页默认是合法目标”。结论不变。

| # | 级别 | 位置 | 问题 | 处理 |
|---|---|---|---|---|
| 1 | P2 | proposal §6 | 回滚说明漏了 3 个被修改文件；README 与另一变更共用；“原行为”本身不可用 | 已修正 proposal §6 |
| 2 | P2 | `test/Program.cs:79-83`、`UnitRemoveNativeSystem.cs:61-62` | 计数归零即解绑句柄；`0 -> 1 -> 0` 区分不出提前释放 | 验收已收紧为 N ≥ 1 且删除后对象消失（proposal §5.6） |
| 3 | P3 | `JassVM.cs:214、217、226` | `GetHandleReference` 上界差一（应为 `(uint)h >= (uint)size`）；下界排除了合法的 0x100000；没有判断 `RealJassVM == 0` | 待批准（代码改动，超出本变更已批准范围） |
| 4 | P3 | `HandleRefFastcallRegression.cs:25、41` | 宿主解析到 x86 时 non-x86 用例假通过 | 待批准 |
| 5 | P3 | `HandleRefFastcallRegression.cs:102-105` | 检查页保护时读 `Value` 会自己创建转换桩 | 待批准 |
| 6 | P3 | `HandleRefFastcallRegression.cs:23` | 只覆盖 Tier-0，未跑 `DOTNET_TieredCompilation=0` | 待批准 |
| 7 | P3 | design §3 | CFG 理由不准确 | 已修正 |
| 8 | P3 | spec delta、`JassVM.cs:337` | 新公共 API 未写入规约；注释缺“返回 0 的两种含义”与主线程限制 | 待批准 |
| 9 | P3 | `JassVM.cs:189-195` | 只判断 handleContext，不判断函数指针（游戏判断的是函数指针） | 待批准 |

## 3. 剩余风险与未执行项

- **客户端验证未执行（阻塞归档）**：`run test -b` 与 `run test -r` 应打印 `handle ref: N -> N+1 -> N`，N ≥ 1，且删除后单位与特效消失。目前被 `fix-run-pipeline-gaps` 的 B1 阻塞（`run test` 在 `Run.cs:84` 的 callback 校验处失败）。若为 `0 -> 0 -> 0`，说明 handleContext 为 0 或读不到句柄表；若为 `0 -> 1 -> 0`，判失败（见复核第 2 项）；若第一次 `HandleAdd` 崩溃，fastcall 与 `ret 4` 已有静态证据，更可能是 JassVM 或 handleContext 的读取路径不对，按 proposal §6 回滚排查。
- 只验证了 `Run.cs` 的 publish 步骤，没有跑完整地图打包（需要 WE / w3x2lni 配置）。
- 转换桩生成失败（`VirtualAlloc` / `VirtualProtect`）会被 `Lazy` 缓存，此后每次登记句柄都抛同一异常。
- 主 tick 异常隔离仍未处理（架构项）。

## 客户端验收（2026-12-03）

- JIT 与 AOT 均在游戏内打印 `handle ref: 1 -> 2 -> 1`，无异常。
- 未单独观测框架删除单位/特效的视觉消失。
