namespace War3Frame.Regression;

/// <summary>启动链契约：入口必须接入 War3Init，回归宿主不得进入 War3Init。</summary>
internal static class StartupRegression
{
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("runtime", "entry-starts-war3init", Entries));
        tests.Add(new("correctness", "test-entry-client-log-uses-process-id", ClientLog));
    }

    /// <summary>读取真实入口源码，断言 War3Init 接入且入口不再自建 Root.Update 计时器。</summary>
    private static void Entries()
    {
        foreach (var project in new[] { "demo", "test" })
        {
            var path = Path.Combine(CompilationTest.Repository, "Projects", project, "Program.cs");
            var text = File.ReadAllText(path);
            Check.That(text.Contains("Game.War3Init()"), project + " entry calls War3Init");
            Check.That(!text.Contains("Root.Update("), project + " entry does not drive Root.Update itself");
        }

        var host = File.ReadAllText(Path.Combine(CompilationTest.Repository,
            "Projects", "Regression", "RuntimeRegression.cs"));
        Check.That(!host.Contains("War3Init("), "regression host never calls War3Init");
    }

    /// <summary>真实测试地图入口应按进程区分文件，并继续输出路径以便收集日志。</summary>
    private static void ClientLog()
    {
        var source = CompilationTest.Read("Projects/test/Program.cs");
        Check.That(source.Contains("war3frame-client-{Environment.ProcessId}.log", StringComparison.Ordinal),
            "each test client uses a process-specific log filename");
        Check.That(source.Contains("War3Frame client log: {logPath}", StringComparison.Ordinal),
            "the test client announces its log path");
    }
}
