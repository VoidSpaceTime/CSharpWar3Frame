using System.Diagnostics;
using System.Text.RegularExpressions;
using Serilog;
using War3FrameBuild.Execution;
using War3FrameBuild.Extension;

namespace War3FrameBuild.CommandManager;

public partial class CommandManager
{
    private static readonly Regex ModulePathRegex = new(@"string ModulePath = [^\r\n]*", RegexOptions.Compiled);
    private static readonly Regex ModuleNameRegex = new(@"string ModuleName = [^\r\n]*", RegexOptions.Compiled);
    // 兼容历史 `bool` 写法；Jass 只有 `boolean`，改写结果统一输出 `boolean`。
    private static readonly Regex IsNativeRegex = new(@"\bbool(?:ean)? IsNative = [^\r\n]*", RegexOptions.Compiled);

    internal async Task<bool> ExecuteAsync(ProcessRequest request, CancellationToken cancellationToken = default)
    {
        var result = await ProcessRunner.RunAsync(request, cancellationToken).ConfigureAwait(false);
        if (result.Canceled)
        {
            Log.Warning("{Tool} 已取消", request.FileName);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(result.Output)) Log.Debug("{Output}", result.Output);
        if (!result.Success) Log.Error("{Tool} 失败，exit={ExitCode}: {Error}", request.FileName, result.ExitCode, result.Error);
        else if (!string.IsNullOrWhiteSpace(result.Error)) Log.Warning("{Error}", result.Error);
        return result.Success;
    }

    private bool StartW3XToLni(string[] args)
        => ExecuteAsync(new ProcessRequest(Path.Combine(Config.W3x2lni, "w2l.exe"), args)).GetAwaiter().GetResult();

    internal async Task<bool> PackMapAsync(string source, string destination, string mode, CancellationToken cancellationToken = default)
    {
        var staging = await CreatePackedMapAsync(source, destination, mode, cancellationToken).ConfigureAwait(false);
        if (staging == null) return false;
        try { File.Move(staging, destination, overwrite: true); return true; }
        finally { if (File.Exists(staging)) File.Delete(staging); }
    }

