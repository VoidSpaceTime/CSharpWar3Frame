using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using FastMDX;
using War3FrameBuild.CommandManager;
using War3FrameBuild.Execution;
using War3FrameBuild.Extension;

namespace War3Frame.Regression;

internal static class IntegrationRegression
{
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("integration", "cli-failure-exit-codes", Cli));
        tests.Add(new("integration", "cli-cold-cache-run", ColdCacheCli));
        tests.Add(new("integration", "scaffold-jit-publish", Scaffold));
        tests.Add(new("integration", "test-jit-publish", TestPublish));
        tests.Add(new("integration", "test-aot-restore-build", AotRestoreBuild));
        tests.Add(new("integration", "model-format-input-and-exit", ModelFormat));
        CliBuildRegression.Register(tests);
    }

    // 回归宿主自身的构建配置；CLI 产物必须来自同一配置，避免测到另一配置下的旧产物。
    private static string HostConfiguration =>
        typeof(IntegrationRegression).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration
        ?? throw new InvalidOperationException("regression host has no AssemblyConfiguration");

    /// <summary>只读元数据取出程序集的构建配置，不把被测程序集加载进回归进程。</summary>
    private static string? ReadConfiguration(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        foreach (var handle in metadata.GetAssemblyDefinition().GetCustomAttributes())
        {
            var attribute = metadata.GetCustomAttribute(handle);
            if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
            var constructor = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
            if (constructor.Parent.Kind != HandleKind.TypeReference) continue;
            var type = metadata.GetTypeReference((TypeReferenceHandle)constructor.Parent);
            if (metadata.GetString(type.Name) != nameof(AssemblyConfigurationAttribute)) continue;
            // 定制属性 blob：2 字节前导后接单个字符串参数。
            var reader = metadata.GetBlobReader(attribute.Value);
            reader.ReadUInt16();
            return reader.ReadSerializedString();
        }
        return null;
    }

    private static async Task<ProcessResult> Dotnet(params string[] args)
        // 冷启动（首次 NuGet 还原 + win-x86 publish）可能超过 3 分钟，固定短超时会产生假失败。
        => await new ProcessRunner().RunAsync(new ProcessRequest(BuildRegression.Dotnet, args, Timeout: TimeSpan.FromMinutes(10)));

    private static async Task Cli()
    {
        using var fixture = new BuildRegression.Fixture();
        var destination = Path.Combine(fixture.Root, "cli");
        var cliOutput = Path.Combine(CompilationTest.Repository, "CSharpWar3Frame/bin", HostConfiguration, "net10.0");
        Check.That(File.Exists(Path.Combine(cliOutput, "CSharpWar3FrameConsole.dll")), "CLI built with host configuration: " + cliOutput);
        DirectoryExtensions.CopyDir(cliOutput, destination);
        var config = fixture.Config;
        BuildRegression.Fixture.Write(Path.Combine(destination, "appsettings.yml"), JsonSerializer.Serialize(new
        { war3 = config.War3, we = config.We, pwd = config.Pwd, w3x2lni = config.W3x2lni, assets = config.Assets }));
        var executable = Path.Combine(destination, "CSharpWar3FrameConsole.dll");
        var cliConfiguration = ReadConfiguration(executable);
        Check.That(cliConfiguration == HostConfiguration, $"CLI artifact configuration {cliConfiguration} matches host {HostConfiguration}");
        foreach (var args in new[] { new[] { "multi", "0" }, new[] { "run", "missing", "--noTest" }, new[] { "new", "sample" } })
        {
            var result = await Dotnet(new[] { executable }.Concat(args).ToArray());
            Check.That(result.ExitCode == 1 && !result.Canceled, "CLI nonzero for " + string.Join(' ', args) + ": " + result.Output + result.Error);
        }
    }

    /// <summary>真实 CLI 在临时夹具中执行冷缓存 run -c，验证无历史目录时仍准备完整输入并发布地图。</summary>
    private static async Task ColdCacheCli()
    {
        using var fixture = new BuildRegression.Fixture();
        var destination = Path.Combine(fixture.Root, "cli");
        var cliOutput = Path.Combine(CompilationTest.Repository, "CSharpWar3Frame/bin", HostConfiguration, "net10.0");
        Check.That(File.Exists(Path.Combine(cliOutput, "CSharpWar3FrameConsole.dll")), "CLI built with host configuration: " + cliOutput);
        DirectoryExtensions.CopyDir(cliOutput, destination);
        var config = fixture.Config;
        BuildRegression.Fixture.Write(Path.Combine(destination, "appsettings.yml"), JsonSerializer.Serialize(new
        {
            war3 = config.War3, we = config.We, pwd = config.Pwd, w3x2lni = config.W3x2lni, assets = config.Assets
        }));
        var executable = Path.Combine(destination, "CSharpWar3FrameConsole.dll");
        var cliConfiguration = ReadConfiguration(executable);
        Check.That(cliConfiguration == HostConfiguration, $"CLI artifact configuration {cliConfiguration} matches host {HostConfiguration}");

        var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "obj", ".git", ".temp", ".build" };
        foreach (var directory in new[] { "War3Frame", "War3Frame.Generator" })
            DirectoryExtensions.CopyDir(Path.Combine(CompilationTest.Repository, directory), Path.Combine(fixture.Root, directory), exclude);
        var project = fixture.Manager.PwdProject;
        BuildRegression.Fixture.Write(Path.Combine(project, "sample.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <ImplicitUsings>enable</ImplicitUsings>
                <Nullable>enable</Nullable>
                <RootNamespace>War3Frame</RootNamespace>
                <AssemblyName>project</AssemblyName>
                <RuntimeIdentifier>win-x86</RuntimeIdentifier>
                <GenerateRuntimeConfigurationFiles>true</GenerateRuntimeConfigurationFiles>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\..\War3Frame\War3Frame.csproj" />
                <ProjectReference Include="..\..\War3Frame.Generator\War3Frame.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
              </ItemGroup>
            </Project>
            """);
        var demoW3x = Path.Combine(CompilationTest.Repository, "Projects", "demo", "w3x");
        foreach (var folder in new[] { "map", "table" })
            DirectoryExtensions.CopyDir(Path.Combine(demoW3x, folder), Path.Combine(project, "w3x", folder));
        File.Copy(Path.Combine(demoW3x, "war3mapMap.blp"), Path.Combine(project, "w3x", "war3mapMap.blp"), true);

        // 临时夹具携带真实 Template 输入与独立 w2l，避免 CLI 读写仓库 .temp 或工具日志。
        var template = fixture.Manager.Template;
        var sourceTemplate = Path.Combine(CompilationTest.Repository, "FrameBuild", "Template");
        File.Copy(Path.Combine(sourceTemplate, "callback"), Path.Combine(template, "callback"), true);
        File.Copy(Path.Combine(sourceTemplate, "lni", "x.w3x"), Path.Combine(template, "lni", "x.w3x"), true);
        foreach (var relative in new[] { "lni/w3x2lni", "lni/resource", "lni/assets/UI" })
            DirectoryExtensions.CopyDir(Path.Combine(sourceTemplate, relative.Replace('/', Path.DirectorySeparatorChar)),
                Path.Combine(template, relative.Replace('/', Path.DirectorySeparatorChar)));
        DirectoryExtensions.CopyDir(Path.Combine(CompilationTest.Repository, "Vendor", "w3x2lni"), config.W3x2lni);

        Check.That(!Directory.Exists(fixture.Manager.BuildDstPath), "precondition: .temp/Build/sample absent");
        var result = await Dotnet(executable, "run", "sample", "-b", "-c", "--noTest");
        Check.That(result.ExitCode == 0 && !result.Canceled,
            "cold cache CLI run succeeds: " + result.Output + result.Error);
        var map = Path.Combine(config.War3, "Maps", "Test", "sample.w3x");
        Check.That(File.Exists(map) && new FileInfo(map).Length > 0, "cold cache CLI publishes final map");
        Check.That(File.Exists(Path.Combine(fixture.Manager.BuildDstPath, "map", "project.dll")), "cold cache installs module");
        Check.That(File.Exists(Path.Combine(fixture.Manager.BuildDstPath, "map", "callback")), "cold cache writes callback");
        Check.That(File.Exists(Path.Combine(fixture.Manager.BuildDstPath, "table", "w3i.ini")), "cold cache copies project inputs into staging");
        Check.That(File.Exists(Path.Combine(fixture.Manager.TempProjectBuildPath, "table", "w3i.ini")), "cold cache prepares shared staging from project");
    }

    private static async Task Scaffold()
    {
        using var fixture = new BuildRegression.Fixture();
        var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "obj", ".git", ".temp", ".build" };
        foreach (var directory in new[] { "War3Frame", "War3Frame.Generator", "Projects/demo" })
            DirectoryExtensions.CopyDir(Path.Combine(CompilationTest.Repository, directory), Path.Combine(fixture.Root, directory), exclude);
        // 构建缓存不应从模板复制进新项目。
        BuildRegression.Fixture.Write(Path.Combine(fixture.Root, "Projects/demo/obj/stale"), "stale");
        var manager = new CommandManager(fixture.Config, "created");
        Check.That(manager.New(), "new command creates scaffold");
        Check.That(!Directory.Exists(Path.Combine(manager.PwdProject, "obj")), "scaffold excludes prior build cache");
        var output = Path.Combine(fixture.Root, "published");
        var result = await Dotnet("publish", Path.Combine(manager.PwdProject, "created.csproj"), "-c", "Release", "-r", "win-x86", "--self-contained", "false", "-p:PublishAot=false", "-o", output, "-v", "quiet");
        Check.That(result.Success, "created project publishes: " + result.Output + result.Error);
        VerifyPayload(output);
    }

    private static async Task TestPublish()
    {
        using var fixture = new BuildRegression.Fixture();
        var output = Path.Combine(fixture.Root, "test-published");
        var result = await Dotnet("publish", Path.Combine(CompilationTest.Repository, "Projects/test/test.csproj"), "-c", "Release", "-r", "win-x86", "--self-contained", "false", "-p:PublishAot=false", "-o", output, "-v", "quiet");
        Check.That(result.Success, "test JIT publish: " + result.Output + result.Error);
        VerifyPayload(output);
    }

    /// <summary>
    /// 以 Release 地图构建（Run.cs）的 AOT 参数还原并编译 test。命令行 PublishAot 是全局属性，会传到生成器项目；
    /// 宿主仅验证还原和编译；完整 publish 含 NativeAOT 链接，放到有 C++ 工具链的独立验收。
    /// </summary>
    private static async Task AotRestoreBuild()
    {
        using var fixture = new BuildRegression.Fixture();
        var exclude = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "obj", ".git", ".temp", ".build" };
        foreach (var directory in new[] { "War3Frame", "War3Frame.Generator", "Projects/test" })
            DirectoryExtensions.CopyDir(Path.Combine(CompilationTest.Repository, directory), Path.Combine(fixture.Root, directory), exclude);
        var result = await Dotnet("build", Path.Combine(fixture.Root, "Projects/test/test.csproj"), "-c", "Release", "-r", "win-x86", "--self-contained", "true", "-p:PublishAot=true", "-v", "quiet");
        Check.That(result.Success, "AOT restore and compile: " + result.Output + result.Error);
    }

    private static void VerifyPayload(string output)
    {
        foreach (var file in new[] { "project.dll", "project.deps.json", "project.runtimeconfig.json", "War3Frame.dll", "Friflo.Engine.ECS.dll" })
            Check.That(File.Exists(Path.Combine(output, file)), "payload file " + file);
        using var stream = File.OpenRead(Path.Combine(output, "project.dll"));
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        var entry = metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Single(t => metadata.GetString(t.Namespace) == "War3Frame" && metadata.GetString(t.Name) == "Bootstrap");
        var method = entry.GetMethods().Select(metadata.GetMethodDefinition)
            .Single(m => metadata.GetString(m.Name) == "BridgeMain");
        Check.That(method.Attributes.HasFlag(MethodAttributes.Public) && method.Attributes.HasFlag(MethodAttributes.Static), "bridge entry exists without invoking native functions");
        Check.That(metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Any(t => metadata.GetString(t.Namespace) == "War3Frame.Generated" && metadata.GetString(t.Name) == "ProjectTemplateRegistration"), "project registrar is emitted in actual payload");
    }

    private static async Task ModelFormat()
    {
        using var fixture = new BuildRegression.Fixture();
        var project = Path.Combine(CompilationTest.Repository, "ModelFormat/ModelFormat.csproj");
        var build = await Dotnet("build", project, "-c", "Release", "-v", "quiet");
        Check.That(build.Success, "ModelFormat build: " + build.Output + build.Error);
        var executable = Path.Combine(CompilationTest.Repository, "ModelFormat/bin/Release/net10.0-windows/win-x64/ModelFormat.dll");
        var source = Path.Combine(fixture.Root, "input-models");
        Directory.CreateDirectory(source);
        var file = Path.Combine(source, "example.mdx");
        new MDX().SaveTo(file);
        var before = File.ReadAllBytes(file);
        var result = await Dotnet(executable, source);
        Check.That(result.Success && File.Exists(Path.Combine(source + "_Format", "example", "example.mdx")), "formatter honors provided input and exits: " + result.Output + result.Error);
        Check.That(File.ReadAllBytes(file).SequenceEqual(before), "formatter leaves original model unchanged");
        Check.That((await Dotnet(executable)).ExitCode == 1, "missing argument is a failure");
        Check.That((await Dotnet(executable, Path.GetPathRoot(source)!)).ExitCode == 1, "filesystem root has no sibling output and is rejected before conversion");
        BuildRegression.Fixture.Write(Path.Combine(source, "broken.mdx"), "invalid model");
        Check.That((await Dotnet(executable, source)).ExitCode == 1, "conversion failure reaches exit code");
    }
}
