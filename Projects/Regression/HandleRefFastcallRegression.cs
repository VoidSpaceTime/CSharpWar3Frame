using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using War3FrameBuild.Execution;

namespace War3Frame.Regression;

/// <summary>
/// 句柄引用计数的 fastcall 调用回归（fix-handle-ref-fastcall）。转换桩是 x86 机器码，只能在 32 位进程执行：
/// 用 x86 dotnet 宿主启动本程序集子进程，校验 ECX/EDX/栈参数与转换桩页保护；非 x86 进程必须拒绝执行。
/// </summary>
internal static partial class HandleRefFastcallRegression
{
    private const string ChildPass = "HANDLE-REF-OK";
    private const uint MemCommitReserve = 0x3000, PageReadWrite = 0x04, PageExecuteRead = 0x20, PageExecuteReadWrite = 0x40;
    private static int _noOpCalls;

    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("runtime", "handle-ref-fastcall-x86", X86));
        tests.Add(new("runtime", "handle-ref-fastcall-x86-notiered", X86NoTiering));
        tests.Add(new("runtime", "handle-ref-non-x86-rejected", NonX86));
    }

    private static Task X86() => RunChild(X86Dotnet(), " X86");

    private static Task X86NoTiering() => RunChild(X86Dotnet(), " X86",
        new Dictionary<string, string> { ["DOTNET_TieredCompilation"] = "0" }, "tiered=0");

    private static Task NonX86() => RunChild(BuildRegression.Dotnet, "");

    /// <summary>定位 x86 dotnet 宿主；War3 的 JIT 路径同样依赖 x86 运行时。</summary>
    private static string X86Dotnet()
    {
        var root = Environment.GetEnvironmentVariable("DOTNET_ROOT(x86)");
        if (string.IsNullOrEmpty(root)) root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "dotnet");
        var host = Path.Combine(root, "dotnet.exe");
        Check.That(File.Exists(host), "x86 .NET runtime is required: " + host);
        return host;
    }

    private static async Task RunChild(string dotnet, string expectedSuffix,
        IReadOnlyDictionary<string, string>? environment = null, string? expectedText = null)
    {
        var self = typeof(HandleRefFastcallRegression).Assembly.Location;
        var result = await new ProcessRunner().RunAsync(new ProcessRequest(
            dotnet, [self, "--child", "handle-ref"], Timeout: TimeSpan.FromMinutes(2), Environment: environment));
        Check.That(result.ExitCode == 0 && result.Output.Contains(ChildPass + expectedSuffix),
            $"handle-ref child exit={result.ExitCode}: {result.Output}{result.Error}");
        if (expectedText != null)
            Check.That(result.Output.Contains(expectedText), $"handle-ref child output missing {expectedText}: {result.Output}");
    }

    /// <summary>子进程入口：x86 走真实调用路径校验 ABI，其他架构校验拒绝执行。</summary>
    internal static int Child()
    {
        try
        {
            if (RuntimeInformation.ProcessArchitecture == Architecture.X86) VerifyX86();
            else VerifyRejected();
            var tiered = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") ?? "default";
            Console.WriteLine($"{ChildPass} {RuntimeInformation.ProcessArchitecture} tiered={tiered}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.WriteLine("HANDLE-REF-FAIL " + exception);
            return 1;
        }
    }

    /// <summary>经 War3.JassVM 公开入口调用伪 fastcall 目标，逐次核对寄存器、栈参数与调用次数。</summary>
    private static unsafe void VerifyX86()
    {
        var record = (int*)NativeMemory.AllocZeroed(16);
        var code = VirtualAlloc(0, 4096, MemCommitReserve, PageExecuteReadWrite);
        Check.That(code != 0, "allocate fake target");
        var at = (int)record;
        // 伪 fastcall 目标：记录 ECX、EDX、[esp+4] 与调用次数；ret 4 弹出唯一栈参数，与 War3 句柄引用函数的约定一致。
        byte[] target =
        [
            0x89, 0x0D, .. BitConverter.GetBytes(at),      // mov [record+0], ecx
            0x89, 0x15, .. BitConverter.GetBytes(at + 4),  // mov [record+4], edx
            0x8B, 0x44, 0x24, 0x04,                        // mov eax, [esp+4]
            0xA3, .. BitConverter.GetBytes(at + 8),        // mov [record+8], eax
            0xFF, 0x05, .. BitConverter.GetBytes(at + 12), // inc dword [record+12]
            0xC2, 0x04, 0x00,                              // ret 4
        ];
        Marshal.Copy(target, 0, code, target.Length);

        // 伪 JassVM：+0x28A0 为句柄引用函数指针，+0x28A4 为 handleContext。
        var vm = (byte*)NativeMemory.AllocZeroed(0x2900);
        *(nint*)(vm + 0x28A0) = code;
        var jass = new War3.JassVM((nint)vm);
        jass.AddHandleReference(0x100001);
        Check.That(record[3] == 0, "handleContext 0 skips the native call");

        const int context = 0x5A5A1234;
        *(nint*)(vm + 0x28A0) = 0;
        *(nint*)(vm + 0x28A4) = context;
        jass.AddHandleReference(0x100001);
        Check.That(record[3] == 0, "target 0 skips the native call");

        *(nint*)(vm + 0x28A0) = code;
        for (var i = 1; i <= 1000; i++)
        {
            var handle = 0x100000 + i;
            jass.AddHandleReference(handle);
            Check.That(record[0] == handle && record[1] == 0 && record[2] == context && record[3] == i * 2 - 1,
                $"add #{i}: ecx=0x{record[0]:X} edx={record[1]} stack=0x{record[2]:X} calls={record[3]}");
            jass.SubHandleReference(handle);
            Check.That(record[0] == handle && record[1] == 1 && record[2] == context && record[3] == i * 2,
                $"sub #{i}: ecx=0x{record[0]:X} edx={record[1]} stack=0x{record[2]:X} calls={record[3]}");
        }

        // 转换桩页：分配时为 RW，写入后改为 RX；任何时刻都不可写且可执行。
        var stub = (Lazy<nint>)typeof(War3).Assembly.GetType("War3Frame.FastcallThunk", throwOnError: true)!
            .GetField("Stub", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        uint* info = stackalloc uint[7]; // x86 MEMORY_BASIC_INFORMATION：[2] AllocationProtect，[5] Protect
        Check.That(VirtualQuery(stub.Value, (nint)info, 28) != 0, "query thunk page");
        Check.That(info[2] == PageReadWrite && info[5] == PageExecuteRead,
            $"thunk page allocate=0x{info[2]:X} protect=0x{info[5]:X}");

        VerifyHandleReferenceBounds(jass, vm);
    }

    /// <summary>验证 GetHandleReference 的索引 0、上界、负/零句柄与空 VM 保护。</summary>
    private static unsafe void VerifyHandleReferenceBounds(War3.JassVM jass, byte* vm)
    {
        var ctx = (byte*)NativeMemory.AllocZeroed(16);
        var arr = (byte*)NativeMemory.AllocZeroed(0x200);
        var objects = (byte*)NativeMemory.AllocZeroed(64);
        try
        {
            *(nint*)ctx = (nint)arr;
            *(int*)(arr + 0x198) = 3;
            *(nint*)(arr + 0x19C) = (nint)objects;
            *(uint*)(objects + 0) = 7;
            *(uint*)(objects + 12) = 8;
            *(uint*)(objects + 24) = 9;
            *(nint*)(vm + 0x28A4) = (nint)ctx;

            Check.That(jass.GetHandleReference(0x100000) == 7, "index 0 is valid");
            Check.That(jass.GetHandleReference(0x100001) == 8, "index 1 resolves");
            Check.That(jass.GetHandleReference(0x100002) == 9, "index 2 resolves");
            Check.That(jass.GetHandleReference(0x100003) == 0, "index equal to size is rejected");
            Check.That(jass.GetHandleReference(0x0FFFFF) == 0, "handle below base is rejected");
            Check.That(jass.GetHandleReference(0) == 0, "null handle is rejected");
            Check.That(new War3.JassVM(0).GetHandleReference(0x100000) == 0, "empty VM returns 0");
        }
        finally
        {
            NativeMemory.Free(ctx);
            NativeMemory.Free(arr);
            NativeMemory.Free(objects);
        }
    }

    /// <summary>非 x86 进程：x86 机器码不能执行，必须在调用目标之前抛出 PlatformNotSupportedException。</summary>
    private static unsafe void VerifyRejected()
    {
        var vm = (byte*)NativeMemory.AllocZeroed(0x2900);
        // 64 位下两个字段的 8 字节读取会重叠：先写 handleContext 的高位使其非 0，再写完整的目标指针。
        *(long*)(vm + 0x28A4) = 1L << 32;
        *(nint*)(vm + 0x28A0) = (nint)(delegate* unmanaged<nint, int, nint, void>)&NoOpTarget;
        try
        {
            new War3.JassVM((nint)vm).AddHandleReference(0x100001);
        }
        catch (PlatformNotSupportedException)
        {
            Check.That(_noOpCalls == 0, "target must not be called");
            return;
        }
        throw new InvalidOperationException($"non-x86 process must reject the x86 thunk (target calls={_noOpCalls})");
    }

    [UnmanagedCallersOnly]
    private static void NoOpTarget(nint handle, int sub, nint context) => _noOpCalls++;

    [LibraryImport("kernel32.dll")]
    private static partial nint VirtualAlloc(nint address, nuint size, uint type, uint protect);

    [LibraryImport("kernel32.dll")]
    private static partial nuint VirtualQuery(nint address, nint info, nuint length);
}
