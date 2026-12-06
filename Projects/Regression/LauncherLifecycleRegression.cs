using System.Diagnostics;
using War3FrameBuild.Execution;

namespace War3Frame.Regression;

/// <summary>用真实替身进程验证启动器和构建工具的超时清理边界。</summary>
internal static class LauncherLifecycleRegression
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);
    private static string ProbeAssembly => typeof(Program).Assembly.Location;

    /// <summary>登记默认进程树清理和启动器例外用例。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("build", "tool-timeout-cleans-process-tree", ToolTimeoutCleansTree));
        tests.Add(new("build", "launcher-timeout-keeps-started-client", LauncherTimeoutKeepsClient));
        tests.Add(new("build", "output-drain-is-bounded", OutputDrainIsBounded));
    }

    /// <summary>默认执行器超时后结束替身工具和它已拉起的子进程。</summary>
    private static async Task ToolTimeoutCleansTree()
    {
        using var fixture = new BuildRegression.Fixture();
        try
        {
            var result = await new ProcessRunner().RunAsync(new ProcessRequest(BuildRegression.Dotnet,
                [ProbeAssembly, "--child", "launcher-lifecycle", "launcher", fixture.Root], Timeout: ProbeTimeout));
            Check.That(result.Canceled && !result.Success, "default tool request timed out");
            var launcher = ReadPid(fixture.Root, "launcher");
            var client = ReadPid(fixture.Root, "client");
            Check.That(launcher != 0 && client != 0 && !IsRunning(launcher), "both probes started and the tool exited");
            await WaitForExit(client);
        }
        finally
        {
            await ReleaseProbes(fixture.Root);
        }
    }

    /// <summary>经真实启动编排超时后，只结束替身启动器并识别仍存活的客户端。</summary>
    private static async Task LauncherTimeoutKeepsClient()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        var runner = new ProcessRunner();
        ProcessResult? processResult = null;
        manager.LaunchVerifyTimeout = TimeSpan.Zero;
        manager.ClientProcessIds = _ =>
        {
            var client = ReadPid(fixture.Root, "client");
            return client != 0 && IsRunning(client) ? new HashSet<int> { client } : new HashSet<int>();
        };
        manager.ProcessRunner = new BuildRegression.FakeRunner(request =>
        {
            Check.That(Path.GetFileName(request.FileName) == "YDWEConfig.exe" && request.Arguments[0] == "-launchwar3",
                "only substitute the launcher executable");
            return processResult = runner.RunAsync(request with
            {
                FileName = BuildRegression.Dotnet,
                Arguments = [ProbeAssembly, "--child", "launcher-lifecycle", "launcher", fixture.Root],
                Timeout = ProbeTimeout
            }).GetAwaiter().GetResult();
        });

        try
        {
            var launched = await manager.LaunchAdditionalAsync(1);
            Check.That(processResult is { Canceled: true, ExitCode: null }, "launcher timeout is not a normal exit");
            var launcher = ReadPid(fixture.Root, "launcher");
            var client = ReadPid(fixture.Root, "client");
            Check.That(launcher != 0 && client != 0 && !IsRunning(launcher), "both probes started and the launcher exited");
            Check.That(IsRunning(client), "timeout must not terminate the already started client");
            Check.That(launched, "existing process probe recognizes the surviving client");
        }
        finally
        {
            await ReleaseProbes(fixture.Root);
        }
    }

    /// <summary>永不完成的读取任务必须在宽限期内返回，已完成任务正常返回。</summary>
    private static async Task OutputDrainIsBounded()
    {
        using var drain = new CancellationTokenSource();
        var pending = new TaskCompletionSource();
        var clock = Stopwatch.StartNew();
        var completed = await ProcessRunner.DrainBoundedAsync(pending.Task, pending.Task, drain);
        clock.Stop();
        Check.That(!completed && drain.IsCancellationRequested, "unfinished drain is abandoned after the grace period");
        Check.That(clock.Elapsed < ProcessRunner.DrainGracePeriod + TimeSpan.FromSeconds(3),
            $"bounded drain returned in {clock.ElapsedMilliseconds} ms");

        using var idle = new CancellationTokenSource();
        var delay = await ProcessRunner.DrainBoundedAsync(Task.CompletedTask, Task.CompletedTask, idle);
        Check.That(delay && !idle.IsCancellationRequested, "completed drains return normally without cancelling");
    }

    /// <summary>写出替身 PID；启动器模式额外拉起客户端，替身均有自退出上限。</summary>
    internal static async Task<int> RunProbe(string mode, string root)
    {
        if (mode is not ("launcher" or "client")) return 2;
        var pidFile = Path.Combine(root, mode + ".pid");
        File.WriteAllText(pidFile + ".tmp", Environment.ProcessId.ToString());
        File.Move(pidFile + ".tmp", pidFile);
        if (mode == "launcher")
        {
            var start = new ProcessStartInfo(BuildRegression.Dotnet) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var arg in new[] { ProbeAssembly, "--child", "launcher-lifecycle", "client", root })
                start.ArgumentList.Add(arg);
            using var client = Process.Start(start);
            if (client == null) return 3;
        }

        var clock = Stopwatch.StartNew();
        while (!File.Exists(Path.Combine(root, "stop")) && clock.Elapsed < TimeSpan.FromSeconds(15))
            await Task.Delay(50);
        return 0;
    }

    /// <summary>读取已就绪替身的 PID，尚未就绪返回零。</summary>
    private static int ReadPid(string root, string mode)
    {
        var file = Path.Combine(root, mode + ".pid");
        return File.Exists(file) && int.TryParse(File.ReadAllText(file), out var pid) ? pid : 0;
    }

    /// <summary>检查指定替身进程是否仍存在。</summary>
    private static bool IsRunning(int pid)
    {
        try { using var process = Process.GetProcessById(pid); return !process.HasExited; }
        catch (ArgumentException) { return false; }
    }

    /// <summary>有界等待已登记的替身退出，不终止其他进程。</summary>
    private static async Task WaitForExit(int pid)
    {
        if (pid == 0) return;
        try
        {
            using var process = Process.GetProcessById(pid);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
        }
        catch (ArgumentException) { /* 替身已经退出。 */ }
    }

    /// <summary>通知仍存活的替身自行退出，避免遗留进程或夹具。</summary>
    private static async Task ReleaseProbes(string root)
    {
        File.WriteAllText(Path.Combine(root, "stop"), "");
        await WaitForExit(ReadPid(root, "launcher"));
        await WaitForExit(ReadPid(root, "client"));
    }
}
