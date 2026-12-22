using FastMDX;

namespace War3Frame.Regression;

/// <summary>文本 MDL 解析为二进制 MDX 的回归。</summary>
internal static class TextMdlRegression
{
    private const string RichMdl = """
        // rich fixture
        Version { FormatVersion 800, }
        Model "Rich" {
            NumGeosets 1,
            BlendTime 150,
            MinimumExtent { -10, -20, -30 },
            MaximumExtent { 10, 20, 30 },
            BoundsRadius 40,
        }
        Sequences 1 {
            Anim "Stand" {
                Interval { 0, 1000 },
                NonLooping,
                MoveSpeed 1.5,
                Rarity 2,
                MinimumExtent { -1, -2, -3 },
                MaximumExtent { 1, 2, 3 },
                BoundsRadius 4,
            }
        }
        GlobalSequences 1 { Duration 500, }
        Textures 2 {
            Bitmap {
                Image "Textures\White.blp",
                WrapWidth,
                WrapHeight,
                ReplaceableId 0,
            }
            Bitmap { Image "", ReplaceableId 1, }
        }
        Materials 1 {
            Material {
                ConstantColor,
                SortPrimsFarZ,
                PriorityPlane 2,
                Layer {
                    FilterMode Blend,
                    Unshaded,
                    TwoSided,
                    static TextureID 0,
                    static Alpha 0.5,
                }
            }
        }
        TextureAnims 1 {
            TVertexAnim {
                Translation 1 { Linear, 0: { 0, 0, 0 }, }
            }
        }
        Geoset {
            Vertices 3 { { 0, 0, 0 }, { 1, 0, 0 }, { 0, 1, 0 }, }
            Normals 3 { { 0, 0, 1 }, { 0, 0, 1 }, { 0, 0, 1 }, }
            TVertices 3 { { 0, 0 }, { 1, 0 }, { 0, 1 }, }
            VertexGroup { 0, 0, 0, }
            Faces 1 3 { Triangles { { 0, 1, 2 }, } }
            Groups 1 1 { Matrices { 0 }, }
            MinimumExtent { 0, 0, 0 },
            MaximumExtent { 1, 1, 0 },
            BoundsRadius 1,
            Anim {
                MinimumExtent { 0, 0, 0 },
                MaximumExtent { 1, 1, 0 },
                BoundsRadius 2,
            }
            MaterialID 0,
            SelectionGroup 0,
        }
        GeosetAnim {
            DropShadow,
            static Alpha 0.8,
            static Color { 0, 0.5, 1 },
            GeosetId 0,
        }
        Bone "Root" {
            ObjectId 0,
            GeosetId 0,
            GeosetAnimId 0,
            Translation 1 { Linear, 0: { 0, 0, 0 }, }
        }
        Helper "H" {
            ObjectId 1,
        }
        Attachment "A" {
            ObjectId 2,
            Parent 0,
            Path "Overhead",
            AttachmentID 0,
            Visibility 1 { DontInterp, 0: 1, }
        }
        ParticleEmitter "P1" {
            ObjectId 3,
            EmitterUsesMDL,
            static EmissionRate 5,
            static Gravity 1,
            static Longitude 10,
            static Latitude 20,
            Visibility 1 { DontInterp, 0: 1, }
            Particle {
                LifeSpan 1 { Linear, 0: 1, }
                InitVelocity 1 { Linear, 0: 5, }
                Path "particle.mdl",
            }
        }
        ParticleEmitter2 "P2" {
            ObjectId 4,
            Unshaded,
            static Speed 10,
            static Variation 1,
            static Latitude 5,
            static Gravity 1,
            LifeSpan 2,
            static EmissionRate 4,
            static Width 3,
            static Length 3,
            Blend,
            Rows 1,
            Columns 1,
            Head,
            TailLength 0.1,
            Time 0.5,
            SegmentColor {
                Color { 0, 0, 0 },
                Color { 0.5, 0.5, 0.5 },
                Color { 1, 1, 1 },
            }
            Alpha { 255, 128, 0 },
            ParticleScaling { 1, 1, 1 },
            LifeSpanUVAnim { 0, 0, 1 },
            DecayUVAnim { 0, 1, 1 },
            TailUVAnim { 0, 2, 1 },
            TailDecayUVAnim { 0, 3, 1 },
            TextureID 0,
        }
        RibbonEmitter "R1" {
            ObjectId 5,
            static HeightAbove 1,
            static HeightBelow 2,
            static Alpha 0.5,
            static Color { 0, 0.5, 1 },
            static TextureSlot 0,
            Visibility 1 { DontInterp, 0: 1, }
            EmissionRate 10,
            LifeSpan 1,
            Gravity 0,
            Rows 1,
            Columns 1,
            MaterialID 0,
        }
        EventObject "E1" {
            ObjectId 6,
            EventTrack 1 { DontInterp, 0: 0, }
        }
        Camera "C1" {
            Position { 0, 0, 100 },
            FieldOfView 0.5,
            FarClip 1000,
            NearClip 1,
            Target { Position { 0, 0, 0 }, }
        }
        CollisionShape "CS1" {
            ObjectId 7,
            Box,
            Vertices 2 { { 0, 0, 0 }, { 1, 1, 1 }, }
        }
        Light "L1" {
            ObjectId 8,
            Omnidirectional,
            static AttenuationStart 1,
            static AttenuationEnd 10,
            static Color { 0, 0.5, 1 },
            static Intensity 2,
            static AmbColor { 1, 1, 1 },
            static AmbIntensity 0.25,
            Visibility 1 { DontInterp, 0: 1, }
        }
        PivotPoints 2 { { 0, 0, 0 }, { 1, 2, 3 }, }
        """;

