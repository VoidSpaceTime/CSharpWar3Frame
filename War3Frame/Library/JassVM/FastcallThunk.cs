using System.ComponentModel;
using System.Runtime.InteropServices;

namespace War3Frame;

/// <summary>
/// stdcall→fastcall 转换桩。.NET 10 x86 JIT（TypeLoadException）与 NativeAOT（ILC 报 GetCookieForPInvokeCalliSig）
/// 都不支持 <c>delegate* unmanaged[Fastcall]</c>，因此在进程内生成一段 x86 机器码：以 stdcall 进入，
/// 把前两个参数放入 ECX/EDX 后跳转目标，剩余栈参数由目标 fastcall 自行清理。只用于 32 位 War3 宿主。
/// </summary>
internal static partial class FastcallThunk
{
    // 入口栈：[esp]=返回地址 R, [esp+4]=target, [esp+8]=ecx, [esp+12]=edx, [esp+16]=栈参数。
    private static readonly byte[] Code =
    [
        0x8B, 0x44, 0x24, 0x04, // mov eax, [esp+4]
        0x8B, 0x4C, 0x24, 0x08, // mov ecx, [esp+8]
        0x8B, 0x54, 0x24, 0x0C, // mov edx, [esp+12]
        0x8F, 0x44, 0x24, 0x08, // pop dword [esp+8]：POP 先加 ESP 再算地址，R 写到原 [esp+12]
        0x83, 0xC4, 0x08,       // add esp, 8：此时 [esp]=R, [esp+4]=栈参数
        0xFF, 0xE0,             // jmp eax：目标 ret 4 后回到 R，ESP 与调用方压参前一致（stdcall 16 字节）
    ];

    private const uint MemCommitReserve = 0x3000, MemRelease = 0x8000, PageReadWrite = 0x04, PageExecuteRead = 0x20;

    // 每进程生成一次、不释放。字段名被回归用于核对页保护，改名需同步。
    private static readonly Lazy<nint> Stub = new(Create);

    /// <summary>以 fastcall 调用 target：ecx/edx 走寄存器，stackArg 为唯一栈参数（被调方清理），返回 EAX。</summary>
    internal static unsafe nint Call(nint target, nint ecx, nint edx, nint stackArg)
        => ((delegate* unmanaged[Stdcall]<nint, nint, nint, nint, nint>)Stub.Value)(target, ecx, edx, stackArg);

    /// <summary>分配 RW 页写入机器码，再改为 RX 并刷新指令缓存；任何时刻不存在可写且可执行的页。</summary>
    private static nint Create()
    {
        if (RuntimeInformation.ProcessArchitecture != Architecture.X86)
            throw new PlatformNotSupportedException("FastcallThunk 只能在 32 位 x86 进程中执行。");
        var page = VirtualAlloc(0, (nuint)Code.Length, MemCommitReserve, PageReadWrite);
        if (page == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
        Marshal.Copy(Code, 0, page, Code.Length);
        if (!VirtualProtect(page, (nuint)Code.Length, PageExecuteRead, out _))
        {
            var error = Marshal.GetLastPInvokeError();
            VirtualFree(page, 0, MemRelease);
            throw new Win32Exception(error);
        }
        FlushInstructionCache(-1, page, (nuint)Code.Length);
        return page;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint VirtualAlloc(nint address, nuint size, uint type, uint protect);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualProtect(nint address, nuint size, uint protect, out uint oldProtect);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool VirtualFree(nint address, nuint size, uint type);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FlushInstructionCache(nint process, nint address, nuint size);
}
