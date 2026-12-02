namespace War3Frame.Regression;

/// <summary>启动链契约：入口必须接入 War3Init，回归宿主不得进入 War3Init。</summary>
internal static class StartupRegression
{
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("runtime", "entry-starts-war3init", Entries));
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
}
