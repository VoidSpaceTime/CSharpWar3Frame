using System.Diagnostics;
using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FastMDX;
using War3FrameBuild;
using War3FrameBuild.CommandManager;
using War3FrameBuild.Execution;
using War3FrameBuild.Extension;

namespace War3Frame.Regression;

internal static class BuildRegression
{
    internal static string Dotnet => Environment.GetEnvironmentVariable("DOTNET_HOST_PATH")
        ?? (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? Environment.ProcessPath! : "dotnet");

    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("build", "process-output-exit-timeout", ProcessExecution));
        tests.Add(new("build", "pipeline-failure-and-artifact-boundaries", Pipeline));
        tests.Add(new("build", "file-set-and-we-markers", SyncFiles));
        tests.Add(new("build", "config-and-bounded-multi", ConfigurationAndMulti));
        tests.Add(new("build", "asset-parameters-and-sdk-input", AssetCompilation));
        tests.Add(new("build", "loading-validation-and-ini", Loading));
        tests.Add(new("build", "buffer-capacity-and-model-roundtrip", Buffer));
        tests.Add(new("build", "artifact-promotion-rollback", PromotionRollback));
        tests.Add(new("build", "real-callback-contract", RealCallbackContract));
        tests.Add(new("build", "pack-mode-is-obj", PackModeUnified));
        tests.Add(new("build", "we-marker-content-hash", WeMarkerContentHash));
        tests.Add(new("build", "we-unchanged-map-refreshes-staging", () => WeUnchangedMapPackInput(useCache: false)));
        tests.Add(new("build", "we-unchanged-map-keeps-build-cache", () => WeUnchangedMapPackInput(useCache: true)));
        tests.Add(new("build", "we-unchanged-map-refresh-failure", WeUnchangedMapRefreshFailure));
        tests.Add(new("build", "bridge-template-release-crt", BridgeTemplateReleaseCrt));
        tests.Add(new("build", "platform-independent-properties", PlatformIndependentProperties));
        tests.Add(new("build", "publish-literal-paths", PublishLiteralPaths));
        tests.Add(new("build", "run-honors-cancellation", RunHonorsCancellation));
        tests.Add(new("build", "native-path-shortens-non-ascii", NativePathShortensNonAscii));
        tests.Add(new("build", "callback-uses-loadable-non-ascii-path", CallbackUsesLoadableNonAsciiPath));
        BuildResourceRegression.Register(tests);
    }

    /// <summary>用生产参数实际发布，验证字面路径、资源清单与缓存重建。</summary>
    private static async Task PublishLiteralPaths()
    {
        foreach (var (folder, specialPath) in new[] { ("publish space", false), ("publish;comma,%3B", true) })
        {
            using var fixture = new Fixture(useDelimitedRoot: specialPath);
            var manager = fixture.Manager;
            manager.BuildDstPath = Path.Combine(manager.Temp, folder, manager.ProjectName);
            var projectPath = Path.Combine(manager.PwdProject, "sample.csproj");
            var project = XDocument.Load(projectPath);
            project.Root!.Element("PropertyGroup")!.Add(new XElement("GenerateRuntimeConfigurationFiles", true));
            project.Save(projectPath);
            var manifest = Path.Combine(manager.PwdProject, "Assets", "PublishManifest.cs");
            var runner = new ProcessRunner();
            ProcessResult? publish = null;
            var packCalls = 0;
            manager.ProcessRunner = new FakeRunner(request =>
            {
                if (request.Arguments[0] == "publish")
                    return publish = runner.RunAsync(request with { FileName = Dotnet }).GetAwaiter().GetResult();

                Check.That(request.Arguments[0] == "obj", "only publishing and pack stub may execute");
                packCalls++;
                Check.That(request.Arguments[1] == manager.WorkingBuildPath
                    && File.Exists(Path.Combine(request.Arguments[1], "map", "project.dll")),
                    "packer receives the original workspace path containing the actual DLL");
                return PublishOrPack(request);
            });

            foreach (var cache in specialPath ? new[] { false, true } : new[] { false })
            {
                var model = cache ? "LiteralPathCachedProbe" : "LiteralPathProbe";
                var source = $$"""
                    using War3Frame;
                    public static class PublishManifest {
                        public static Assets Create() {
                            var assets = new Assets();
                            assets.AddModel("units\\regression\\{{model}}.mdx");
                            return assets;
                        }
                    }
                    """;
                Fixture.Write(manifest, source);
                publish = null;
                packCalls = 0;
                Check.That(await manager.Run(cache, noTest: true),
                    $"literal-path publish ({folder}, cache={cache}): {publish?.Output}{publish?.Error}");
                Check.That(publish?.Success == true && packCalls == 1, "real publish followed by one pack");
                var dll = Path.Combine(manager.BuildDstPath, "map", "project.dll");
                Check.That(File.Exists(dll), "published DLL exists at the literal destination");

                // 载荷是 x86；只读元数据，避免跨架构加载。只有转换后的清单包含 .mdl 路径。
                using var stream = File.OpenRead(dll);
                using var pe = new PEReader(stream);
                var generatedLiteral = Encoding.Unicode.GetBytes($@"units\regression\{model}.mdl");
                Check.That(pe.GetMetadata().GetContent().AsSpan().IndexOf(generatedLiteral) >= 0,
                    "actual publish compiled the current generated manifest");
                Check.That(File.ReadAllText(manifest) == source, "publishing leaves the source manifest unchanged");
            }
        }
    }

    /// <summary>用实际 MSBuild 求值检查关键属性是否覆盖所有平台和配置。</summary>
    private static async Task PlatformIndependentProperties()
    {
        var repository = CompilationTest.Repository;
        var runner = new ProcessRunner();
        var failures = new List<string>();
        var projects = new (string Path, string[] Properties)[]
        {
            ("FastMDX/FastMDX.csproj", ["AllowUnsafeBlocks"]),
            ("War3Frame/War3Frame.csproj", ["IsAotCompatible", "EnableAotAnalyzer"])
        };

        foreach (var configuration in new[] { "Debug", "Release" })
        foreach (var platform in new[] { "AnyCPU", "x86", "x64" })
        foreach (var (path, properties) in projects)
        {
            var result = await runner.RunAsync(new ProcessRequest(Dotnet,
                ["msbuild", Path.Combine(repository, path), $"-p:Configuration={configuration}",
                    $"-p:Platform={platform}", $"-getProperty:{string.Join(",", properties)}"],
                repository, Timeout: TimeSpan.FromSeconds(30)));
            var label = $"{path} {configuration}|{platform}";
            Check.That(result.Success, $"{label} property evaluation failed: {result.Output}{result.Error}");

            // 单属性输出纯文本；多属性输出 JSON。
            using var document = properties.Length > 1 ? JsonDocument.Parse(result.Output) : null;
            foreach (var property in properties)
            {
                var actual = document == null
                    ? result.Output.Trim()
                    : document.RootElement.GetProperty("Properties").GetProperty(property).GetString();
                if (!string.Equals(actual, "true", StringComparison.OrdinalIgnoreCase))
                    failures.Add($"{label}: {property}='{actual}'");
            }
        }

        Check.That(failures.Count == 0, "platform-independent properties must be true:\n" + string.Join("\n", failures));
    }

    /// <summary>用仓库内三份真实 callback 走 Run，核对声明改写、模式切换与行尾保持。</summary>
    private static async Task RealCallbackContract()
    {
        var repository = CompilationTest.Repository;
        var callbacks = new (string Name, string Path)[]
        {
            ("template", Path.Combine(repository, "FrameBuild", "Template", "callback")),
            ("test", Path.Combine(repository, "Projects", "test", "w3x", "map", "callback")),
            ("demo", Path.Combine(repository, "Projects", "demo", "w3x", "map", "callback"))
        };
        foreach (var (name, path) in callbacks)
        {
            var content = File.ReadAllText(path);
            Check.That(content.Contains("\r\n") && !Regex.IsMatch(content, "(?<!\r)\n"), name + " fixture uses CRLF");
            foreach (var mode in new[] { BuildModeEnum.Test, BuildModeEnum.Build, BuildModeEnum.Release })
            {
                using var fixture = new Fixture();
                var manager = fixture.Manager;
                manager.BuildMode = mode;
                if (name == "template") Fixture.Write(Path.Combine(manager.Template, "callback"), content);
                else Fixture.Write(Path.Combine(manager.PwdProject, "w3x", "map", "callback"), content);
                manager.ProcessRunner = new FakeRunner(PublishOrPack);
                Check.That(await manager.Run(false, true), $"{name}/{mode} run succeeds");
                var output = File.ReadAllText(Path.Combine(manager.BuildDstPath, "map", "callback"));
                var native = mode == BuildModeEnum.Release ? "true" : "false";
                Check.That(output.Contains("boolean IsNative = " + native), $"{name}/{mode} writes legal boolean IsNative");
                Check.That(!output.Contains("bool IsNative"), $"{name}/{mode} never writes bool IsNative");
                Check.That(output.Contains("string ModuleName = \"" + (mode == BuildModeEnum.Release ? "project.dll" : "BridgeToJIT.dll") + "\""), $"{name}/{mode} selects module");
                Check.That(output.Contains("string ModulePath = \"" + NativePath.Shorten(Path.GetFullPath(Path.Combine(manager.BuildDstPath, "map"))).Replace("\\", "\\\\") + "\""), $"{name}/{mode} points to build directory");
                Check.That(!Regex.IsMatch(output, "(?<!\r)\n") && !Regex.IsMatch(output, "\r(?!\n)"), $"{name}/{mode} preserves CRLF");
            }
        }
        using var missingFixture = new Fixture();
        var missingManager = missingFixture.Manager;
        Fixture.Write(Path.Combine(missingManager.PwdProject, "w3x", "map", "callback"), "globals\r\n\tstring ModulePath = \"old\"\r\nendglobals\r\n");
        var process = typeof(CommandManager).GetMethod("ProcessCallback", BindingFlags.Instance | BindingFlags.NonPublic)!;
        try { process.Invoke(missingManager, null); throw new Exception("missing declarations accepted"); }
        catch (TargetInvocationException exception) when (exception.InnerException is InvalidDataException invalid)
        {
            Check.That(invalid.Message.Contains("ModuleName") && invalid.Message.Contains("IsNative") && !invalid.Message.Contains("ModulePath"),
                "error names each missing declaration: " + invalid.Message);
        }
    }

    /// <summary>三种构建模式都必须用 obj 打包；slk 会剔除对象数据，导致运行期 CreateUnit 返回 0。</summary>
    private static async Task PackModeUnified()
    {
        foreach (var mode in new[] { BuildModeEnum.Test, BuildModeEnum.Build, BuildModeEnum.Release })
        {
            using var fixture = new Fixture();
            var manager = fixture.Manager;
            manager.BuildMode = mode;
            var packModes = new List<string>();
            manager.ProcessRunner = new FakeRunner(request =>
            {
                if (request.Arguments[0] == "publish")
                {
                    var output = request.Arguments[request.Arguments.ToList().IndexOf("-o") + 1];
                    foreach (var name in new[] { "project.dll", "project.deps.json", "project.runtimeconfig.json" })
                        Fixture.Write(Path.Combine(output, name), "published");
                    return new(0, "", "");
                }
                packModes.Add(request.Arguments[0]);
                Fixture.Write(request.Arguments[2], "packed");
                return new(0, "", "");
            });
            Check.That(await manager.Run(false, true), mode + " run succeeds");
            Check.That(packModes.Count == 1 && packModes[0] == "obj", mode + " packs with obj");
        }
    }

    /// <summary>WE 标记按内容判断：地图未变不回写；项目与地图都变时先备份。</summary>
    private static void WeMarkerContentHash()
    {
        using var fixture = new Fixture();
        var manager = fixture.Manager;
        var projectW3x = Path.Combine(manager.PwdProject, "w3x");
        Fixture.Write(Path.Combine(projectW3x, "table", "unit.ini"), "v1");
        manager.ProjectResourceToTemp();
        var map = Path.Combine(manager.Temp, manager.ProjectName + ".w3x");
        Fixture.Write(map, "packed-v1");
        var marker = Path.Combine(manager.TempProjectBuildPath, ".we");

        string Snapshot() => new WeMarker(ContentHasher.OfFile(map), ContentHasher.OfDirectory(projectW3x)).Serialize();
        void FakeSuccess(System.Action onCall)
            => manager.ProcessRunner = new FakeRunner(_ => { onCall(); return new(0, "", ""); });

        // 1. 地图未变：不解包、不回写
        Fixture.Write(marker, Snapshot());
        var calls = 0;
        FakeSuccess(() => calls++);
        manager.SyncW3xFile(false);
        Check.That(calls == 0 && !File.Exists(marker), "unchanged map skips unpack");
        Check.That(File.ReadAllText(Path.Combine(projectW3x, "table", "unit.ini")) == "v1", "project untouched");

        // 2. 地图变、项目未变：回写且不备份
        Fixture.Write(marker, Snapshot());
        Fixture.Write(map, "packed-v2");
        calls = 0;
        FakeSuccess(() => calls++);
        manager.SyncW3xFile(false);
        Check.That(calls == 1, "changed map triggers unpack");
        Check.That(Directory.GetDirectories(manager.Temp, manager.ProjectName + ".backup-*").Length == 0,
            "no backup when project unchanged");

        // 3. 地图与项目都变：先备份项目侧
        Fixture.Write(marker, Snapshot());
        Fixture.Write(map, "packed-v3");
        Fixture.Write(Path.Combine(projectW3x, "table", "unit.ini"), "v2");
        manager.SyncW3xFile(false);
        var backups = Directory.GetDirectories(manager.Temp, manager.ProjectName + ".backup-*");
        Check.That(backups.Length == 1, "conflict creates exactly one backup");
        Check.That(File.ReadAllText(Path.Combine(backups[0], "table", "unit.ini")) == "v2",
            "backup captures project state");

        // 4. 旧格式标记按冲突处理
        Fixture.Write(marker, "pending");
        Fixture.Write(map, "packed-v4");
        manager.SyncW3xFile(false);
        Check.That(Directory.GetDirectories(manager.Temp, manager.ProjectName + ".backup-*").Length == 2,
            "legacy marker also backs up");
    }

    /// <summary>检查 WE 地图未变时，首次打包使用项目新输入或显式缓存。</summary>
    private static async Task WeUnchangedMapPackInput(bool useCache)
    {
        using var fixture = new Fixture();
        var manager = fixture.Manager;
        var project = Path.Combine(manager.PwdProject, "w3x");
        var table = Path.Combine(project, "table");
        var source = Path.Combine(table, "unit.ini");
        var removed = Path.Combine(table, "old.ini");
        Fixture.Write(source, "v1");
        Fixture.Write(removed, "old");

        var packInputs = new List<(string Version, bool HasNew, bool HasOld)>();
        var commands = new List<string>();
        manager.ProcessRunner = new FakeRunner(request =>
        {
            var operation = request.Arguments[0];
            commands.Add(operation);
            if (operation == "obj")
            {
                var packTable = Path.Combine(request.Arguments[1], "table");
                packInputs.Add((File.ReadAllText(Path.Combine(packTable, "unit.ini")),
                    File.Exists(Path.Combine(packTable, "new.ini")), File.Exists(Path.Combine(packTable, "old.ini"))));
            }
            return operation is "publish" or "obj" ? PublishOrPack(request) : new(1, "", $"unexpected {operation}");
        });
        Check.That(await manager.Run(false, true), "baseline run builds v1");
        Check.That(packInputs.SequenceEqual(new[] { ("v1", false, true) }), "baseline pack saw v1 and old.ini");
        packInputs.Clear();
        commands.Clear();

        var (marker, editorMap) = WriteUnchangedWeMarker(manager);
        var beforeMap = ContentHasher.OfFile(editorMap);
        var sharedTable = Path.Combine(manager.TempProjectBuildPath, "table");
        var beforeShared = ContentHasher.OfDirectory(sharedTable);
        Fixture.Write(source, "v2");
        File.Delete(removed);
        Fixture.Write(Path.Combine(table, "new.ini"), "new");
        var beforeProject = ContentHasher.OfDirectory(project);

        Check.That(await manager.Run(useCache, true), "run after WE opened but did not save");
        Check.That(commands.SequenceEqual(new[] { "publish", "obj" }), "no WE unpack and no client launch");
        var expected = useCache ? ("v1", false, true) : ("v2", true, false);
        Check.That(packInputs.SequenceEqual(new[] { expected }),
            $"expected pack input {expected}, got {string.Join(", ", packInputs)}");
        if (useCache)
            Check.That(ContentHasher.OfDirectory(sharedTable) == beforeShared, "explicit cache does not refresh shared staging");
        Check.That(!File.Exists(marker), "successful run consumes the unchanged marker");
        Check.That(ContentHasher.OfFile(editorMap) == beforeMap && ContentHasher.OfDirectory(project) == beforeProject,
            "editor map and project files were not overwritten");
        Check.That(Directory.GetDirectories(manager.Temp, manager.ProjectName + ".backup-*").Length == 0,
            "unchanged editor map needs no backup");
    }

    /// <summary>项目刷新失败时保留标记，并在发布、打包之前中断。</summary>
    private static async Task WeUnchangedMapRefreshFailure()
    {
        using var fixture = new Fixture();
        var manager = fixture.Manager;
        var table = Path.Combine(manager.PwdProject, "w3x", "table");
        Fixture.Write(Path.Combine(table, "unit.ini"), "v1");
        manager.ProjectResourceToTemp();
        var (marker, editorMap) = WriteUnchangedWeMarker(manager);
        var beforeMarker = File.ReadAllText(marker);
        var beforeMap = ContentHasher.OfFile(editorMap);
        Directory.Move(table, Path.Combine(fixture.Root, "moved-table"));
        var calls = 0;
        manager.ProcessRunner = new FakeRunner(request => { calls++; return PublishOrPack(request); });

        Check.That(!await manager.Run(false, true), "missing project table must fail even when the WE map is unchanged");
        Check.That(File.Exists(marker) && File.ReadAllText(marker) == beforeMarker, "refresh failure retains the original marker");
        Check.That(calls == 0 && !Directory.Exists(manager.BuildDstPath), "failure stops before publish and pack");
        Check.That(ContentHasher.OfFile(editorMap) == beforeMap, "failure leaves the editor map intact");
    }

    /// <summary>模拟 WE 打开地图时记录的双摘要，随后不修改编辑器地图。</summary>
    private static (string Marker, string Map) WriteUnchangedWeMarker(CommandManager manager)
    {
        var map = Path.Combine(manager.Temp, manager.ProjectName + ".w3x");
        Fixture.Write(map, "editor map unchanged");
        var marker = Path.Combine(manager.TempProjectBuildPath, ".we");
        Fixture.Write(marker, new WeMarker(ContentHasher.OfFile(map),
            ContentHasher.OfDirectory(Path.Combine(manager.PwdProject, "w3x"))).Serialize());
        return (marker, map);
    }

    /// <summary>Template 的 JIT 桥必须是 Release 构建：只允许可再发行 CRT，不得依赖调试版。</summary>
    private static void BridgeTemplateReleaseCrt()
    {
        var path = Path.Combine(CompilationTest.Repository, "FrameBuild", "Template", "BridgeToJIT.dll");
        Check.That(File.Exists(path), "template bridge exists");
        var text = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path));
        Check.That(!text.Contains("VCRUNTIME140D.dll") && !text.Contains("ucrtbased.dll"),
            "template bridge does not import debug CRT");
        Check.That(text.Contains("VCRUNTIME140.dll"), "template bridge uses redistributable CRT");
    }

    /// <summary>模拟 publish 产物与 w2l 打包产物，供 Run 走完流水线。</summary>
    private static ProcessResult PublishOrPack(ProcessRequest request)
    {
        if (request.Arguments[0] == "publish")
        {
            var output = request.Arguments[request.Arguments.ToList().IndexOf("-o") + 1];
            foreach (var file in new[] { "project.dll", "project.deps.json", "project.runtimeconfig.json" })
                Fixture.Write(Path.Combine(output, file), "published");
            return new(0, "", "");
        }
        Fixture.Write(request.Arguments[2], "packed map");
        return new(0, "", "");
    }

    private static void PromotionRollback()
    {
        using var fixture = new Fixture();
        var destination = Path.Combine(fixture.Root, "published");
        Fixture.Write(Path.Combine(destination, "project.dll"), "old module");
        using var transaction = new BuildWorkspace(destination, false);
        Fixture.Write(Path.Combine(transaction.WorkingDirectory, "project.dll"), "new module");
        var map = Path.Combine(fixture.Root, "staged.w3x");
        Fixture.Write(map, "new map");
        var invalidDestination = Path.Combine(fixture.Root, "destination-is-directory");
        Directory.CreateDirectory(invalidDestination);
        try { transaction.Commit(map, invalidDestination); throw new Exception("invalid map destination accepted"); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        Check.That(File.ReadAllText(Path.Combine(destination, "project.dll")) == "old module", "map publish failure rolls modules back");
        Check.That(File.Exists(map), "failed file promotion retains staged map until owner cleanup");
    }

    private static async Task ProcessExecution()
    {
        var runner = new ProcessRunner();
        ProcessRequest Child(string name, double seconds = 10) => new(Dotnet, [typeof(Program).Assembly.Location, "--child", name], Timeout: TimeSpan.FromSeconds(seconds));
        var flood = await runner.RunAsync(Child("flood"));
        Check.That(flood.Success && flood.Output.EndsWith("OUT-END") && flood.Error.EndsWith("ERR-END"), "both redirected pipes drained");
        Check.That(flood.Output.Length == ProcessRunner.MaxOutputChars && flood.Error.Length == ProcessRunner.MaxOutputChars, "bounded diagnostic tails");
        var failed = await runner.RunAsync(Child("failure"));
        Check.That(!failed.Success && failed.ExitCode == 17 && failed.Error.Contains("controlled failure"), "nonzero exit preserved");
        var watch = Stopwatch.StartNew();
        var timeout = await runner.RunAsync(Child("wait", .3));
        Check.That(timeout.Canceled && !timeout.Success && watch.Elapsed < TimeSpan.FromSeconds(6), "timeout terminates owned child");
        using var cancel = new CancellationTokenSource(300);
        Check.That((await runner.RunAsync(Child("wait"), cancel.Token)).Canceled, "caller cancellation propagated");
        var missing = await runner.RunAsync(new ProcessRequest(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".exe"), []));
        Check.That(!missing.Success && !missing.Canceled && missing.ExitCode == null, "start failure distinguished from cancellation");
    }

    private static async Task Pipeline()
    {
        foreach (var failure in new[] { "prepare", "publish", "artifact", "pack", "none" })
        {
            using var fixture = new Fixture();
            var manager = fixture.Manager;
            var map = Path.Combine(fixture.Config.War3, "Maps", "Test", "sample.w3x");
            Fixture.Write(map, "old valid map");
            var oldModule = Path.Combine(manager.BuildDstPath, "map", "project.dll");
            Fixture.Write(oldModule, "old module");
            var plugin = Path.Combine(fixture.Config.War3, "version.dll");
            Fixture.Write(plugin, "existing plugin");
            var calls = new List<ProcessRequest>();
            manager.ProcessRunner = new FakeRunner(request =>
            {
                calls.Add(request);
                if (request.Arguments[0] == "publish")
                {
                    if (failure == "publish") return new(7, "", "publish failed");
                    if (failure != "artifact")
                        foreach (var name in new[] { "project.dll", "project.deps.json", "project.runtimeconfig.json" })
                            Fixture.Write(Path.Combine(request.Arguments[request.Arguments.ToList().IndexOf("-o") + 1], name), "published");
                    return new(0, "", "");
                }
                Fixture.Write(request.Arguments[2], "new packed map");
                return new(failure == "pack" ? 9 : 0, "", "");
            });
            if (failure == "prepare") File.Delete(Path.Combine(manager.Template, "callback"));
            var success = await manager.Run(false, true);
            Check.That(success == (failure == "none"), "pipeline result for " + failure);
            var expectedCalls = failure == "prepare" ? 0 : failure is "publish" or "artifact" ? 1 : 2;
            Check.That(calls.Count == expectedCalls, "later stages stopped for " + failure);
            Check.That(File.ReadAllText(map) == (success ? "new packed map" : "old valid map"), "final map preserved until pack succeeds");
            Check.That(File.ReadAllText(plugin) == "existing plugin", "noTest does not remove game configuration");
            Check.That(File.ReadAllText(oldModule) == (success ? "published" : "old module"), "failed build preserves previous external JIT module");
            if (success)
            {
                var callback = File.ReadAllText(Path.Combine(manager.BuildDstPath, "map", "callback"));
                Check.That(callback.Contains(NativePath.Shorten(Path.GetFullPath(Path.Combine(manager.BuildDstPath, "map"))).Replace("\\", "\\\\")), "callback still points to stable build directory");
            }
        }
    }

    private static void SyncFiles()
    {
        using var fixture = new Fixture();
        var source = Path.Combine(fixture.Manager.PwdProject, "w3x", "table");
        Fixture.Write(Path.Combine(source, "unit.ini"), "old");
        Fixture.Write(Path.Combine(source, "delete.ini"), "delete");
        foreach (var overlap in new[] { source, Path.GetDirectoryName(source)!, Path.Combine(source, "nested") })
        {
            try { DirectoryExtensions.CopyDir(source, overlap); throw new Exception("overlapping copy accepted"); }
            catch (ArgumentException) { }
            try { DirectoryExtensions.SyncDirectory(source, overlap); throw new Exception("overlapping sync accepted"); }
            catch (ArgumentException) { }
        }
        fixture.Manager.ProjectResourceToTemp();
        var before = Directory.GetLastWriteTimeUtc(source);
        Fixture.Write(Path.Combine(source, "unit.ini"), "modified");
        File.Delete(Path.Combine(source, "delete.ini"));
        Directory.SetLastWriteTimeUtc(source, before);
        fixture.Manager.ProjectResourceToTemp();
        var target = Path.Combine(fixture.Manager.TempProjectBuildPath, "table");
        Check.That(File.ReadAllText(Path.Combine(target, "unit.ini")) == "modified" && !File.Exists(Path.Combine(target, "delete.ini")), "file content and deletion synced despite unchanged directory timestamp");
        var marker = Path.Combine(fixture.Manager.TempProjectBuildPath, ".we");
        Fixture.Write(marker, "pending");
        fixture.Manager.ProcessRunner = new FakeRunner(_ => new(1, "", "unpack failed"));
        try { fixture.Manager.SyncW3xFile(false); throw new Exception("failed unpack accepted"); }
        catch (InvalidOperationException) { }
        Check.That(File.Exists(marker), "failed unpack retains marker");
        fixture.Manager.ProcessRunner = new FakeRunner(_ => new(0, "", ""));
        fixture.Manager.SyncW3xFile(false);
        Check.That(!File.Exists(marker), "successful unpack and back-sync consumes marker");
        Fixture.Write(marker, "pending");
        Directory.Delete(Path.Combine(fixture.Manager.TempProjectBuildPath, "resource"), true);
        try { fixture.Manager.SyncW3xFile(false); throw new Exception("failed back-sync accepted"); }
        catch (DirectoryNotFoundException) { }
        Check.That(File.Exists(marker), "failed back-sync retains marker");
    }

    private static async Task ConfigurationAndMulti()
    {
        using var fixture = new Fixture();
        Check.That(ApplicationBuilderExtensions.ValidateConfig(fixture.Config, out _), "complete config accepted");
        File.Move(Path.Combine(fixture.Config.We, "WE.exe"), Path.Combine(fixture.Config.We, "KKWE.exe"));
        Check.That(ApplicationBuilderExtensions.ValidateConfig(fixture.Config, out _), "KKWE alternative accepted");
        var launcher = Path.Combine(fixture.Config.We, "bin", "YDWEConfig.exe");
        File.Delete(launcher);
        Check.That(ApplicationBuilderExtensions.ValidateConfig(fixture.Config, out _), "missing launcher accepted with direct fallback");
        Check.That(fixture.Manager.UsesDirectClientLaunch, "manager selects direct launch without YDWEConfig");
        Fixture.Write(launcher, "launcher");
        Check.That(!fixture.Manager.UsesDirectClientLaunch, "manager uses launcher when YDWEConfig exists");
        var calls = 0;
        fixture.Manager.LaunchInterval = TimeSpan.Zero;
        fixture.Manager.LaunchVerifyTimeout = TimeSpan.Zero;
        var clientIds = new HashSet<int>();
        fixture.Manager.ClientProcessIds = _ => new HashSet<int>(clientIds);
        fixture.Manager.ProcessRunner = new FakeRunner(_ => { calls++; return new(0, "", ""); });
        Check.That(!await fixture.Manager.LaunchAdditionalAsync(0) && calls == 0, "invalid count never launches");
        Check.That(await fixture.Manager.LaunchAdditionalAsync(3) && calls == 3, "exactly three extra launch attempts");
        fixture.Manager.ProcessRunner = new FakeRunner(_ => { calls++; return new(1, "", "fail"); });
        Check.That(!await fixture.Manager.LaunchAdditionalAsync(5) && calls == 4, "first launch failure stops batch");
        // KKWE YDWEConfig 成功拉起客户端后仍返回 42704：出现新客户端进程即成功。
        calls = 0;
        fixture.Manager.ProcessRunner = new FakeRunner(_ => { calls++; clientIds.Add(5000 + calls); return new(42704, "", ""); });
        Check.That(await fixture.Manager.LaunchAdditionalAsync(3) && calls == 3, "non-zero launcher exit accepted when a new client appears");
        // 非零退出且没有新进程，仍然是启动失败并停止批次。
        calls = 0;
        fixture.Manager.ClientProcessIds = _ => new HashSet<int> { 5000 };
        fixture.Manager.ProcessRunner = new FakeRunner(_ => { calls++; return new(42704, "", "no client"); });
        Check.That(!await fixture.Manager.LaunchAdditionalAsync(5) && calls == 1, "non-zero exit without a new client stops the batch");
        // 探针不可用时不把“无法核实”判成失败。
        calls = 0;
        fixture.Manager.ClientProcessIds = _ => null;
        fixture.Manager.ProcessRunner = new FakeRunner(_ => { calls++; return new(42704, "", ""); });
        Check.That(await fixture.Manager.LaunchAdditionalAsync(1) && calls == 1, "unverifiable probe does not fail the launch");
    }

    private static async Task RunHonorsCancellation()
    {
        using var fixture = new Fixture();
        var calls = 0;
        fixture.Manager.ProcessRunner = new FakeRunner(_ => { calls++; return new(0, "", ""); });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = await fixture.Manager.Run(false, true, cancellation.Token);
        Check.That(!result && calls == 0, "a canceled run starts no child process and reports failure");
    }

    private static void NativePathShortensNonAscii()
    {
        var root = Path.Combine(Path.GetTempPath(), "war3frame-中文-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var shortPath = NativePath.Shorten(root);
            Check.That(!string.IsNullOrEmpty(shortPath) && Directory.Exists(shortPath),
                "non-ASCII build directory remains loadable through the native path helper");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void CallbackUsesLoadableNonAsciiPath()
    {
        using var fixture = new Fixture();
        var manager = fixture.Manager;
        manager.BuildDstPath = Path.Combine(manager.Temp, "构建-中文-" + Guid.NewGuid().ToString("N"), manager.ProjectName);
        var process = typeof(CommandManager).GetMethod("ProcessCallback", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var succeeded = (bool)process.Invoke(manager, null)!;
        Check.That(succeeded, "callback generation succeeds for a non-ASCII build directory");

        var callback = File.ReadAllText(Path.Combine(manager.BuildDstPath, "map", "callback"));
        var match = Regex.Match(callback, "string ModulePath = \"([^\"]*)\"");
        Check.That(match.Success, "callback contains ModulePath");
        var modulePath = match.Groups[1].Value.Replace("\\\\", "\\");
        Check.That(Directory.Exists(modulePath), "callback ModulePath resolves to an existing directory");
    }

    private static async Task AssetCompilation()
    {
        using var fixture = new Fixture();
        fixture.Manager.War3SoundsYaml = new CommandManager.War3Sounds
        { sounds = [new CommandManager.SoundItem { path = "Sound\\Interface\\Error.wav", duration = 616 }] };
        var source = Path.Combine(fixture.Manager.PwdProject, "Assets", "Manifest.cs");
        const string content = """
            using War3Frame;
            public static class SampleManifest {
                private static int order;
                private static int Volume() => ++order;
                private static string Alias() => "ordered-" + ++order;
                public static Assets Create() {
                    var a = new Assets();
                    a.AddModel("units\\Human\\Footman\\Footman.mdx");
                    a.AddV3D(path: "Sound\\Interface\\Error.wav", alias: null);
                    a.AddVCM(volume: 41, alias: "named", path: "Sound\\Interface\\Error.wav");
                    a.AddVCM(volume: Volume(), alias: Alias(), path: "Sound\\Interface\\Error.wav");
                    return a;
                }
            }
            """;
        Fixture.Write(source, content);
        fixture.Manager.SupplementAssetsPackPath([source]);
        var generated = Path.Combine(fixture.Manager.BuildDstPath, "generated", "Assets", "Manifest.cs");
        var transformed = File.ReadAllText(generated);
        fixture.Manager.SupplementAssetsPackPath([source]);
        Check.That(File.ReadAllText(source) == content && File.ReadAllText(generated) == transformed, "source immutable, repeated output stable");
        // 也验证已转换参数再次输入时不会丢失 volume、重复追加 pickPath 或 duration。
        Fixture.Write(source, transformed);
        fixture.Manager.SupplementAssetsPackPath([source]);
        Check.That(File.ReadAllText(generated) == transformed, "conversion idempotent");
        Fixture.Write(source, content);
        var result = await new ProcessRunner().RunAsync(new ProcessRequest(Dotnet,
            ["build", Path.Combine(fixture.Manager.PwdProject, "sample.csproj"), "-c", "Release", "-v", "quiet",
             "-p:CustomBeforeDirectoryBuildTargets=" + fixture.Manager.GeneratedAssetsTargetsPath], Timeout: TimeSpan.FromMinutes(2)));
        Check.That(result.Success, "real MSBuild compile-input replacement: " + result.Output + result.Error);
        var dll = Path.Combine(fixture.Manager.PwdProject, "bin", "Release", "net10.0", "project.dll");
        var assembly = Assembly.Load(File.ReadAllBytes(dll));
        var assets = (Assets)assembly.GetType("SampleManifest")!.GetMethod("Create")!.Invoke(null, null)!;
        Check.That(assets.Models.Values.Single().pickPath!.EndsWith(".mdl"), "generated model path used by compiler");
        Check.That(assets.V3dSounds.Values.Single() is { volume: 127, duration: 616 }, "omitted numeric volume keeps API default");
        Check.That(assets.VcmSounds["named"] is { volume: 41, duration: 616 }, "named volume retained");
        Check.That(assets.VcmSounds["ordered-2"].volume == 1, "named arguments retain source evaluation order");
        Check.That(File.ReadAllText(source) == content, "SDK build leaves source unchanged");
    }

    private static void Loading()
    {
        using var fixture = new Fixture();
        var manager = fixture.Manager;
        var ini = Path.Combine(manager.BuildDstPath, "table", "w3i.ini");
        Fixture.Write(ini, "[载入图]\n路径=old\n");
        var directory = Path.Combine(fixture.Config.Assets, "war3MapLoading", "parts");
        Fixture.Write(Path.Combine(directory, "pic.tga"), "image");
        var destination = Path.Combine(manager.BuildDstPath, "resource", "Framework", "LoadingScreen.mdx");
        Fixture.Write(destination, "old model");
        try { manager.InstallLoading("parts"); throw new Exception("incomplete loading accepted"); }
        catch (FileNotFoundException) { }
        Check.That(File.ReadAllText(destination) == "old model" && File.ReadAllText(ini).Contains("old"), "validate all loading inputs before writing");
        Fixture.Write(Path.Combine(directory, "bc.tga"), "image");
        Fixture.Write(Path.Combine(directory, "bg.tga"), "image");
        Fixture.Write(Path.Combine(manager.Template, "lni", "assets", "LoadingScreenDir.mdx"), "model");
        manager.InstallLoading("parts");
        Check.That(File.ReadAllText(ini).Contains("Framework\\LoadingScreen.mdx"), "loading path saved to target INI");
    }

    private static unsafe void Buffer()
    {
        var stream = new DataStream(1);
        for (var i = 0; i < 10000; i++) stream.WriteStruct(i);
        Check.That(stream.Offset == 40000 && stream.Size >= stream.Offset && stream.Size <= 65536, "capacity doubles within bounds");
        Check.That(((int*)stream.Pointer)[9999] == 9999 && ((int*)stream.Pointer)[0] == 0, "realloc retains bytes");
        stream.Dispose(); stream.Dispose();
        Check.That(stream.Size == 0 && stream.Pointer == null, "idempotent release resets accounting");
        try { stream.WriteStruct(1); throw new Exception("disposed write accepted"); } catch (ObjectDisposedException) { }
        using var zero = new DataStream(0);
        zero.WriteStruct(23);
        Check.That(zero.Offset == 4 && zero.Size >= 4, "zero initial capacity grows");
        var model = new MDX();
        using var memory = new MemoryStream();
        model.SaveTo(memory); memory.Position = 0;
        _ = new MDX(memory);
        using var truncated = new MemoryStream(memory.ToArray()[..^1]);
        try { _ = new MDX(truncated, (uint)memory.Length); throw new Exception("truncated model accepted"); }
        catch (EndOfStreamException) { }
    }

    internal sealed class FakeRunner(Func<ProcessRequest, ProcessResult> run) : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(run(request));
    }

    internal sealed class Fixture : IDisposable
    {
        internal readonly string Root;
        internal ConfigPath Config { get; }
        internal CommandManager Manager { get; }

        /// <summary>创建隔离夹具，可用带分号和逗号的根目录验证发布。</summary>
        internal Fixture(bool useDelimitedRoot = false)
        {
            var suffix = useDelimitedRoot ? ";with,delimiters" : "";
            Root = Path.Combine(Path.GetTempPath(), "War3Frame-regression-" + Guid.NewGuid().ToString("N") + suffix);
            Config = new ConfigPath { Pwd = Root, War3 = Path.Combine(Root, "game"), We = Path.Combine(Root, "we"), W3x2lni = Path.Combine(Root, "w2l"), Assets = Path.Combine(Root, "assets") };
            foreach (var directory in new[] { Config.Pwd, Config.War3, Config.We, Config.W3x2lni, Config.Assets }) Directory.CreateDirectory(directory);
            Manager = new CommandManager(Config, "sample", BuildModeEnum.Build);
            foreach (var file in new[] { Path.Combine(Config.We, "WE.exe"), Path.Combine(Config.We, "bin", "YDWEConfig.exe"), Path.Combine(Config.War3, "war3.exe"), Path.Combine(Config.W3x2lni, "w2l.exe") }) Write(file, "fixture");
            foreach (var directory in new[] { "map", "table", "resource" }) Directory.CreateDirectory(Path.Combine(Manager.PwdProject, "w3x", directory));
            Write(Path.Combine(Manager.PwdProject, "w3x", "map", "war3map.j"), "fixture map entry");
            foreach (var directory in new[] { "w3x2lni", "resource", "assets/UI" }) Directory.CreateDirectory(Path.Combine(Manager.Template, "lni", directory));
            Write(Path.Combine(Manager.Template, "callback"), "string ModulePath = \"old\"\nstring ModuleName = \"old\"\nbool IsNative = false\n");
            File.Copy(Path.Combine(CompilationTest.Repository, "FrameBuild", "Template", "lni", "x.w3x"),
                Path.Combine(Manager.Template, "lni", "x.w3x"));
            foreach (var file in new[] { "BridgeToJIT.dll", "BridgeToJIT.runtimeconfig.json", "BridgeToJIT.deps.json", "Ijwhost.dll" }) Write(Path.Combine(Manager.Template, file), "bridge");
            var project = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
                new XElement("PropertyGroup", new XElement("TargetFramework", "net10.0"), new XElement("AssemblyName", "project")),
                new XElement("ItemGroup", new XElement("Reference", new XAttribute("Include", "War3Frame"), new XElement("HintPath", typeof(Assets).Assembly.Location))));
            Write(Path.Combine(Manager.PwdProject, "sample.csproj"), project.ToString());
        }
        internal static void Write(string path, string content) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, content); }
        public void Dispose()
        {
            var full = Path.GetFullPath(Root);
            Check.That(full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(full).StartsWith("War3Frame-regression-"), "cleanup remains within owned temp fixture");
            if (Directory.Exists(full)) Directory.Delete(full, true);
        }
    }
}
