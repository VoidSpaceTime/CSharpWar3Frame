using FastMDX;
using War3FrameBuild.CommandManager;
using War3FrameBuild.Execution;
using War3FrameBuild.Extension;

namespace War3Frame.Regression;

/// <summary>资源解析、贴图复制与模型工具的资源专项回归。</summary>
internal static class BuildResourceRegression
{
    /// <summary>注册资源定位、共享贴图和模型格式验证。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("build", "resource-extensionless-and-pickpath", AssetResolutionAndPickPath));
        tests.Add(new("build", "resource-shared-textures-and-text-mdl", SharedTexturesAndTextMdl));
        tests.Add(new("build", "model-format-text-mdl", ModelFormatTextMdl));
    }

    /// <summary>验证无扩展名候选、实际扩展名 pickPath、project 资源和原生 .mdl 约定。</summary>
    private static void AssetResolutionAndPickPath()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        var assets = fixture.Config.Assets;

        WriteModel(Path.Combine(assets, "war3mapModel", "buff", "Echo.mdx"));
        BuildRegression.Fixture.Write(Path.Combine(assets, "war3mapModel", "buff", "Echo.mdl"), "Version { FormatVersion 800, }");
        BuildRegression.Fixture.Write(Path.Combine(assets, "war3mapImage", "icon", "Both.tga"), "tga");
        BuildRegression.Fixture.Write(Path.Combine(assets, "war3mapImage", "icon", "Both.blp"), "blp");
        BuildRegression.Fixture.Write(Path.Combine(assets, "war3mapImage", "icon", "OnlyBlp.blp"), "blp-only");
        WriteModel(Path.Combine(assets, "war3mapModel", "buff", "Legacy.mdl"));
        WriteModel(Path.Combine(manager.PwdProject, "w3x", "resource", "custom", "ProjectModel.mdx"));

        var source = Path.Combine(manager.PwdProject, "Assets", "ResourceManifest.cs");
        const string content = """
            using War3Frame;
            public static class ResourceManifest {
                public static Assets Create() {
                    var assets = new Assets();
                    assets.AddModel("buff/Echo");
                    assets.AddImage("icon/Both");
                    assets.AddImage("icon/OnlyBlp");
                    assets.AddModel("buff/Legacy");
                    assets.AddModel("buff/Echo", "explicit", "custom\\Echo.mdx");
                    assets.AddModel("custom/ProjectModel");
                    assets.AddModel("units\\Human\\Footman\\Footman.mdx");
                    return assets;
                }
            }
            """;
        BuildRegression.Fixture.Write(source, content);
        manager.SupplementAssetsPackPath([source]);
        var generated = File.ReadAllText(Path.Combine(manager.BuildDstPath, "generated", "Assets", "ResourceManifest.cs"));
        Check.That(generated.Contains("\"war3mapModel\\\\buff\\\\Echo.mdx\""), "extensionless model prefers supported .mdx over text .mdl: " + generated);
        Check.That(generated.Contains("\"war3mapImage\\\\icon\\\\Both.tga\""), "extensionless image prefers first candidate tga: " + generated);
        Check.That(generated.Contains("\"war3mapImage\\\\icon\\\\OnlyBlp.blp\""), "extensionless image tries next candidate blp: " + generated);
        Check.That(generated.Contains("\"war3mapModel\\\\buff\\\\Legacy.mdl\""), "binary MDX named .mdl remains accepted: " + generated);
        Check.That(generated.Contains("\"custom\\\\Echo.mdx\""), "explicit pickPath is preserved: " + generated);
        Check.That(generated.Contains("\"custom\\\\ProjectModel.mdx\""), "project resource extensionless keeps actual extension: " + generated);
        Check.That(generated.Contains("\"units\\\\Human\\\\Footman\\\\Footman.mdl\""), "native model keeps War3 .mdl pickPath: " + generated);
        var working = Path.Combine(manager.BuildDstPath, "resource");
        Check.That(File.Exists(Path.Combine(working, "war3mapModel", "buff", "Echo.mdx")), "actual Echo.mdx copied");
        Check.That(File.Exists(Path.Combine(working, "war3mapImage", "icon", "OnlyBlp.blp")), "fallback .blp copied");
        Check.That(File.Exists(Path.Combine(working, "custom", "ProjectModel.mdx")), "project w3x resource copied with actual extension");
        var prefixed = manager.AnalysisFile("model", "resource/custom/ProjectModel", true);
        Check.That(prefixed.status && prefixed.pickPath == "custom\\ProjectModel.mdx", "resource prefix is stripped from project pickPath");
    }

    /// <summary>用 Echo 命名的模型夹具验证公共贴图归档路径、本地贴图兼容与文本 MDL 拒绝。</summary>
    private static void SharedTexturesAndTextMdl()
    {
        using var fixture = new BuildRegression.Fixture();
        var manager = fixture.Manager;
        var assets = fixture.Config.Assets;
        var smoke = "smoke-bytes"u8.ToArray();
        var ribbon = "ribbon-bytes"u8.ToArray();
        var legacyTexture = "legacy-local-bytes"u8.ToArray();
        var modelPath = Path.Combine(assets, "war3mapModel", "buff", "Echo.mdx");
        WriteModel(modelPath, "war3mapTextures/eff_echo_SmokeA2.blp", "war3mapTextures/eff_echo_RibbonNE2W.blp");
        WriteBytes(Path.Combine(assets, "war3mapTextures", "eff_echo_SmokeA2.blp"), smoke);
        WriteBytes(Path.Combine(assets, "war3mapTextures", "eff_echo_RibbonNE2W.blp"), ribbon);
        WriteModel(Path.Combine(assets, "war3mapModel", "buff", "Legacy.mdx"), "local.blp");
        WriteBytes(Path.Combine(assets, "war3mapModel", "buff", "local.blp"), legacyTexture);
        WriteModel(Path.Combine(manager.PwdProject, "w3x", "resource", "custom", "ProjectModel.mdx"), "war3mapTextures/eff_echo_SmokeA2.blp");

        var echo = manager.AnalysisFile("model", "buff/Echo", false);
        Check.That(echo.status && !echo.isWar3 && echo.pickPath == "war3mapModel\\buff\\Echo.mdx", "extensionless Echo resolves actual .mdx");
        var working = Path.Combine(manager.BuildDstPath, "resource");
        Check.That(File.Exists(Path.Combine(working, "war3mapModel", "buff", "Echo.mdx")), "Echo model copied");
        var copiedSmoke = Path.Combine(working, "war3mapTextures", "eff_echo_SmokeA2.blp");
        Check.That(File.Exists(copiedSmoke) && File.ReadAllBytes(copiedSmoke).SequenceEqual(smoke), "shared texture copied to archive path");
        Check.That(File.Exists(Path.Combine(working, "war3mapTextures", "eff_echo_RibbonNE2W.blp")), "second shared texture copied to archive path");
        Check.That(!File.Exists(Path.Combine(working, "war3mapModel", "buff", "war3mapTextures", "eff_echo_SmokeA2.blp")),
            "shared texture is not nested under model folder");

        manager.AnalysisFile("model", "buff/Legacy", false);
        var copiedLocal = Path.Combine(working, "war3mapModel", "buff", "local.blp");
        Check.That(File.Exists(copiedLocal) && File.ReadAllBytes(copiedLocal).SequenceEqual(legacyTexture), "legacy local texture copied next to model");

        Directory.Delete(Path.Combine(working, "war3mapTextures"), true);
        var project = manager.AnalysisFile("model", "custom/ProjectModel", false);
        Check.That(project.status && project.pickPath == "custom\\ProjectModel.mdx", "project model resolves actual extension");
        Check.That(File.Exists(copiedSmoke), "project model falls back to public asset texture root");

        var directTarget = Path.Combine(fixture.Root, "direct", "resource", "war3mapModel", "buff");
        Directory.CreateDirectory(directTarget);
        Check.That(CommandManager.CopyTexturesToResourceSync(modelPath, directTarget), "direct texture copy succeeds");
        Check.That(File.Exists(Path.Combine(fixture.Root, "direct", "resource", "war3mapTextures", "eff_echo_SmokeA2.blp")),
            "direct copy derives resource root from war3mapModel parent");

        var customSmoke = "map-specific-texture"u8.ToArray();
        WriteBytes(Path.Combine(manager.PwdProject, "w3x", "resource", "war3mapTextures", "eff_echo_SmokeA2.blp"), customSmoke);
        manager.AnalysisFile("model", "buff/Echo", false);
        Check.That(File.ReadAllBytes(copiedSmoke).SequenceEqual(customSmoke), "a map-specific texture wins over the shared path");

        var textPath = Path.Combine(assets, "war3mapModel", "buff", "TextModel.mdl");
        const string textContent = """
            Version { FormatVersion 800, }
            Model "TextModel" {
                MinimumExtent { -1, -1, -1 },
                MaximumExtent { 1, 1, 1 },
                BoundsRadius 1,
            }
            Textures 1 {
                Bitmap { Image "war3mapTextures\eff_echo_SmokeA2.blp", }
            }
            """;
        File.WriteAllText(textPath, textContent);
        var text = manager.AnalysisFile("model", "buff/TextModel.mdl", false);
        Check.That(text.status && !text.isWar3 && text.pickPath == "war3mapModel\\buff\\TextModel.mdx",
            "text MDL is converted to an .mdx pickPath");
        var converted = Path.Combine(working, "war3mapModel", "buff", "TextModel.mdx");
        Check.That(File.Exists(converted) && File.ReadAllBytes(converted).AsSpan(0, 4).SequenceEqual("MDLX"u8),
            "converted text MDL is written as binary MDX");
        Check.That(File.ReadAllText(textPath) == textContent,
            "converting text MDL leaves the source .mdl unchanged");
        var manifest = Path.Combine(manager.PwdProject, "Assets", "TextMdl.cs");
        BuildRegression.Fixture.Write(manifest, """
            using War3Frame;
            public static class TextMdlManifest {
                public static Assets Create() { var a = new Assets(); a.AddModel("buff/TextModel.mdl"); return a; }
            }
            """);
        manager.SupplementAssetsPackPath([manifest]);
        var generatedText = File.ReadAllText(Path.Combine(manager.BuildDstPath, "generated", "Assets", "TextMdl.cs"));
        Check.That(generatedText.Contains("war3mapModel\\\\buff\\\\TextModel.mdx"), "asset manifest points at converted .mdx");
    }

    /// <summary>隔离构建并运行 ModelFormat，验证文本 .mdl 诊断且二进制 MDX 改名 .mdl 仍可处理。</summary>
    private static async Task ModelFormatTextMdl()
    {
        var root = Path.Combine(Path.GetTempPath(), "War3Frame-modeltool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "obj" };
            DirectoryExtensions.CopyDir(Path.Combine(CompilationTest.Repository, "FastMDX"), Path.Combine(root, "FastMDX"), ignored);
            DirectoryExtensions.CopyDir(Path.Combine(CompilationTest.Repository, "ModelFormat"), Path.Combine(root, "ModelFormat"), ignored);
            var runner = new ProcessRunner();
            var build = await runner.RunAsync(new ProcessRequest(BuildRegression.Dotnet,
                ["build", Path.Combine(root, "ModelFormat", "ModelFormat.csproj"), "-c", "Release", "-v", "quiet"],
                root, TimeSpan.FromMinutes(2)));
            Check.That(build.Success, "isolated ModelFormat build: " + build.Output + build.Error);
            var executable = Path.Combine(root, "ModelFormat", "bin", "Release", "net10.0-windows", "win-x64", "ModelFormat.dll");
            Check.That(File.Exists(executable), "ModelFormat artifact exists at " + executable);

            var textInput = Path.Combine(root, "text-input");
            const string textSource = """
                Version { FormatVersion 800, }
                Model "Text" { BlendTime 150, }
                Textures 1 { Bitmap { Image "", } }
                """;
            var textFile = Path.Combine(textInput, "text.mdl");
            BuildRegression.Fixture.Write(textFile, textSource);
            var textResult = await runner.RunAsync(new ProcessRequest(BuildRegression.Dotnet, [executable, textInput], root, TimeSpan.FromSeconds(30)));
            Check.That(textResult.Success && File.Exists(Path.Combine(textInput + "_Format", "text", "text.mdx")),
                "text MDL converts to output .mdx: " + textResult.Output + textResult.Error);
            Check.That(File.ReadAllText(textFile) == textSource, "ModelFormat leaves text MDL source unchanged");

            var badInput = Path.Combine(root, "bad-input");
            BuildRegression.Fixture.Write(Path.Combine(badInput, "bad.mdl"), "Version { FormatVersion 900, } Model \"Bad\" { }");
            var badResult = await runner.RunAsync(new ProcessRequest(BuildRegression.Dotnet, [executable, badInput], root, TimeSpan.FromSeconds(30)));
            Check.That(!badResult.Success && badResult.Error.Contains("FormatVersion")
                && !Directory.Exists(Path.Combine(badInput + "_Format", "bad")),
                "unsupported text MDL version fails without partial output: " + badResult.Output + badResult.Error);

            var binaryInput = Path.Combine(root, "binary-input");
            Directory.CreateDirectory(binaryInput);
            var binaryFile = Path.Combine(binaryInput, "legacy.mdl");
            new MDX().SaveTo(binaryFile);
            var binaryResult = await runner.RunAsync(new ProcessRequest(BuildRegression.Dotnet, [executable, binaryInput], root, TimeSpan.FromSeconds(30)));
            Check.That(binaryResult.Success && File.Exists(Path.Combine(binaryInput + "_Format", "legacy", "legacy.mdl")),
                "binary MDX named .mdl remains accepted: " + binaryResult.Output + binaryResult.Error);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    /// <summary>写出带非替换贴图引用的最小 MDX 模型。</summary>
    private static void WriteModel(string path, params string[] textures)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var model = new MDX();
        if (textures.Length > 0)
            model.Textures = textures.Select(name => new Texture { ReplaceableId = 0, Name = name }).ToArray();
        model.SaveTo(path);
    }

    /// <summary>写出二进制测试贴图数据。</summary>
    private static void WriteBytes(string path, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }
}