    private async Task<string?> CreatePackedMapAsync(string source, string destination, string mode, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        // 最终地图同目录暂存；工具失败或未生成产物时，既有地图保持可用。
        var staging = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetFileNameWithoutExtension(destination) + "." + Guid.NewGuid().ToString("N") + ".w3x");
        var ready = false;
        try
        {
            if (!await ExecuteAsync(new ProcessRequest(Path.Combine(Config.W3x2lni, "w2l.exe"),
                    [mode, source, staging, "-ydwe", Config.We]), cancellationToken).ConfigureAwait(false)) return null;
            if (!File.Exists(staging) || new FileInfo(staging).Length == 0)
            {
                Log.Error("打包工具未生成有效地图: {Path}", staging);
                return null;
            }
            ready = true;
            return staging;
        }
        finally { if (!ready && File.Exists(staging)) File.Delete(staging); }
    }

    private bool PrepareMap(bool cacheHit)
    {
        if (string.IsNullOrWhiteSpace(ProjectName) || !File.Exists(Path.Combine(PwdProject, ProjectName + ".csproj")))
            throw new FileNotFoundException("项目文件不存在", PwdProject);
        SyncW3xFile(cacheHit);
        if (!cacheHit)
        {
            Directory.CreateDirectory(WorkingBuildPath);
            foreach (var folder in new[] { "map", "table", "resource" })
                DirectoryExtensions.SyncDirectory(Path.Combine(TempProjectBuildPath, folder), Path.Combine(WorkingBuildPath, folder));
            DirectoryExtensions.CopyDir(Path.Combine(TempProjectBuildPath, "w3x2lni"), Path.Combine(WorkingBuildPath, "w3x2lni"));
            File.Copy(Path.Combine(TempProjectBuildPath, ".w3x"), Path.Combine(WorkingBuildPath, ".w3x"), true);
            DirectoryExtensions.CopyDir(Path.Combine(Template, "lni", "assets", "UI"), Path.Combine(WorkingBuildPath, "map", "UI"));
        }
        // Callback 依赖绝对构建目录，缓存构建也必须核对当前模式和路径。
        if (!ProcessCallback()) return false;
        var assets = Path.Combine(PwdProject, "Assets");
        SupplementAssetsPackPath(Directory.Exists(assets) ? Directory.GetFiles(assets, "*.cs", SearchOption.AllDirectories) : []);
        return true;
    }

    private bool ProcessCallback()
    {
        var mapDir = Path.Combine(WorkingBuildPath, "map");
        var source = Path.Combine(PwdProject, "w3x", "map", "callback");
        if (!File.Exists(source)) source = Path.Combine(Template, "callback");
        if (!File.Exists(source)) { Log.Error("Callback文件丢失"); return false; }
        var content = File.ReadAllText(source);
        var declarations = new (Regex Pattern, string Name, string Expected)[]
        {
            (ModulePathRegex, "ModulePath", "string ModulePath = \"<构建目录>\""),
            (ModuleNameRegex, "ModuleName", "string ModuleName = \"project.dll\""),
            (IsNativeRegex, "IsNative", "boolean IsNative = false")
        };
        var missing = declarations.Where(item => !item.Pattern.IsMatch(content))
            .Select(item => $"缺少 {item.Name} 声明，期望：{item.Expected}").ToList();
        if (missing.Count > 0)
            throw new InvalidDataException($"callback {string.Join("；", missing)}（{source}）");
        Directory.CreateDirectory(Path.Combine(BuildDstPath, "map"));
        var escapedPath = NativePath.Shorten(Path.GetFullPath(Path.Combine(BuildDstPath, "map"))).Replace("\\", "\\\\");
        content = ModulePathRegex.Replace(content, _ => "string ModulePath = \"" + escapedPath + "\"");
        content = ModuleNameRegex.Replace(content, _ => "string ModuleName = \"" + (BuildMode == BuildModeEnum.Release ? "project.dll" : "BridgeToJIT.dll") + "\"");
        content = IsNativeRegex.Replace(content, _ => "boolean IsNative = " + (BuildMode == BuildModeEnum.Release ? "true" : "false"));
        Directory.CreateDirectory(mapDir);
        File.WriteAllText(Path.Combine(mapDir, "callback"), content);
        return true;
    }

    private async Task<bool> PublishProject(CancellationToken cancellationToken)
    {
        var mapDir = Path.Combine(WorkingBuildPath, "map");
        var isNative = BuildMode == BuildModeEnum.Release;
        var arguments = new List<string>
        {
            "publish", Path.Combine(PwdProject, ProjectName + ".csproj"), "-c", "Release", "-r", "win-x86",
            "-o", EscapePublishPath(mapDir)
        };
        arguments.Add("-p:CustomBeforeDirectoryBuildTargets=" + EscapePublishPath(GeneratedAssetsTargetsPath));
        if (isNative) arguments.AddRange(["--self-contained", "true", "-p:PublishAot=true", "-p:DebugType=None", "-p:DebugSymbols=false"]);
        else arguments.AddRange(["--self-contained", "false", "-p:PublishAot=false"]);
        // 删除旧 payload，防止工具成功退出但未输出时把旧 DLL 判成新产物。
        foreach (var name in new[] { "project.dll", "project.deps.json", "project.runtimeconfig.json" })
        {
            var path = Path.Combine(mapDir, name);
            if (File.Exists(path)) File.Delete(path);
        }
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        if (!await ExecuteAsync(new ProcessRequest(dotnet, arguments, Config.Pwd, TimeSpan.FromMinutes(15)), cancellationToken).ConfigureAwait(false)) return false;
        var required = isNative ? new[] { "project.dll" } : new[] { "project.dll", "project.deps.json", "project.runtimeconfig.json" };
        foreach (var file in required)
            if (!File.Exists(Path.Combine(mapDir, file)) || new FileInfo(Path.Combine(mapDir, file)).Length == 0)
            { Log.Error("Publish 产物缺失: {File}", file); return false; }
        if (!isNative)
        {
            // JIT 只接受完整的 Release 桥四件套：本地优先，缺失时整组回退 Template，绝不混搭或复制 Debug。
            var bridgeBuildDir = Path.Combine(Config.Pwd, "BridgeToJIT", ".build", "Release");
            var bridgeFiles = new[] { "BridgeToJIT.dll", "BridgeToJIT.runtimeconfig.json", "BridgeToJIT.deps.json", "Ijwhost.dll" };
            var source = HasCompleteBridge(bridgeBuildDir, bridgeFiles) ? bridgeBuildDir : Template;
            if (!HasCompleteBridge(source, bridgeFiles))
            { Log.Error("完整 Release BridgeToJIT 产物未找到: {Release} 或 {Template}", bridgeBuildDir, Template); return false; }
            foreach (var file in bridgeFiles) File.Copy(Path.Combine(source, file), Path.Combine(mapDir, file), true);
        }
        return true;
    }

    /// <summary>桥的文件必须同源且非空，半成品不能覆盖完整模板。</summary>
    private static bool HasCompleteBridge(string directory, string[] files) => files.All(name =>
    {
        var file = new FileInfo(Path.Combine(directory, name));
        return file.Exists && file.Length > 0;
    });

    /// <summary>转义进入 MSBuild 属性的发布路径，保留字面百分号与属性分隔符。</summary>
    private static string EscapePublishPath(string path) =>
        path.Replace("%", "%25").Replace(";", "%3B").Replace(",", "%2C");

    /// <summary>无 YDWEConfig.exe 时直接拉起 war3.exe；此模式不接管退出、不读取输出。</summary>
    internal bool UsesDirectClientLaunch => !File.Exists(Path.Combine(Config.We, "bin", "YDWEConfig.exe"));

    /// <summary>额外启动指定数量的客户端，每次启动只执行一次；不会结束已有客户端。</summary>
    public async Task<bool> LaunchAdditionalAsync(int count, string? map = null, CancellationToken cancellationToken = default)
    {
        if (count <= 0) { Log.Error("多开数量必须大于 0"); return false; }
        var launcher = Path.Combine(Config.We, "bin", "YDWEConfig.exe");
        var game = Path.Combine(Config.War3, "war3.exe");
        var direct = !File.Exists(launcher);
        if (!File.Exists(game) || map != null && !File.Exists(map))
        { Log.Error("游戏或地图文件不存在"); return false; }
        if (direct)
        {
            if (map == null) { Log.Error("直接启动模式必须提供地图路径"); return false; }
            Log.Information("未找到 YDWEConfig.exe，直接启动 {Game}", game);
        }
        var processName = Path.GetFileNameWithoutExtension(game);
        for (var i = 0; i < count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (direct)
            {
                if (!LaunchDetached(game, map!)) return false;
                if (i + 1 < count) await Task.Delay(LaunchInterval, cancellationToken).ConfigureAwait(false);
                continue;
            }
            var args = new List<string> { "-launchwar3", game, "-window" };
            if (map != null) args.AddRange(["-loadfile", map]);
            var before = ClientProcessIds(processName);
            var request = new ProcessRequest(launcher, args, Config.We, TimeSpan.FromSeconds(30),
                CleanupScope: ProcessCleanupScope.ProcessOnly);
            var result = await ProcessRunner.RunAsync(request, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(result.Output)) Log.Debug("{Output}", result.Output);
            // YDWEConfig -launchwar3 的退出码不是启动契约：成功拉起后仍可能返回非零（KKWE 实测 42704）。
            var started = result.ExitCode == 0
                || await WaitForNewClientAsync(processName, before, cancellationToken).ConfigureAwait(false);
            if (!started)
            {
                Log.Error("{Tool} 未拉起新客户端，exit={ExitCode}: {Error}", launcher, result.ExitCode, result.Error);
                return false;
            }
            if (result.ExitCode != 0)
                Log.Warning("启动器退出码 {ExitCode}，已由新客户端进程确认启动: {Error}", result.ExitCode, result.Error);
            if (i + 1 < count) await Task.Delay(LaunchInterval, cancellationToken).ConfigureAwait(false);
        }
        return true;
    }

    /// <summary>直接启动客户端：只确认进程创建成功，不等待退出。</summary>
    private static bool LaunchDetached(string game, string map)
    {
        try
        {
            Process.Start(new ProcessStartInfo(game)
            {
                Arguments = "-window -loadfile \"" + map + "\"",
                WorkingDirectory = Path.GetDirectoryName(game)!,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception exception)
        {
            Log.Error(exception, "启动客户端失败: {Message}", exception.Message);
            return false;
        }
    }

    /// <summary>等待启动器拉起新客户端；探针不可核实时按已发起处理，避免把无法验证误判为失败。</summary>
    private async Task<bool> WaitForNewClientAsync(string processName, IReadOnlySet<int>? before, CancellationToken cancellationToken)
    {
        if (before == null) return UnverifiableClient(processName);
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var current = ClientProcessIds(processName);
            if (current == null) return UnverifiableClient(processName);
            if (current.Any(id => !before.Contains(id))) return true;
            if (watch.Elapsed >= LaunchVerifyTimeout) return false;
            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>进程快照不可用时的保守结论：启动请求已经发出，不因无法核实而失败。</summary>
    private static bool UnverifiableClient(string processName)
    {
        Log.Warning("无法核验客户端进程 {Process}，按启动器已发起处理", processName);
        return true;
    }

    public async Task<bool> Run(bool isCache, bool noTest, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            // 校验工作目录位于配置的临时根内，再创建独立工作区。
            ResourcePath(Temp, Path.GetRelativePath(Temp, BuildDstPath));
            using var workspace = new BuildWorkspace(BuildDstPath, isCache);
            _workingBuildPath = workspace.WorkingDirectory;
            // 请求缓存但关键地图输入不完整时，按实际 cache miss 走完整输入准备路径。
            if (!PrepareMap(workspace.CacheHit)) return false;
            if (!await PublishProject(cancellationToken).ConfigureAwait(false)) return false;
            var map = Path.Combine(Config.War3, "Maps", "Test", ProjectName + ".w3x");
            var stagedMap = await CreatePackedMapAsync(WorkingBuildPath, map, "obj", cancellationToken).ConfigureAwait(false);
            if (stagedMap == null) return false;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                workspace.Commit(stagedMap, map);
            }
            finally { if (File.Exists(stagedMap)) File.Delete(stagedMap); }
            return noTest || await LaunchAdditionalAsync(1, map, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "构建/运行失败: {Message}", exception.Message);
            return false;
        }
        finally { _workingBuildPath = null; }
    }
}
