using FastMDX;
using IniParser;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NAudio.Wave;
using Serilog;
using War3FrameBuild.Extension;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace War3FrameBuild.CommandManager;

public partial class CommandManager
{
    public readonly Dictionary<string, (string Path, string Name, List<string> Extention)> AssetsTypes = new()
    {
        ["image"] = ("war3mapImage", "Image", [".tga", ".blp"]),
        ["model"] = ("war3mapModel", "Model", [".mdx", ".mdl"]),
        ["bgm"] = ("war3mapBgm", "Bgm", [".mp3", ".wav"]),
        ["vcm"] = ("war3mapVoice", "Vcm", [".mp3", ".wav"]),
        ["v3d"] = ("war3mapVoice", "V3d", [".mp3", ".wav"]),
        ["vwp"] = ("war3mapVwp", "Vwp", [".yaml"]),
        ["vwp-voice"] = ("war3mapVoice", "Vwp", [".mp3", ".wav"])
    };

    internal static string ResourcePath(string root, string relative)
    {
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(fullRoot, relative));
        if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("资源路径超出目标目录: " + relative);
        return full;
    }

    private static void CopyRequired(string source, string destination)
    {
        if (!File.Exists(source)) throw new FileNotFoundException("资源文件不存在", source);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, true);
    }

    /// <summary>解析自定义或原生资源；无扩展名时按类别候选顺序查找并保留实际扩展名。</summary>
    public (bool status, bool isWar3, string pickPath, string sourcePath) AnalysisFile(string kind, string path, bool skipDetect)
    {
        if (!AssetsTypes.TryGetValue(kind, out var support)) throw new ArgumentException("未知资源类型", nameof(kind));
        var relative = path.Replace('/', '\\');
        var extensionless = Path.GetExtension(relative).Length == 0;
        string[] candidates = extensionless
            ? support.Extention.Select(extension => Path.ChangeExtension(relative, extension)!).ToArray()
            : [relative];
        var assetRoot = Path.Combine(Config.Assets, support.Path);
        var resourceRoot = Path.Combine(PwdProject, "w3x", "resource");
        var workingResourceRoot = Path.Combine(WorkingBuildPath, "resource");
        var lastSource = "";
        foreach (var candidate in candidates)
        {
            var source = ResourcePath(assetRoot, candidate);
            if (!File.Exists(source)) continue;
            var pick = Path.Combine(support.Path, candidate);
            if (kind == "model" && MdlTextReader.IsTextMdl(source))
                pick = Path.ChangeExtension(pick, ".mdx");
            if (!skipDetect)
                StageResource(kind, source, pick, workingResourceRoot, resourceRoot);
            return (true, false, pick, source);
        }
        foreach (var candidate in candidates)
        {
            var resourceRelative = candidate.StartsWith("resource\\", StringComparison.OrdinalIgnoreCase) ? candidate[9..] : candidate;
            var source = ResourcePath(resourceRoot, resourceRelative);
            lastSource = source;
            if (!File.Exists(source)) continue;
            if (kind == "model" && MdlTextReader.IsTextMdl(source))
                resourceRelative = Path.ChangeExtension(resourceRelative, ".mdx");
            if (!skipDetect)
                StageResource(kind, source, resourceRelative, workingResourceRoot, resourceRoot, Config.Assets);
            return (true, false, resourceRelative, source);
        }
        var nativeRelative = extensionless && kind == "model" ? Path.ChangeExtension(relative, ".mdl") : candidates[0];
        var nativeRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "units", "buildings", "abilities", "doodads", "replaceabletextures", "ui", "glues", "textures", "sound", "environment", "terrainart", "splats", "scripts", "objects", "sharedmodels" };
        return nativeRoots.Contains(nativeRelative.Split('\\')[0]) ? (true, true, nativeRelative, "") : (false, false, "", lastSource);
    }

    /// <summary>验证模型后再复制资源，并按模型引用补齐可用的贴图。</summary>
    private static void StageResource(string kind, string source, string pickPath, string resourceRoot,
        string projectResourceRoot, params string?[] fallbackRoots)
    {
        var destination = ResourcePath(resourceRoot, pickPath);
        MDX? model = null;
        if (kind == "model" && Path.GetExtension(source).ToLowerInvariant() is ".mdl" or ".mdx")
        {
            if (MdlTextReader.IsTextMdl(source))
            {
                model = MdlTextReader.Read(source);
                WriteModel(model, destination);
                CopyModelTextures(model, source, Path.GetDirectoryName(destination)!, resourceRoot, projectResourceRoot, fallbackRoots);
                return;
            }
            model = new MDX(source);
        }
        CopyRequired(source, destination);
        if (model != null)
            CopyModelTextures(model, source, Path.GetDirectoryName(destination)!, resourceRoot, projectResourceRoot, fallbackRoots);
    }

    /// <summary>以临时文件写出模型，避免转换或写入失败时留下半成品。</summary>
    private static void WriteModel(MDX model, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            model.SaveTo(temporary);
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    internal void InstallTerrain(string name, string destination)
    {
        if (name.Length == 0) return;
        var source = ResourcePath(Path.Combine(Config.Assets, "war3mapTerrain"), name);
        foreach (var folder in new[] { "Cliff", "TerrainArt" })
            if (!Directory.Exists(Path.Combine(source, folder))) throw new DirectoryNotFoundException(Path.Combine(source, folder));
        DirectoryExtensions.CopyDir(Path.Combine(source, "Cliff"), Path.Combine(destination, "ReplaceableTextures", "Cliff"));
        DirectoryExtensions.CopyDir(Path.Combine(source, "TerrainArt"), Path.Combine(destination, "TerrainArt"));
    }

    private void InstallSelection(string name)
    {
        var source = ResourcePath(Path.Combine(Config.Assets, "war3mapSelection"), name);
        if (!Directory.Exists(source)) source = Path.Combine(Template, "lni", "assets", "Selection");
        DirectoryExtensions.CopyDir(source, Path.Combine(WorkingBuildPath, "resource", "ReplaceableTextures", "Selection"));
    }

    private void InstallFont(string name)
    {
        var source = name == "default" ? Path.Combine(Template, "lni", "assets", "ARHei2月液晶.ttf")
            : ResourcePath(Path.Combine(Config.Assets, "war3mapFont"), Path.HasExtension(name) ? name : name + ".ttf");
        CopyRequired(source, Path.Combine(WorkingBuildPath, "map", "fonts.ttf"));
    }

    internal void InstallLoading(string name)
    {
        var root = Path.Combine(Config.Assets, "war3MapLoading");
        var directory = ResourcePath(root, name);
        var parts = new List<(string Source, string Destination)>();
        if (Directory.Exists(directory))
        {
            foreach (var part in new[] { "pic", "bc", "bg" })
                parts.Add((Path.Combine(directory, part + ".tga"), "LoadingScreen" + part + ".tga"));
            parts.Add((Path.Combine(Template, "lni", "assets", "LoadingScreenDir.mdx"), "LoadingScreen.mdx"));
        }
        else
        {
            parts.Add((ResourcePath(root, Path.HasExtension(name) ? name : name + ".tga"), "LoadingScreen.tga"));
            parts.Add((Path.Combine(Template, "lni", "assets", "LoadingScreenFile.mdx"), "LoadingScreen.mdx"));
        }
        var iniPath = Path.Combine(WorkingBuildPath, "table", "w3i.ini");
        if (!File.Exists(iniPath)) throw new FileNotFoundException("载入图需要 w3i.ini", iniPath);
        foreach (var part in parts) if (!File.Exists(part.Source)) throw new FileNotFoundException("载入图组件不完整", part.Source);
        var parser = new FileIniDataParser();
        var data = parser.ReadFile(iniPath);
        foreach (var part in parts) CopyRequired(part.Source, Path.Combine(WorkingBuildPath, "resource", "Framework", part.Destination));
        data["载入图"]["路径"] = "Framework\\LoadingScreen.mdx";
        parser.WriteFile(iniPath, data);
    }

    private void InstallPreview(string name)
    {
        if (name.Length == 0) return;
        CopyRequired(ResourcePath(Path.Combine(Config.Assets, "war3mapPreview"), Path.HasExtension(name) ? name : name + ".tga"),
            Path.Combine(WorkingBuildPath, "resource", "war3mapPreview.tga"));
    }

    private void InstallUIKit(string name)
    {
        var directory = ResourcePath(Path.Combine(Config.Assets, "war3mapUI"), name);
        CopyRequired(Path.Combine(directory, "main.fdf"), ResourcePath(Path.Combine(WorkingBuildPath, "map", "UI"), name + ".fdf"));
        var assets = Path.Combine(directory, "assets");
        if (Directory.Exists(assets)) DirectoryExtensions.CopyDir(assets, ResourcePath(Path.Combine(WorkingBuildPath, "resource"), name));
    }

    private ExpressionSyntax BuildVoicePack(string folder)
    {
        var asset = AnalysisFile("vwp", folder, IsSkip);
        if (!asset.status || !File.Exists(asset.sourcePath)) throw new FileNotFoundException("声音包配置不存在", folder);
        var configuration = new DeserializerBuilder().Build().Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(asset.sourcePath));
        if (configuration == null) throw new InvalidDataException("声音包配置为空");
        var entries = configuration.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k =>
            "{ " + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(k.Key, true) + ", new global::System.Collections.Generic.List<(string pickPath, int duration)> { "
            + string.Join(", ", k.Value.Select(p => "(" + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(p, true) + ", " + GetWar3AuidoDuration(p) + ")")) + " } }");
        return SyntaxFactory.ParseExpression("new global::War3Frame.Assets.VwpSound(" + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(folder, true)
            + ", new global::System.Collections.Generic.Dictionary<string, global::System.Collections.Generic.List<(string pickPath, int duration)>> { " + string.Join(", ", entries) + " })");
    }

    public int GetAudioFileDuration(string file)
    {
        if (!File.Exists(file)) throw new FileNotFoundException("音频文件不存在", file);
        using WaveStream reader = Path.GetExtension(file).ToLowerInvariant() switch
        { ".wav" => new WaveFileReader(file), ".mp3" => new Mp3FileReader(file), _ => throw new InvalidDataException("不支持的音频格式: " + file) };
        return (int)reader.TotalTime.TotalMilliseconds;
    }

    public int GetWar3AuidoDuration(string path)
    {
        if (War3SoundsYaml == null)
        {
            var yaml = Path.Combine(Template, "war3sounds.yaml");
            if (!File.Exists(yaml)) throw new FileNotFoundException("原生音频时长配置不存在", yaml);
            War3SoundsYaml = new DeserializerBuilder().WithNamingConvention(UnderscoredNamingConvention.Instance).Build().Deserialize<War3Sounds>(File.ReadAllText(yaml));
        }
        var sound = War3SoundsYaml?.sounds?.FirstOrDefault(s => string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase));
        return sound?.duration ?? throw new InvalidDataException("未配置原生音频时长: " + path);
    }

    /// <summary>复制模型引用的贴图；本地相对贴图沿用模型目录，公共根贴图按归档路径写入资源根。</summary>
    public static bool CopyTexturesToResourceSync(string modelFile, string targetModelFolder)
    {
        if (!File.Exists(modelFile) || !Directory.Exists(targetModelFolder)) return false;
        CopyModelTextures(new MDX(modelFile), modelFile, targetModelFolder,
            FindWar3MapModelResourceRoot(targetModelFolder) ?? targetModelFolder, null, []);
        return true;
    }

    /// <summary>按显式目标资源根和回退根复制贴图，保持旧调用方的默认查找规则。</summary>
    private static void CopyModelTextures(MDX model, string modelFile, string targetModelFolder,
        string targetResourceRoot, string? projectResourceRoot, string?[] fallbackResourceRoots)
    {
        var modelFolder = Path.GetDirectoryName(modelFile)!;
        var resourceRoots = new List<string>();
        var modelRoot = FindWar3MapModelResourceRoot(modelFile);
        if (modelRoot != null) resourceRoots.Add(modelRoot);
        foreach (var root in fallbackResourceRoots)
            if (!string.IsNullOrEmpty(root) && !resourceRoots.Contains(root, StringComparer.OrdinalIgnoreCase))
                resourceRoots.Add(root);
        foreach (var texture in model.Textures ?? [])
        {
            if (texture.ReplaceableId != 0 || string.IsNullOrEmpty(texture.Name)) continue;
            var name = texture.Name.Replace('/', '\\');
            if (projectResourceRoot != null)
            {
                // 项目资源显式指定了归档路径；公共模型的依赖补齐不能覆盖它。
                var projectTexture = ResourcePath(projectResourceRoot, name);
                if (File.Exists(projectTexture))
                {
                    CopyRequired(projectTexture, ResourcePath(targetResourceRoot, name));
                    continue;
                }
            }
            var localSource = ResourcePath(modelFolder, name);
            if (File.Exists(localSource))
            {
                // 旧模型把贴图放在模型同目录下，继续复制到目标模型目录以保持兼容。
                CopyRequired(localSource, ResourcePath(targetModelFolder, name));
                continue;
            }
            string? sharedSource = null;
            foreach (var root in resourceRoots)
            {
                var candidate = ResourcePath(root, name);
                if (!File.Exists(candidate)) continue;
                sharedSource = candidate;
                break;
            }
            // 公共贴图必须按模型引用的归档路径放到资源根，w2l 打包后模型才能找到。
            if (sharedSource != null) CopyRequired(sharedSource, ResourcePath(targetResourceRoot, name));
        }
    }

    /// <summary>从路径上查找 war3mapModel 目录，并返回其父级资源根。</summary>
    private static string? FindWar3MapModelResourceRoot(string path)
    {
        var full = Path.GetFullPath(path);
        var current = Directory.Exists(full)
            ? new DirectoryInfo(Path.TrimEndingDirectorySeparator(full))
            : Directory.GetParent(full);
        for (; current != null; current = current.Parent)
            if (current.Name.Equals("war3mapModel", StringComparison.OrdinalIgnoreCase))
                return current.Parent?.FullName;
        return null;
    }
}
