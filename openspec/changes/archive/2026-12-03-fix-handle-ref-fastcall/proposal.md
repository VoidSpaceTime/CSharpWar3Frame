# 提案：句柄引用计数的 fastcall 调用修复（fix-handle-ref-fastcall）

## 元信息

- **Change ID**：`fix-handle-ref-fastcall`
- **提案等级**：`full`
- **复盘强度**：`R3 Comprehensive`（运行时生成可执行机器码，按安全敏感处理）
- **状态**：`已实施，待审核`（2026-11-01 用户选定“运行时转换桩”方案并授权夜间自主推进、次日审阅；未提交、未归档）。2026-11-01 独立复核为“有条件通过”，用户批准把客户端验收收紧为 N ≥ 1（见 §5.6）
- **日期**：2026-11-01
- **目标一句话**：让 `HandleHelper.HandleAdd/HandleRemove` 在 JIT 与 NativeAOT 下都能调用 War3 句柄引用函数，并解除 Release（AOT）发布的最后一个阻塞。
- **真实 War3 客户端验证**：**阻塞**。本变更改变原生函数的调用方式，ABI 只能在客户端确认；验证通过前不归档。

## 1. Why

`War3Frame/Library/JassVM/JassVM.cs:193`（`SetHandleReference`）用 `delegate* unmanaged[Fastcall]` 调用 War3 句柄引用函数（`RealJassVM + 0x28A0`）。本机实测：

| 运行时 | 结果 |
|---|---|
| CoreCLR 10.0.12 x86 JIT（x86 探针） | 执行到该调用时抛 `TypeLoadException: Unsupported unmanaged calling convention`；同一探针中 `unmanaged[Thiscall]` 正常；`handleContext == 0` 的提前返回不触发异常 |
| NativeAOT 10.0.12（按 `Run.cs` 原样发布 test） | ILC 报 `Code generation failed for method '...JassVM.SetHandleReference(native int,bool)'`（`NotImplementedException: GetCookieForPInvokeCalliSig`），发布失败 |

`HandleHelper.HandleAdd/HandleRemove` 的 15 个调用点（单位/特效创建与销毁、UI 输入、同步 trigger、玩家事件桥、预置实体接管）都经过这里。游戏中 `handleContext` 非 0 时，JIT 路径每次登记句柄都会抛异常；主 tick 没有异常隔离，之后是中断本轮还是终止进程需要客户端确认。AOT 路径则无法产出 `project.dll`。

该行的调用约定改过两次：`0be0092` Fastcall → `7028109`（2026-03-29）Stdcall → `f640d75`（2026-04-19，“尝试修复JIT启动”）Fastcall。本提案沿用当前的 fastcall 假设（handle 在 ECX、sub 在 EDX、handleContext 在栈上、被调方 `ret 4`），由客户端验证确认。

## 2. What Changes

| 编号 | 改动 | 文件 |
|---|---|---|
| H1 | 新增 internal `FastcallThunk`：进程内生成 21 字节 x86 转换桩，以 stdcall 进入，把前两个参数放入 ECX/EDX 后跳转目标。页先 RW 写入，再改 RX 并刷新指令缓存；非 x86 进程抛 `PlatformNotSupportedException` | `War3Frame/Library/JassVM/FastcallThunk.cs`（新增） |
| H2 | `SetHandleReference` 改经 `FastcallThunk.Call`；新增 `War3.GetHandleReference(nint)` 静态入口，与现有 `AddHandleReference/SubHandleReference` 对称 | `War3Frame/Library/JassVM/JassVM.cs` |
| H3 | 回归：`runtime/handle-ref-fastcall-x86` 用 x86 dotnet 宿主启动子进程，经 `War3.JassVM` 公开入口调用伪 fastcall 目标 1000 轮，核对 ECX/EDX/栈参数、`handleContext == 0` 跳过与转换桩页保护；`runtime/handle-ref-non-x86-rejected` 核对 64 位进程在调用目标前抛 `PlatformNotSupportedException` | `Projects/Regression/HandleRefFastcallRegression.cs`（新增）、`Program.cs` |
| H4 | test 客户端启动时打印 `handle ref: N -> N+1 -> N`，作为客户端验证点 | `Projects/test/Program.cs` |

