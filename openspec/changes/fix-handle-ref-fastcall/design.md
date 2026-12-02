# 设计：fix-handle-ref-fastcall

## 1. 调用约定

War3 句柄引用函数为 fastcall：`void f(handle /*ECX*/, sub /*EDX*/, handleContext /*栈*/)`，被调方 `ret 4`。

静态证据（Game.dll 1.27.0.52240，基址 0x6F000000，2026-11-01 只读字节核对）：

| 地址 | 字节 | 说明 |
|---|---|---|
| `6F2698B0` | `55 8B EC 8B 45 08 8B 00 83 EA 00 74 0E 4A 75 16` | `push ebp / mov ebp,esp / mov eax,[ebp+8] / mov eax,[eax] / sub edx,0 / je / dec edx / jne`：栈参数是 handleContext，EDX 选择分支 |
| `6F7EC95F` | `FF B0 A4 28 00 00 8B 49 20 BA 01 00 00 00 FF D6 5E 5D C2 04 00` | 游戏自身调用点：压 `[eax+28A4h]`、ECX=句柄、EDX=1、`call esi`，调用后不清栈 |
| `6F7EDAE0` 起 | `FF B0 A4 28 00 00 8B 4D 0C 33 D2 FF D6 5E 5D` | 第二个调用点：同样压 1 个参数、EDX=0、调用后不清栈 |

两个调用点都只压 1 个参数且调用后直接 `pop esi`，说明被调方 `ret 4`。`+0x28A4` 与 `+0x28A0` 和 `JassVM.cs:189/195` 读取的偏移一致。EDX 取 0/1 哪个是加、哪个是减，由客户端打印 `N -> N+1 -> N` 确认。

托管侧以 stdcall 调用转换桩：`nint Call(target, ecx, edx, stackArg)`，4 个参数共 16 字节由被调方清理。x86 JIT 与 NativeAOT 都支持 `unmanaged[Stdcall]` calli（AOT 探针已验证同形签名可编译）。

## 2. 转换桩（21 字节）

入口栈（E 为入口 ESP）：

| 地址 | 内容 |
|---|---|
| E | 返回地址 R |
| E+4 | target |
| E+8 | ecx 参数 |
| E+12 | edx 参数 |
| E+16 | 栈参数 |

| 偏移 | 字节 | 指令 | 说明 |
|---|---|---|---|
| 0 | `8B 44 24 04` | `mov eax, [esp+4]` | 目标地址 |
| 4 | `8B 4C 24 08` | `mov ecx, [esp+8]` | |
| 8 | `8B 54 24 0C` | `mov edx, [esp+12]` | |
| 12 | `8F 44 24 08` | `pop dword [esp+8]` | POP 先把 ESP 加 4 再计算地址，R 写入 E+12 |
| 16 | `83 C4 08` | `add esp, 8` | ESP = E+12 |
| 19 | `FF E0` | `jmp eax` | |

跳转时 `[esp] = R`、`[esp+4] = 栈参数`，ECX/EDX 已就位。目标 `ret 4` 后 ESP = E+20，恰好是调用方压参前的值（stdcall 16 字节）。只使用 EAX/ECX/EDX（调用方保存寄存器），EAX 透传目标返回值。

## 3. 内存

每个进程首次调用时生成一次（`Lazy<nint>`，线程安全）：`VirtualAlloc(RW)` → 写入 → `VirtualProtect(RX)` → `FlushInstructionCache`，进程结束前不释放。改保护失败时释放页并抛 `Win32Exception`。非 x86 进程抛 `PlatformNotSupportedException`，不分配内存。DEP 下 RX 页可执行（War3.exe 为 NX_COMPAT）。CFG 不拦截转换桩：War3.exe 的 DllCharacteristics 为 `0x8140`，没有 GUARD_CF，进程不强制 CFG；仓库与 `Run.cs` 都没有设置 `ControlFlowGuard`，AOT 产物不带 `/guard:cf`；即使启用 CFG，`VirtualAlloc`/`VirtualProtect` 得到的可执行页默认也是合法调用目标；`jmp eax` 是手写机器码，不经 CFG 检查。x86 的 coreclr.dll 与 dotnet.exe 本身带 CFG 编译，所以不能用“运行时默认不启用 CFG”作理由。

## 4. 回归如何证明栈正确

伪目标记录 ECX、EDX、`[esp+4]` 与调用次数，并以 `ret 4` 返回。

- `[esp+4]` 等于 handleContext，说明跳转时 ESP 是 E+12：若为 E+8，`[esp+4]` 是 R；若为 E+16，`[esp+4]` 是调用方栈帧内容。
- 1000 轮都能正常返回，说明 `[esp]` 是 R；ESP 偏移时 `ret` 会跳到参数值并崩溃。
- `ret 4` 后的 ESP 由跳转时的 ESP 唯一决定，因此上面两点同时成立即栈平衡。

转换桩是 x86 机器码，只能在 32 位进程执行，所以回归用 x86 dotnet 宿主启动子进程；64 位回归宿主另验证拒绝执行。

## 5. 备选方案

| 方案 | 不选的原因 |
|---|---|
| 原生 C 垫片（AOT 静态链接 + JIT 由 BridgeToJIT 导出） | 构建路径分成两条，FrameBuild 要编译 C 代码 |
| 改回 Stdcall 或改 Thiscall | 参数位置与 fastcall 假设不同，属于猜测；历史上已来回改过 |
| 直接写句柄表 | 绕过游戏自身的引用计数逻辑 |