    /// <summary>注册文本 MDL 解析回归。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("generator", "text-mdl-parses-to-readable-mdx", ParsesToMdx));
        tests.Add(new("generator", "text-mdl-errors-are-explicit", Errors));
    }

    /// <summary>解析覆盖主要经典块的文本 MDL，写出后再由现有 MDX 读回。</summary>
    private static void ParsesToMdx()
    {
        var root = Path.Combine(Path.GetTempPath(), "War3Frame-textmdl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var source = Path.Combine(root, "rich.mdl");
            File.WriteAllText(source, RichMdl);
            var parsed = MdlTextReader.Read(source);
            Check.That(parsed.Info.Name == "Rich" && parsed.Info.Extent.BoundsRadius == 40f, "model info parsed");
            Check.That(parsed.Sequences!.Length == 1 && parsed.Sequences[0].Name == "Stand"
                && parsed.Sequences[0].Type == Sequence.LoopType.NonLooping, "sequence parsed");
            Check.That(parsed.Textures!.Length == 2 && parsed.Textures[0].Name == "Textures\\White.blp"
                && parsed.Textures[0].Flags.HasFlag(Texture.WrapFlags.WrapWidth), "textures parsed");
            Check.That(parsed.Materials!.Length == 1 && parsed.Materials[0].Layers!.Length == 1
                && parsed.Materials[0].Layers[0].Properties.TextureId == 0
                && Math.Abs(parsed.Materials[0].Layers[0].Properties.Alpha - 0.5f) < .001f, "materials parsed");
            Check.That(parsed.Geosets!.Length == 1 && parsed.Geosets[0].VertexPositions.Length == 3
                && parsed.Geosets[0].Faces.Length == 3 && parsed.Geosets[0].FaceGroups![0] == 3
                && parsed.Geosets[0].MatrixGroups![0] == 1 && parsed.Geosets[0].TextureCoordinateSets!.Length == 1,
                "geoset parsed");
            Check.That(parsed.GeosetAnimations!.Length == 1 && parsed.GeosetAnimations[0].Properties.Flags
                == (GeosetAnimation.Flags.DropShadow | GeosetAnimation.Flags.Color), "geoset animation parsed");
            Check.That(parsed.Bones!.Length == 1 && parsed.Bones[0].Node.Properties.Name == "Root"
                && parsed.Bones[0].Node.Properties.Flags.HasFlag(Node.Flags.Bone), "bone parsed");
            Check.That(parsed.Helpers!.Length == 1 && parsed.Attachments!.Length == 1
                && parsed.Attachments[0].Properties.Path == "Overhead", "helper and attachment parsed");
            Check.That(parsed.ParticleEmitters!.Length == 1 && parsed.ParticleEmitters2!.Length == 1
                && parsed.RibbonEmitters!.Length == 1, "emitters parsed");
            Check.That(parsed.EventObjects!.Length == 1 && parsed.Cameras!.Length == 1
                && parsed.CollisionShapes!.Length == 1 && parsed.Lights!.Length == 1, "objects parsed");
            Check.That(Math.Abs(BitConverter.UInt32BitsToSingle(parsed.Cameras![0].Properties.FiledOfView) - 0.5f) < .001f,
                "camera floats are stored in binary float bits");
            Check.That(parsed.Pivots!.Length == 2 && parsed.GlobalSequences!.Length == 1
                && parsed.TextureAnimations!.Length == 1, "pivots, global sequences and texture animations parsed");

            var binary = Path.Combine(root, "rich.mdx");
            parsed.SaveTo(binary);
            var reloaded = new MDX(binary);
            Check.That(reloaded.Info.Name == "Rich" && reloaded.Sequences!.Length == 1
                && reloaded.Textures![0].Name == "Textures\\White.blp"
                && reloaded.Geosets![0].Faces.Length == 3 && reloaded.Bones![0].Node.Properties.Flags.HasFlag(Node.Flags.Bone)
                && reloaded.Lights!.Length == 1 && reloaded.RibbonEmitters!.Length == 1,
                "binary written from text MDL can be read by FastMDX");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    /// <summary>非 800 版本与语法错误必须返回明确诊断。</summary>
    private static void Errors()
    {
        var root = Path.Combine(Path.GetTempPath(), "War3Frame-textmdl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var badVersion = Path.Combine(root, "bad.mdl");
            File.WriteAllText(badVersion, "Version { FormatVersion 900, } Model \"Bad\" { }");
            var versionError = string.Empty;
            try { MdlTextReader.Read(badVersion); } catch (InvalidDataException exception) { versionError = exception.Message; }
            Check.That(versionError.Contains("FormatVersion") && versionError.Contains("900"), "unsupported version is diagnostic");

            var malformed = Path.Combine(root, "malformed.mdl");
            File.WriteAllText(malformed, "Version { FormatVersion 800, } Model \"Bad\" { Unknown 1, }");
            var syntaxError = string.Empty;
            try { MdlTextReader.Read(malformed); } catch (InvalidDataException exception) { syntaxError = exception.Message; }
            Check.That(syntaxError.Contains("malformed.mdl") && syntaxError.Contains("unknown"), "syntax errors include location and field");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