## 3. Non-Goals

- 其他 4 处 `unmanaged[Thiscall]` 不改（x86 JIT 实测正常，AOT 已能编译）。
- 主 tick 异常隔离、`UnitCreateNativeSystem` 异常时的请求重放：架构项，另议。
- 把 `integration/test-aot-restore-build` 升级为完整 AOT publish：需要回归机器装 MSVC x86 链接器与 Windows SDK，会改变回归前置条件，待用户决定。

## 4. Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | 受影响：`Library/JassVM` 新增 1 个 internal 类、改 1 个私有方法、增 1 个公共静态方法。新增的原生调用只有 kernel32 内存保护 API，仍在 Library 原生互操作层；不新增 War3 原生调用，不改系统、组件与 order |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/` | 无代码改动；Release（AOT）发布可以完成 |
| `CSharpWar3Frame/` | 不受影响 |
| `Projects/` | `Regression/` 新增 2 个用例，要求本机有 x86 .NET 运行时（War3 JIT 路径本就需要）；`test/` 增加客户端验证打印；`demo/` 不改 |
| `BridgeToJIT/` | 不受影响 |

## 5. 验收标准

1. H3 两个用例在修复前失败，修复后通过。
2. `dotnet build War3Frame/War3Frame.csproj -c Debug -t:Rebuild` 0 error，警告数不变。
3. Debug 与 Release 全量回归通过。
4. 隔离副本按 `Run.cs` 原样 AOT 发布 test 与 demo 均成功，`project.dll` 为 x86 并导出 `main`。
5. R3 五个视角各有证据与 verdict；`openspec validate fix-handle-ref-fastcall --strict` 通过。
6. **客户端**：`run test -b`（JIT）与 `run test -r`（AOT）控制台都打印 `handle ref: N -> N+1 -> N`，且 **N ≥ 1**，无异常、无崩溃；框架删除的单位与特效在游戏中确实消失。N = 0 判失败：游戏在计数减到 0 时会解绑句柄，`0 -> 1 -> 0` 区分不出“生效”与“提前释放”。未通过不归档。前置：`run test` 目前在 `Run.cs:84` 的 callback 校验处失败，需先完成 `fix-run-pipeline-gaps` 的 B1。

## 6. 风险与回滚

- **ABI**：Game.dll 1.27.0.52240 的静态证据已确认 fastcall 与 `ret 4`（design §1）。剩余风险在 JassVM / handleContext 的读取路径；客户端验证会直接暴露。
- **句柄提前释放**：计数减到 0 时游戏会清空表项的对象指针。框架在 `UnitRemoveNativeSystem:61-62`、`EffectNativeSystem:143-144` 先 `HandleRemove` 再 `RemoveUnit`/`DestroyEffect`；若存活对象的基线计数为 0，句柄会在销毁前被释放。§5.6 的 N ≥ 1 门禁用来排除这种情况。
- **可执行内存**：框架首次在运行时生成机器码。缓解：固定字节、无外部输入、每进程一页、RW→RX、无可写可执行页。
- **回滚**：按 hunk 回退，不要整文件 checkout。范围：`JassVM.cs` 的 `SetHandleReference` 与 `GetHandleReference` 两处；删除新增的 `FastcallThunk.cs`、`HandleRefFastcallRegression.cs`；回退 `Projects/Regression/Program.cs`、`Projects/test/Program.cs` 中本变更的 hunk，以及 `Projects/Regression/README.md` 中 `runtime` 组的句柄引用说明（该文件同时含已归档 `fix-build-publish-gaps` 的改动）。回滚后回到原行为：JIT 每次登记句柄抛 `TypeLoadException`，AOT 发布在 ILC 失败。这不是安全退路，只用于排查。
