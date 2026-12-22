using War3FrameBuild.CommandManager;
using War3FrameBuild.Execution;

namespace War3Frame.Regression;

/// <summary>CLI 构建工作区缓存与 JIT 桥选择的隔离回归。</summary>
internal static class CliBuildRegression
{
    private static readonly string[] BridgeFiles =
        ["BridgeToJIT.dll", "BridgeToJIT.runtimeconfig.json", "BridgeToJIT.deps.json", "Ijwhost.dll"];

    /// <summary>注册缓存命中、事务回滚与桥选择的用例。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("build", "cold-cache-uses-clean-staging", ColdCacheUsesCleanStaging));
        tests.Add(new("build", "cache-miss-after-failed-shell", CacheMissAfterFailedShell));
        tests.Add(new("build", "cache-miss-after-partial-output", CacheMissAfterPartialOutput));
        tests.Add(new("build", "cache-miss-after-damaged-map-input", CacheMissAfterDamagedInput));
        tests.Add(new("build", "cache-hit-reuses-previous-and-rolls-back", CacheHitReusesPreviousAndRollsBack));
        tests.Add(new("build", "jit-bridge-release-selection", JitBridgeReleaseSelection));
    }

    /// <summary>无历史目录时 -c 必须按非缓存输入准备完整 staging 并成功发布。</summary>
    private static async Task ColdCacheUsesCleanStaging()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        BuildRegression.Fixture.Write(Path.Combine(manager.PwdProject, "w3x", "table", "w3i.ini"), "project table");
        BuildRegression.Fixture.Write(Path.Combine(manager.PwdProject, "w3x", "map", "war3map.j"), "project map");
        BuildRegression.Fixture.Write(Path.Combine(manager.Template, "lni", "assets", "UI", "probe.fdf"), "ui");
        var packInputs = new List<(bool Table, bool Map, bool Callback, bool Ui)>();
        manager.ProcessRunner = new BuildRegression.FakeRunner(request =>
        {
            if (request.Arguments[0] == "obj")
            {
                var workspace = request.Arguments[1];
                packInputs.Add((File.Exists(Path.Combine(workspace, "table", "w3i.ini")),
                    File.Exists(Path.Combine(workspace, "map", "war3map.j")),
                    File.Exists(Path.Combine(workspace, "map", "callback")),
                    File.Exists(Path.Combine(workspace, "map", "UI", "probe.fdf"))));
            }
            return PublishOrPack(request);
        });
        Check.That(!Directory.Exists(manager.BuildDstPath), "precondition: build destination absent");
        Check.That(await manager.Run(true, true), "cold cache run succeeds");
        Check.That(packInputs.SequenceEqual(new[] { (true, true, true, true) }),
            "cold cache pack receives full clean inputs: " + string.Join(", ", packInputs));
        var map = Path.Combine(fixture.Config.War3, "Maps", "Test", manager.ProjectName + ".w3x");
        Check.That(File.ReadAllText(map) == "packed map", "cold cache publishes map");
        Check.That(File.Exists(Path.Combine(manager.BuildDstPath, "map", "project.dll")), "module installed in final build directory");
        Check.That(File.Exists(Path.Combine(manager.TempProjectBuildPath, "table", "w3i.ini")),
            "shared staging refreshed from project on cache miss");
        Check.That(!Directory.GetDirectories(Path.GetDirectoryName(manager.BuildDstPath)!, manager.ProjectName + ".staging-*").Any(),
            "staging directory cleaned after run");
    }

    /// <summary>失败构建遗留的空壳 map 目录不得命中缓存，重试仍须走完整输入路径。</summary>
    private static async Task CacheMissAfterFailedShell()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        BuildRegression.Fixture.Write(Path.Combine(manager.PwdProject, "w3x", "table", "w3i.ini"), "project table");
        BuildRegression.Fixture.Write(Path.Combine(manager.PwdProject, "w3x", "map", "war3map.j"), "project map");
        var failPublish = true;
        var packSawTable = false;
        manager.ProcessRunner = new BuildRegression.FakeRunner(request =>
        {
            if (request.Arguments[0] == "publish" && failPublish)
                return new(7, "", "publish failed");
            if (request.Arguments[0] == "obj")
                packSawTable = File.Exists(Path.Combine(request.Arguments[1], "table", "w3i.ini"));
            return PublishOrPack(request);
        });
        Check.That(!await manager.Run(true, true), "failing cold cache run returns false");
        Check.That(Directory.Exists(Path.Combine(manager.BuildDstPath, "map")),
            "ProcessCallback still creates final map directory for short-path resolution");
        Check.That(!Directory.EnumerateFiles(manager.BuildDstPath, "*", SearchOption.AllDirectories).Any(),
            "failed clean run leaves only an empty shell");
        failPublish = false;
        Check.That(await manager.Run(true, true), "retry from empty shell succeeds");
        Check.That(packSawTable, "retry treats empty shell as cache miss and prepares clean inputs");
    }

    /// <summary>只剩载荷时重新同步地图输入，不能把残缺目录当成热缓存。</summary>
    private static async Task CacheMissAfterPartialOutput()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        BuildRegression.Fixture.Write(Path.Combine(manager.BuildDstPath, "map", "project.dll"), "leftover payload");
        BuildRegression.Fixture.Write(Path.Combine(manager.PwdProject, "w3x", "table", "fresh.ini"), "current input");
        var ready = false;
        manager.ProcessRunner = new BuildRegression.FakeRunner(request =>
        {
            if (request.Arguments[0] == "obj")
                ready = File.Exists(Path.Combine(request.Arguments[1], ".w3x"))
                    && File.Exists(Path.Combine(request.Arguments[1], "table", "fresh.ini"));
            return PublishOrPack(request);
        });
        Check.That(await manager.Run(true, true) && ready, "partial cache is rebuilt from current project inputs");
    }

    /// <summary>单个关键地图文件缺损时，不能把已有载荷误判为热缓存。</summary>
    private static async Task CacheMissAfterDamagedInput()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        manager.ProcessRunner = new BuildRegression.FakeRunner(request => PublishOrPack(request));
        Check.That(await manager.Run(false, true), "initial build creates a reusable cache");
        var marker = Path.Combine(manager.BuildDstPath, ".w3x");
        var input = Path.Combine(manager.PwdProject, "w3x", "map", "war3map.j");
        var builtScript = Path.Combine(manager.BuildDstPath, "map", "war3map.j");

        var validMarker = File.ReadAllBytes(marker);
        foreach (var invalid in new[] { Array.Empty<byte>(), validMarker[..8], new byte[12] })
        {
            File.WriteAllBytes(marker, invalid);
            BuildRegression.Fixture.Write(input, $"new entry for invalid marker length {invalid.Length}");
            Check.That(await manager.Run(true, true), "invalid LNI marker triggers a clean rebuild");
            Check.That(File.ReadAllBytes(marker).SequenceEqual(validMarker) && File.ReadAllText(builtScript) == File.ReadAllText(input),
                "clean rebuild restores the marker and copies the new entry script");
        }

        File.Delete(builtScript);
        Check.That(await manager.Run(true, true) && File.Exists(builtScript), "missing entry script also causes a cache miss");
    }

    /// <summary>命中缓存时复制旧产物；发布失败仍保留原地图和外部模块。</summary>
    private static async Task CacheHitReusesPreviousAndRollsBack()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        var sourceTable = Path.Combine(manager.PwdProject, "w3x", "table", "w3i.ini");
        BuildRegression.Fixture.Write(sourceTable, "v1");
        var mapPayload = "map-v1";
        var failPublish = false;
        string? sawProbe = null;
        string? packedTable = null;
        manager.ProcessRunner = new BuildRegression.FakeRunner(request =>
        {
            if (request.Arguments[0] == "publish" && failPublish)
                return new(7, "", "publish failed");
            if (request.Arguments[0] == "publish") return PublishOrPack(request);
            sawProbe = File.Exists(Path.Combine(request.Arguments[1], "cached-probe.txt")) ? "yes" : "no";
            packedTable = File.ReadAllText(Path.Combine(request.Arguments[1], "table", "w3i.ini"));
            return PublishOrPack(request, mapPayload);
        });
        Check.That(await manager.Run(true, true), "baseline cold cache run succeeds");
        BuildRegression.Fixture.Write(Path.Combine(manager.BuildDstPath, "cached-probe.txt"), "probe");
        BuildRegression.Fixture.Write(sourceTable, "v2");
        mapPayload = "map-v2";
        Check.That(await manager.Run(true, true), "cache hit run succeeds");
        Check.That(sawProbe == "yes" && packedTable == "v1",
            $"cache hit copies previous staging instead of refreshing shared inputs: probe={sawProbe}, table={packedTable}");
        var map = Path.Combine(fixture.Config.War3, "Maps", "Test", manager.ProjectName + ".w3x");
        var module = Path.Combine(manager.BuildDstPath, "map", "project.dll");
        var moduleBefore = File.ReadAllText(module);
        Check.That(File.ReadAllText(map) == "map-v2", "cache hit publishes new map");
        failPublish = true;
        mapPayload = "map-v3";
        Check.That(!await manager.Run(true, true), "cache hit publish failure returns false");
        Check.That(File.ReadAllText(map) == "map-v2", "failed cache run preserves previous map");
        Check.That(File.ReadAllText(module) == moduleBefore, "failed cache run preserves previous external module");
    }

    /// <summary>JIT 桥只从完整 Release 四件套选择；缺失整组回退 Template，Debug 永不参与。</summary>
    private static async Task JitBridgeReleaseSelection()
    {
        using (var fixture = new BuildRegression.Fixture())
        {
            var buildRoot = Path.Combine(fixture.Root, "BridgeToJIT", ".build");
            WriteBridge(Path.Combine(buildRoot, "Debug"), "debug");
            WriteBridge(Path.Combine(buildRoot, "Release"), "release");
            var copied = await RunJitAndReadBridge(fixture.Manager);
            Check.That(copied.Values.All(value => value.StartsWith("release:", StringComparison.Ordinal)),
                "both bridges present copies only Release: " + string.Join(", ", copied));
        }
        using (var fixture = new BuildRegression.Fixture())
        {
            var buildRoot = Path.Combine(fixture.Root, "BridgeToJIT", ".build");
            WriteBridge(Path.Combine(buildRoot, "Debug"), "debug");
            WriteBridge(Path.Combine(buildRoot, "Release"), "release");
            File.Delete(Path.Combine(buildRoot, "Release", "Ijwhost.dll"));
            var copied = await RunJitAndReadBridge(fixture.Manager);
            Check.That(copied.Values.All(value => value == "bridge"),
                "incomplete Release falls back to complete Template without mixing: " + string.Join(", ", copied));
        }
        using (var fixture = new BuildRegression.Fixture())
        {
            var release = Path.Combine(fixture.Root, "BridgeToJIT", ".build", "Release");
            WriteBridge(release, "release");
            File.WriteAllBytes(Path.Combine(release, "BridgeToJIT.dll"), []);
            var copied = await RunJitAndReadBridge(fixture.Manager);
            Check.That(copied.Values.All(value => value == "bridge"), "empty Release DLL makes the whole set unusable");
        }
        using (var fixture = new BuildRegression.Fixture())
        {
            var buildRoot = Path.Combine(fixture.Root, "BridgeToJIT", ".build");
            WriteBridge(Path.Combine(buildRoot, "Debug"), "debug");
            WriteBridge(Path.Combine(buildRoot, "Release"), "release");
            File.Delete(Path.Combine(buildRoot, "Release", "Ijwhost.dll"));
            File.Delete(Path.Combine(fixture.Manager.Template, "Ijwhost.dll"));
            var packCalls = 0;
            fixture.Manager.ProcessRunner = new BuildRegression.FakeRunner(request =>
            {
                if (request.Arguments[0] == "obj") packCalls++;
                return PublishOrPack(request);
            });
            Check.That(!await fixture.Manager.Run(false, true),
                "missing complete Release and Template fails even when Debug bridge exists");
            Check.That(packCalls == 0, "bridge failure stops before packing");
        }
    }

    /// <summary>写入四个桥文件，内容带前缀以便断言来源。</summary>
    private static void WriteBridge(string directory, string prefix)
    {
        foreach (var file in BridgeFiles)
            BuildRegression.Fixture.Write(Path.Combine(directory, file), prefix + ":" + file);
    }

    /// <summary>用伪 runner 跑通 JIT 构建并读取最终 map 目录中的桥文件。</summary>
    private static async Task<Dictionary<string, string>> RunJitAndReadBridge(CommandManager manager)
    {
        manager.ProcessRunner = new BuildRegression.FakeRunner(request => PublishOrPack(request));
        Check.That(await manager.Run(false, true), "JIT run succeeds");
        var mapDir = Path.Combine(manager.BuildDstPath, "map");
        return BridgeFiles.ToDictionary(file => file, file => File.ReadAllText(Path.Combine(mapDir, file)));
    }

    /// <summary>模拟 publish 产物与 w2l 打包产物，供 Run 走完流水线。</summary>
    private static ProcessResult PublishOrPack(ProcessRequest request, string mapPayload = "packed map")
    {
        if (request.Arguments[0] == "publish")
        {
            var output = request.Arguments[request.Arguments.ToList().IndexOf("-o") + 1];
            foreach (var file in new[] { "project.dll", "project.deps.json", "project.runtimeconfig.json" })
                BuildRegression.Fixture.Write(Path.Combine(output, file), "published");
            return new(0, "", "");
        }
        if (request.Arguments[0] == "obj")
        {
            BuildRegression.Fixture.Write(request.Arguments[2], mapPayload);
            return new(0, "", "");
        }
        return new(1, "", "unexpected " + request.Arguments[0]);
    }
}
