using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace FastMDX;

/// <summary>将 Warcraft III FormatVersion 800 文本 MDL 解析为现有 MDX 对象模型。</summary>
public static class MdlTextReader
{
    /// <summary>判断路径是否为非二进制 MDLX 的 .mdl 文本文件。</summary>
    public static bool IsTextMdl(string path)
    {
        if (!File.Exists(path) || !Path.GetExtension(path).Equals(".mdl", StringComparison.OrdinalIgnoreCase))
            return false;
        using var stream = File.OpenRead(path);
        if (stream.Length < 4) return true;
        Span<byte> signature = stackalloc byte[4];
        stream.ReadExactly(signature);
        return !signature.SequenceEqual("MDLX"u8);
    }

    /// <summary>读取文本 MDL 并返回可由 MDX.SaveTo 写出的二进制模型对象。</summary>
    public static MDX Read(string path)
    {
        var text = File.ReadAllText(path);
        return new Parser(text, path).Parse();
    }

    private enum TokenKind { Word, String, Symbol, End }

    private readonly struct Token
    {
        public readonly TokenKind Kind;
        public readonly string Text;
        public readonly int Line;
        public readonly int Column;

        public Token(TokenKind kind, string text, int line, int column)
        {
            Kind = kind;
            Text = text;
            Line = line;
            Column = column;
        }
    }

    private sealed class Parser
    {
        private readonly List<Token> _tokens = new();
        private readonly string _path;
        private readonly MDX _mdx = new();
        private int _pos;

        public Parser(string text, string path)
        {
            _path = path;
            Tokenize(text);
        }

        public MDX Parse()
        {
            while (true)
            {
                SkipCommas();
                if (IsEnd) break;
                var name = ReadWord().ToLowerInvariant();
                switch (name)
                {
                    case "version": ParseVersion(); break;
                    case "model": ParseModel(); break;
                    case "sequences": ParseSequences(); break;
                    case "globalsequences": ParseGlobalSequences(); break;
                    case "textures": ParseTextures(); break;
                    case "materials": ParseMaterials(); break;
                    case "textureanims": ParseTextureAnims(); break;
                    case "geoset": ParseGeoset(); break;
                    case "geosetanim": ParseGeosetAnim(); break;
                    case "bone": ParseBone(); break;
                    case "helper": ParseHelper(); break;
                    case "attachment": ParseAttachment(); break;
                    case "particleemitter": ParseParticleEmitter(); break;
                    case "particleemitter2": ParseParticleEmitter2(); break;
                    case "ribbonemitter": ParseRibbonEmitter(); break;
                    case "eventobject": ParseEventObject(); break;
                    case "camera": ParseCamera(); break;
                    case "collisionshape": ParseCollisionShape(); break;
                    case "light": ParseLight(); break;
                    case "pivotpoints": ParsePivotPoints(); break;
                    default: throw Error($"未知的顶层块 '{name}'");
                }
            }

            FillMissingSequenceExtents();
            return _mdx;
        }

        /// <summary>补齐 Geoset 未声明的序列范围，保持二进制计数与 Sequences 一致。</summary>
        private void FillMissingSequenceExtents()
        {
            var sequenceCount = _mdx.Sequences?.Length ?? 0;
            if (sequenceCount == 0 || _mdx.Geosets == null) return;
            for (var i = 0; i < _mdx.Geosets.Length; i++)
            {
                var geoset = _mdx.Geosets[i];
                if (geoset.SequenceExtents.Length >= sequenceCount) continue;
                var extents = new List<Extent>(geoset.SequenceExtents);
                while (extents.Count < sequenceCount) extents.Add(geoset.Properties.Extent);
                geoset.SequenceExtents = extents.ToArray();
                _mdx.Geosets[i] = geoset;
            }
        }

        private void Tokenize(string text)
        {
            var i = 0;
            var line = 1;
            var column = 1;
            while (i < text.Length)
            {
                var c = text[i];
                if (c == '\r') { i++; continue; }
                if (c == '\n') { line++; column = 1; i++; continue; }
                if (char.IsWhiteSpace(c)) { i++; column++; continue; }
                if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    while (i < text.Length && text[i] != '\n') { i++; column++; }
                    continue;
                }
                if (c == '"')
                {
                    var startLine = line;
                    var startColumn = column;
                    i++;
                    column++;
                    var sb = new StringBuilder();
                    while (i < text.Length)
                    {
                        var ch = text[i];
                        if (ch == '"') { i++; column++; break; }
                        if (ch == '\\' && i + 1 < text.Length && (text[i + 1] == '"' || text[i + 1] == '\\'))
                        {
                            sb.Append(text[i + 1]);
                            i += 2;
                            column += 2;
                            continue;
                        }
                        if (ch == '\n') { line++; column = 1; }
                        else column++;
                        sb.Append(ch);
                        i++;
                    }
                    _tokens.Add(new Token(TokenKind.String, sb.ToString(), startLine, startColumn));
                    continue;
                }
                if (c is '{' or '}' or ',' or ':')
                {
                    _tokens.Add(new Token(TokenKind.Symbol, c.ToString(), line, column));
                    i++;
                    column++;
                    continue;
                }
                var start = i;
                var startLineWord = line;
                var startColumnWord = column;
                while (i < text.Length)
                {
                    var ch = text[i];
                    if (char.IsWhiteSpace(ch) || ch is '{' or '}' or ',' or ':' or '"') break;
                    if (ch == '/' && i + 1 < text.Length && text[i + 1] == '/') break;
                    i++;
                    column++;
                }
                _tokens.Add(new Token(TokenKind.Word, text.Substring(start, i - start), startLineWord, startColumnWord));
            }
        }

        private Token Peek(int offset = 0) => _pos + offset < _tokens.Count
            ? _tokens[_pos + offset]
            : new Token(TokenKind.End, "", _tokens.Count > 0 ? _tokens[^1].Line : 1, 1);

        private bool IsEnd => Peek().Kind == TokenKind.End;

        private bool CheckSymbol(string symbol) => Peek().Kind == TokenKind.Symbol && Peek().Text == symbol;

        private bool CheckWord(string word) => Peek().Kind == TokenKind.Word && Peek().Text.Equals(word, StringComparison.OrdinalIgnoreCase);

        private bool MatchSymbol(string symbol)
        {
            if (!CheckSymbol(symbol)) return false;
            _pos++;
            return true;
        }

        private bool MatchWord(string word)
        {
            if (!CheckWord(word)) return false;
            _pos++;
            return true;
        }

        private void ExpectSymbol(string symbol)
        {
            if (!MatchSymbol(symbol)) throw Error($"期望 '{symbol}'，实际为 '{Peek().Text}'");
        }

        private void ExpectWord(string word)
        {
            if (!MatchWord(word)) throw Error($"期望 '{word}'，实际为 '{Peek().Text}'");
        }

        private void SkipCommas()
        {
            while (MatchSymbol(",")) { }
        }

        private Token Consume()
        {
            if (IsEnd) throw Error("意外的文件结束");
            return _tokens[_pos++];
        }

        private string ReadWord()
        {
            var token = Consume();
            if (token.Kind != TokenKind.Word) throw Error($"期望标识符，实际为 '{token.Text}'");
            return token.Text;
        }

        private string ReadString()
        {
            var token = Consume();
            if (token.Kind != TokenKind.String) throw Error($"期望字符串，实际为 '{token.Text}'");
            return token.Text;
        }

        private int ReadInt()
        {
            var token = Consume();
            if (token.Kind != TokenKind.Word || !int.TryParse(token.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                throw Error($"期望整数，实际为 '{token.Text}'");
            return value;
        }

        private uint ReadUInt()
        {
            var token = Consume();
            if (token.Kind != TokenKind.Word || !uint.TryParse(token.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                throw Error($"期望非负整数，实际为 '{token.Text}'");
            return value;
        }

        private byte ReadByte()
        {
            var value = ReadUInt();
            if (value > byte.MaxValue) throw Error($"字节值越界: {value}");
            return (byte)value;
        }

        private float ReadFloat()
        {
            var token = Consume();
            if (token.Kind != TokenKind.Word || !float.TryParse(token.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                throw Error($"期望浮点数，实际为 '{token.Text}'");
            return value;
        }

        private uint ReadFloatBits()
        {
            var value = ReadFloat();
            return BitConverter.SingleToUInt32Bits(value);
        }

        private Vec2 ReadVec2()
        {
            ExpectSymbol("{");
            var x = ReadFloat();
            SkipCommas();
            var y = ReadFloat();
            SkipCommas();
            ExpectSymbol("}");
            return new Vec2 { X = x, Y = y };
        }

        private Vec3 ReadVec3()
        {
            ExpectSymbol("{");
            var x = ReadFloat();
            SkipCommas();
            var y = ReadFloat();
            SkipCommas();
            var z = ReadFloat();
            SkipCommas();
            ExpectSymbol("}");
            return new Vec3 { X = x, Y = y, Z = z };
        }

        private Vec4 ReadVec4()
        {
            ExpectSymbol("{");
            var x = ReadFloat();
            SkipCommas();
            var y = ReadFloat();
            SkipCommas();
            var z = ReadFloat();
            SkipCommas();
            var w = ReadFloat();
            SkipCommas();
            ExpectSymbol("}");
            return new Vec4 { X = x, Y = y, Z = z, W = w };
        }

        private Color ReadColor()
        {
            ExpectSymbol("{");
            var b = ReadFloat();
            SkipCommas();
            var g = ReadFloat();
            SkipCommas();
            var r = ReadFloat();
            SkipCommas();
            ExpectSymbol("}");
            return new Color { B = b, G = g, R = r };
        }

        private Extent ReadExtentScalar(float boundsRadius, Vec3 min, Vec3 max)
            => new Extent { BoundsRadius = boundsRadius, Minimum = min, Maximum = max };

        private T[] ReadArray<T>(Func<T> read)
        {
            if (!CheckSymbol("{"))
                Consume(); // 元素数量提示
            ExpectSymbol("{");
            var values = new List<T>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                values.Add(read());
                SkipCommas();
            }
            ExpectSymbol("}");
            return values.ToArray();
        }

        private ushort[] ReadUShortArray()
        {
            ExpectSymbol("{");
            var values = new List<ushort>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var token = Consume();
                if (token.Kind != TokenKind.Word || !ushort.TryParse(token.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                    throw Error($"期望顶点索引，实际为 '{token.Text}'");
                values.Add(value);
                SkipCommas();
            }
            ExpectSymbol("}");
            return values.ToArray();
        }

        private byte[] ReadByteArray()
        {
            ExpectSymbol("{");
            var values = new List<byte>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                values.Add(ReadByte());
                SkipCommas();
            }
            ExpectSymbol("}");
            return values.ToArray();
        }

        private uint[] ReadUIntArray()
        {
            ExpectSymbol("{");
            var values = new List<uint>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                values.Add(ReadUInt());
                SkipCommas();
            }
            ExpectSymbol("}");
            return values.ToArray();
        }

        private static bool TryParseInterpolation(string text, out Transform<int>.InterpolationType interpolation)
        {
            switch (text.ToLowerInvariant())
            {
                case "dontinterp":
                case "none":
                    interpolation = Transform<int>.InterpolationType.None; return true;
                case "linear":
                    interpolation = Transform<int>.InterpolationType.Linear; return true;
                case "hermite":
                    interpolation = Transform<int>.InterpolationType.Hermite; return true;
                case "bezier":
                    interpolation = Transform<int>.InterpolationType.Bezier; return true;
                default:
                    interpolation = Transform<int>.InterpolationType.None; return false;
            }
        }

        private bool LooksLikeTransform()
        {
            if (CheckSymbol("{"))
            {
                var first = Peek(1);
                if (first.Kind == TokenKind.Word && (TryParseInterpolation(first.Text, out _) || first.Text.Equals("GlobalSeqId", StringComparison.OrdinalIgnoreCase)))
                    return true;
                if (first.Kind == TokenKind.Word && Peek(2).Kind == TokenKind.Symbol && Peek(2).Text == ":")
                    return true;
                return false;
            }
            return Peek().Kind == TokenKind.Word && Peek(1).Kind == TokenKind.Symbol && Peek(1).Text == "{";
        }

        private Transform<T> ReadTransform<T>(Func<T> readValue) where T : unmanaged
        {
            if (!CheckSymbol("{")) Consume(); // 关键帧数量提示
            ExpectSymbol("{");
            var properties = new Transform<T>.LocalProperties { GlobalSequenceId = -1 };
            var tracks = new List<Track<T>>();
            var tracksInter = new List<TrackInter<T>>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                if (Peek().Kind == TokenKind.Word)
                {
                    var text = Peek().Text;
                    if (TryParseInterpolation(text, out var interpolation))
                    {
                        Consume();
                        properties.InterpolationType = (Transform<T>.InterpolationType)(int)interpolation;
                        continue;
                    }
                    if (text.Equals("GlobalSeqId", StringComparison.OrdinalIgnoreCase))
                    {
                        Consume();
                        properties.GlobalSequenceId = ReadInt();
                        continue;
                    }
                }
                var frame = ReadInt();
                ExpectSymbol(":");
                var value = readValue();
                SkipCommas();
                var valueIn = default(T);
                var valueOut = default(T);
                while (Peek().Kind == TokenKind.Word && (Peek().Text.Equals("InTan", StringComparison.OrdinalIgnoreCase)
                       || Peek().Text.Equals("OutTan", StringComparison.OrdinalIgnoreCase)))
                {
                    var tangentKind = ReadWord();
                    var tangent = readValue();
                    SkipCommas();
                    if (tangentKind.Equals("InTan", StringComparison.OrdinalIgnoreCase)) valueIn = tangent;
                    else valueOut = tangent;
                }
                if ((uint)properties.InterpolationType > 1)
                    tracksInter.Add(new TrackInter<T> { Frame = frame, Value = value, ValueIn = valueIn, ValueOut = valueOut });
                else
                    tracks.Add(new Track<T> { Frame = frame, Value = value });
            }
            ExpectSymbol("}");
            return new Transform<T>
            {
                Properties = properties,
                Tracks = tracks.ToArray(),
                TracksInter = tracksInter.ToArray()
            };
        }

        private Transform<T> ReadStaticOrTransform<T>(Func<T> readValue, bool isStatic) where T : unmanaged
        {
            if (!isStatic && LooksLikeTransform())
                return ReadTransform(readValue);
            var value = readValue();
            return new Transform<T>
            {
                Properties = new Transform<T>.LocalProperties
                {
                    InterpolationType = Transform<T>.InterpolationType.None,
                    GlobalSequenceId = -1
                },
                Tracks = new[] { new Track<T> { Frame = 0, Value = value } },
                TracksInter = Array.Empty<TrackInter<T>>()
            };
        }

        private int? ReadOptionalId(string word)
        {
            return word.ToLowerInvariant() switch
            {
                "none" => -1,
                "multiple" => -1,
                _ => null
            };
        }

        private void ParseVersion()
        {
            ExpectSymbol("{");
            var found = false;
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var prop = ReadWord().ToLowerInvariant();
                if (prop == "formatversion")
                {
                    var version = ReadInt();
                    if (version != 800)
                        throw Error($"不支持的文本 MDL FormatVersion {version}，仅支持 800");
                    found = true;
                }
                else throw Error($"Version 块不支持的字段 '{prop}'");
            }
            ExpectSymbol("}");
            if (!found) throw Error("Version 块缺少 FormatVersion");
        }

        private void ParseModel()
        {
            var info = new ModelInfo { Name = ReadString() };
            ExpectSymbol("{");
            var min = default(Vec3);
            var max = default(Vec3);
            var radius = 0f;
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var prop = ReadWord().ToLowerInvariant();
                switch (prop)
                {
                    case "numgeosets":
                    case "numgeosetanims":
                    case "numlights":
                    case "numhelpers":
                    case "numbones":
                    case "numattachments":
                    case "numparticleemitters":
                    case "numparticleemitters2":
                    case "numribbonemitters":
                    case "numevents":
                        ReadInt(); break;
                    case "blendtime": info.BlendTime = ReadUInt(); break;
                    case "animationfile": info.AnimationFile = ReadString(); break;
                    case "minimumextent": min = ReadVec3(); break;
                    case "maximumextent": max = ReadVec3(); break;
                    case "boundsradius": radius = ReadFloat(); break;
                    default: throw Error($"Model 块不支持的字段 '{prop}'");
                }
            }
            ExpectSymbol("}");
            info.Extent = ReadExtentScalar(radius, min, max);
            _mdx.Info = info;
        }

        private void ParseSequences()
        {
            if (!CheckSymbol("{")) Consume(); // 数量
            ExpectSymbol("{");
            var sequences = new List<Sequence>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                ExpectWord("Anim");
                var sequence = new Sequence { Name = ReadString() };
                ExpectSymbol("{");
                var min = default(Vec3);
                var max = default(Vec3);
                var radius = 0f;
                while (true)
                {
                    SkipCommas();
                    if (CheckSymbol("}")) break;
                    var prop = ReadWord().ToLowerInvariant();
                    switch (prop)
                    {
                        case "interval":
                            ExpectSymbol("{");
                            sequence.IntervalStart = ReadUInt();
                            SkipCommas();
                            sequence.IntervalEnd = ReadUInt();
                            SkipCommas();
                            ExpectSymbol("}");
                            break;
                        case "nonlooping": sequence.Type = Sequence.LoopType.NonLooping; break;
                        case "looping": sequence.Type = Sequence.LoopType.Looping; break;
                        case "movespeed": sequence.MoveSpeed = ReadFloat(); break;
                        case "rarity": sequence.Rarity = ReadFloat(); break;
                        case "syncpoint": sequence.SyncPoint = ReadUInt(); break;
                        case "minimumextent": min = ReadVec3(); break;
                        case "maximumextent": max = ReadVec3(); break;
                        case "boundsradius": radius = ReadFloat(); break;
                        default: throw Error($"Anim 块不支持的字段 '{prop}'");
                    }
                }
                ExpectSymbol("}");
                sequence.Extent = ReadExtentScalar(radius, min, max);
                sequences.Add(sequence);
            }
            ExpectSymbol("}");
            _mdx.Sequences = sequences.ToArray();
        }

        private void ParseGlobalSequences()
        {
            if (!CheckSymbol("{")) Consume();
            ExpectSymbol("{");
            var values = new List<GlobalSequence>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                ExpectWord("Duration");
                values.Add(new GlobalSequence { Duration = ReadUInt() });
                SkipCommas();
            }
            ExpectSymbol("}");
            _mdx.GlobalSequences = values.ToArray();
        }

        private void ParsePivotPoints()
        {
            _mdx.Pivots = ReadArray(() => new Pivot { Position = ReadVec3() });
        }

        private bool TryParseNodeProperty(ref Node node, string prop, bool isStatic)
        {
            switch (prop.ToLowerInvariant())
            {
                case "objectid": node.Properties.ObjectId = ReadInt(); return true;
                case "parent": node.Properties.ParentId = ReadInt(); return true;
                case "billboarded": node.Properties.Flags |= Node.Flags.Billboarded; return true;
                case "billboardedlockx": node.Properties.Flags |= Node.Flags.BillboardedLockX; return true;
                case "billboardedlocky": node.Properties.Flags |= Node.Flags.BillboardedLockY; return true;
                case "billboardedlockz": node.Properties.Flags |= Node.Flags.BillboardedLockZ; return true;
                case "cameraanchored": node.Properties.Flags |= Node.Flags.CameraAnchored; return true;
                case "dontinherit":
                    ExpectSymbol("{");
                    while (true)
                    {
                        SkipCommas();
                        if (CheckSymbol("}")) break;
                        var what = ReadWord().ToLowerInvariant();
                        node.Properties.Flags |= what switch
                        {
                            "translation" => Node.Flags.DontInheritTranslation,
                            "rotation" => Node.Flags.DontInheritRotation,
                            "scaling" => Node.Flags.DontInheritScaling,
                            _ => throw Error($"DontInherit 不支持 '{what}'")
                        };
                    }
                    ExpectSymbol("}");
                    return true;
                case "translation": node.Translation = ReadStaticOrTransform(ReadVec3, isStatic); return true;
                case "rotation": node.Rotation = ReadStaticOrTransform(ReadVec4, isStatic); return true;
                case "scaling": node.Scaling = ReadStaticOrTransform(ReadVec3, isStatic); return true;
                default: return false;
            }
        }

        private Node NewNode(string name, Node.Flags typeFlag = Node.Flags.Helper)
        {
            var node = new Node();
            node.Properties.Name = name;
            node.Properties.ParentId = -1;
            node.Properties.Flags = typeFlag;
            return node;
        }

        private void ParseScopedNode(ref Node node, Action<string, bool> extra)
        {
            ExpectSymbol("{");
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var isStatic = MatchWord("static");
                var prop = ReadWord();
                if (TryParseNodeProperty(ref node, prop, isStatic)) continue;
                extra(prop, isStatic);
            }
            ExpectSymbol("}");
        }

        private void ParseTextures()
        {
            if (!CheckSymbol("{")) Consume();
            ExpectSymbol("{");
            var textures = new List<Texture>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                ExpectWord("Bitmap");
                ExpectSymbol("{");
                var texture = new Texture();
                while (true)
                {
                    SkipCommas();
                    if (CheckSymbol("}")) break;
                    var prop = ReadWord().ToLowerInvariant();
                    switch (prop)
                    {
                        case "image": texture.Name = ReadString(); break;
                        case "replaceableid": texture.ReplaceableId = ReadInt(); break;
                        case "wrapwidth": texture.Flags |= Texture.WrapFlags.WrapWidth; break;
                        case "wrapheight": texture.Flags |= Texture.WrapFlags.WrapHeight; break;
                        default: throw Error($"Textures 块不支持的字段 '{prop}'");
                    }
                }
                ExpectSymbol("}");
                textures.Add(texture);
            }
            ExpectSymbol("}");
            _mdx.Textures = textures.ToArray();
        }

        private void ParseMaterials()
        {
            if (!CheckSymbol("{")) Consume();
            ExpectSymbol("{");
            var materials = new List<Material>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                ExpectWord("Material");
                ExpectSymbol("{");
                var material = new Material { Layers = Array.Empty<Layer>() };
                var layers = new List<Layer>();
                var min = default(Vec3);
                var max = default(Vec3);
                while (true)
                {
                    SkipCommas();
                    if (CheckSymbol("}")) break;
                    var prop = ReadWord().ToLowerInvariant();
                    switch (prop)
                    {
                        case "constantcolor": material.Properties.Flags |= Material.Flags.ConstantColor; break;
                        case "sortprimsfarz": material.Properties.Flags |= Material.Flags.SortPrimitivesFarZ; break;
                        case "fullresolution": material.Properties.Flags |= Material.Flags.FullResolution; break;
                        case "priorityplane": material.Properties.PriorityPlane = ReadUInt(); break;
                        case "layer": layers.Add(ParseLayer()); break;
                        default: throw Error($"Material 块不支持的字段 '{prop}'");
                    }
                }
                ExpectSymbol("}");
                material.Layers = layers.ToArray();
                materials.Add(material);
            }
            ExpectSymbol("}");
            _mdx.Materials = materials.ToArray();
        }

        private Layer ParseLayer()
        {
            var layer = new Layer();
            layer.Properties.FilterMode = Layer.FilterMode.None;
            layer.Properties.Alpha = 1f;
            layer.Properties.TextureAnimationId = -1;
            ExpectSymbol("{");
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var isStatic = MatchWord("static");
                var prop = ReadWord().ToLowerInvariant();
                switch (prop)
                {
                    case "filtermode": layer.Properties.FilterMode = ParseEnum<Layer.FilterMode>(ReadWord()); break;
                    case "unshaded": layer.Properties.ShadingFlags |= Layer.ShadingFlags.Unshaded; break;
                    case "sphereenvmap": layer.Properties.ShadingFlags |= Layer.ShadingFlags.SphereEnvironmentMap; break;
                    case "twosided": layer.Properties.ShadingFlags |= Layer.ShadingFlags.TwoSided; break;
                    case "unfogged": layer.Properties.ShadingFlags |= Layer.ShadingFlags.Unfogged; break;
                    case "nodepthtest": layer.Properties.ShadingFlags |= Layer.ShadingFlags.NoDepthTest; break;
                    case "nodepthset": layer.Properties.ShadingFlags |= Layer.ShadingFlags.NoDepthSet; break;
                    case "textureid":
                        if (isStatic || !LooksLikeTransform()) layer.Properties.TextureId = ReadInt();
                        else layer.MaterialTextureIdTransform = ReadTransform(ReadInt);
                        break;
                    case "alpha":
                        if (isStatic || !LooksLikeTransform()) layer.Properties.Alpha = ReadFloat();
                        else layer.MaterialAlphaTransform = ReadTransform(ReadFloat);
                        break;
                    case "tvertexanimid":
                    case "textureanimationid":
                    case "textureanimid":
                        if (isStatic || !LooksLikeTransform()) layer.Properties.TextureAnimationId = ReadOptionalIdValue();
                        else throw Error("Layer.TextureAnimationId 不支持动画轨道");
                        break;
                    case "coordid":
                        if (isStatic || !LooksLikeTransform()) layer.Properties.CoordId = ReadInt();
                        else throw Error("Layer.CoordId 不支持动画轨道");
                        break;
                    default: throw Error($"Layer 块不支持的字段 '{prop}'");
                }
            }
            ExpectSymbol("}");
            return layer;
        }

        private int ReadOptionalIdValue()
        {
            var word = ReadWord();
            return ReadOptionalId(word) ?? int.Parse(word, CultureInfo.InvariantCulture);
        }

        private static T ParseEnum<T>(string text) where T : struct, Enum
        {
            if (Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(typeof(T), value))
                return value;
            throw new InvalidDataException($"未知的枚举值 '{text}'（{typeof(T).Name}）");
        }

        private void ParseTextureAnims()
        {
            if (!CheckSymbol("{")) Consume();
            ExpectSymbol("{");
            var anims = new List<TextureAnimation>();
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                ExpectWord("TVertexAnim");
                var anim = new TextureAnimation();
                ExpectSymbol("{");
                while (true)
                {
                    SkipCommas();
                    if (CheckSymbol("}")) break;
                    var isStatic = MatchWord("static");
                    var prop = ReadWord().ToLowerInvariant();
                    switch (prop)
                    {
                        case "translation": anim.Translation = ReadStaticOrTransform(ReadVec3, isStatic); break;
                        case "rotation": anim.Rotation = ReadStaticOrTransform(ReadVec4, isStatic); break;
                        case "scaling": anim.Scaling = ReadStaticOrTransform(ReadVec3, isStatic); break;
                        default: throw Error($"TVertexAnim 块不支持的字段 '{prop}'");
                    }
                }
                ExpectSymbol("}");
                anims.Add(anim);
            }
            ExpectSymbol("}");
            _mdx.TextureAnimations = anims.ToArray();
        }

        private void ParseGeoset()
        {
            var geoset = new Geoset
            {
                VertexPositions = Array.Empty<Vec3>(),
                VertexNormals = Array.Empty<Vec3>(),
                FaceTypeGroups = Array.Empty<Geoset.FaceTypeGroup>(),
                FaceGroups = Array.Empty<uint>(),
                Faces = Array.Empty<ushort>(),
                VertexGroups = Array.Empty<byte>(),
                MatrixGroups = Array.Empty<uint>(),
                MatrixIndices = Array.Empty<uint>(),
                SequenceExtents = Array.Empty<Extent>(),
                TextureCoordinateSets = Array.Empty<TextureCoordinateSet>()
            };
            var tverts = new List<TextureCoordinateSet>();
            var extents = new List<Extent>();
            var faces = new List<ushort>();
            var faceTypes = new List<Geoset.FaceTypeGroup>();
            var faceCounts = new List<uint>();
            var matrixGroups = new List<uint>();
            var matrixIndices = new List<uint>();
            var min = default(Vec3);
            var max = default(Vec3);
            var radius = 0f;
            var materials = _mdx.Materials;
            ExpectSymbol("{");
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var prop = ReadWord().ToLowerInvariant();
                switch (prop)
                {
                    case "vertices": geoset.VertexPositions = ReadArray(ReadVec3); break;
                    case "normals": geoset.VertexNormals = ReadArray(ReadVec3); break;
                    case "tvertices": tverts.Add(new TextureCoordinateSet { TextureCoordinates = ReadArray(ReadVec2) }); break;
                    case "vertexgroup": geoset.VertexGroups = ReadByteArray(); break;
                    case "faces":
                    {
                        Consume(); // group count
                        Consume(); // index count
                        ExpectSymbol("{");
                        while (true)
                        {
                            SkipCommas();
                            if (CheckSymbol("}")) break;
                            var typeName = ReadWord();
                            var type = ParseEnum<Geoset.FaceTypeGroup>(typeName);
                            ExpectSymbol("{");
                            var groupCount = 0u;
                            while (true)
                            {
                                SkipCommas();
                                if (CheckSymbol("}")) break;
                                var indices = ReadUShortArray();
                                faces.AddRange(indices);
                                groupCount += (uint)indices.Length;
                                SkipCommas();
                            }
                            ExpectSymbol("}");
                            faceTypes.Add(type);
                            faceCounts.Add(groupCount);
                        }
                        ExpectSymbol("}");
                        break;
                    }
                    case "groups":
                    {
                        Consume(); // group count
                        Consume(); // matrix count
                        ExpectSymbol("{");
                        while (true)
                        {
                            SkipCommas();
                            if (CheckSymbol("}")) break;
                            ExpectWord("Matrices");
                            var values = ReadArray(ReadUInt);
                            matrixGroups.Add((uint)values.Length);
                            matrixIndices.AddRange(values);
                            SkipCommas();
                        }
                        ExpectSymbol("}");
                        break;
                    }
                    case "minimumextent": min = ReadVec3(); break;
                    case "maximumextent": max = ReadVec3(); break;
                    case "boundsradius": radius = ReadFloat(); break;
                    case "anim":
                        ExpectSymbol("{");
                        var amin = default(Vec3);
                        var amax = default(Vec3);
                        var aradius = 0f;
                        while (true)
                        {
                            SkipCommas();
                            if (CheckSymbol("}")) break;
                            var ap = ReadWord().ToLowerInvariant();
                            switch (ap)
                            {
                                case "minimumextent": amin = ReadVec3(); break;
                                case "maximumextent": amax = ReadVec3(); break;
                                case "boundsradius": aradius = ReadFloat(); break;
                                default: throw Error($"Geoset.Anim 块不支持的字段 '{ap}'");
                            }
                        }
                        ExpectSymbol("}");
                        extents.Add(ReadExtentScalar(aradius, amin, amax));
                        break;
                    case "materialid": geoset.Properties.MaterialId = ReadInt(); break;
                    case "selectiongroup": geoset.Properties.SelectionGroup = ReadUInt(); break;
                    case "unselectable": geoset.Properties.SelectionType = Geoset.SelectionType.Unselectable; break;
                    default: throw Error($"Geoset 块不支持的字段 '{prop}'");
                }
            }
            ExpectSymbol("}");
            geoset.FaceTypeGroups = faceTypes.ToArray();
            geoset.FaceGroups = faceCounts.ToArray();
            geoset.Faces = faces.ToArray();
            geoset.MatrixGroups = matrixGroups.ToArray();
            geoset.MatrixIndices = matrixIndices.ToArray();
            geoset.SequenceExtents = extents.ToArray();
            geoset.TextureCoordinateSets = tverts.ToArray();
            geoset.Properties.Extent = ReadExtentScalar(radius, min, max);
            var geosets = new List<Geoset>(_mdx.Geosets ?? Array.Empty<Geoset>()) { geoset };
            _mdx.Geosets = geosets.ToArray();
        }

        private void ParseGeosetAnim()
        {
            var anim = new GeosetAnimation();
            anim.Properties.Alpha = 1f;
            anim.Properties.Color = new Color { B = 1f, G = 1f, R = 1f };
            ExpectSymbol("{");
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var isStatic = MatchWord("static");
                var prop = ReadWord().ToLowerInvariant();
                switch (prop)
                {
                    case "dropshadow": anim.Properties.Flags |= GeosetAnimation.Flags.DropShadow; break;
                    case "alpha":
                        if (isStatic || !LooksLikeTransform()) anim.Properties.Alpha = ReadFloat();
                        else anim.GeosetAlphaTransform = ReadTransform(ReadFloat);
                        break;
                    case "color":
                        anim.Properties.Flags |= GeosetAnimation.Flags.Color;
                        if (isStatic || !LooksLikeTransform()) anim.Properties.Color = ReadColor();
                        else anim.GeosetColorTransform = ReadTransform(ReadColor);
                        break;
                    case "geosetid": anim.Properties.GeosetId = ReadOptionalIdValue(); break;
                    default: throw Error($"GeosetAnim 块不支持的字段 '{prop}'");
                }
            }
            ExpectSymbol("}");
            var anims = new List<GeosetAnimation>(_mdx.GeosetAnimations ?? Array.Empty<GeosetAnimation>()) { anim };
            _mdx.GeosetAnimations = anims.ToArray();
        }

        private void ParseBone()
        {
            var node = NewNode(ReadString(), Node.Flags.Bone);
            var properties = new Bone.LocalProperties { GeosetId = -1, GeosetAnimationId = -1 };
            ParseScopedNode(ref node, (prop, _) =>
            {
                switch (prop.ToLowerInvariant())
                {
                    case "geosetid": properties.GeosetId = ReadOptionalIdValue(); break;
                    case "geosetanimid": properties.GeosetAnimationId = ReadOptionalIdValue(); break;
                    default: throw Error($"Bone 块不支持的字段 '{prop}'");
                }
            });
            var bones = new List<Bone>(_mdx.Bones ?? Array.Empty<Bone>()) { new Bone { Node = node, Properties = properties } };
            _mdx.Bones = bones.ToArray();
        }

        private void ParseHelper()
        {
            var node = NewNode(ReadString(), Node.Flags.Helper);
            ParseScopedNode(ref node, (prop, _) => throw Error($"Helper 块不支持的字段 '{prop}'"));
            var helpers = new List<Helper>(_mdx.Helpers ?? Array.Empty<Helper>()) { new Helper { Node = node } };
            _mdx.Helpers = helpers.ToArray();
        }

        private void ParseAttachment()
        {
            var node = NewNode(ReadString(), Node.Flags.Attachment);
            var properties = new Attachment.LocalProperties();
            var attachment = new Attachment { Node = node, Properties = properties };
            ParseScopedNode(ref node, (prop, isStatic) =>
            {
                switch (prop.ToLowerInvariant())
                {
                    case "path": attachment.Properties.Path = ReadString(); break;
                    case "attachmentid":
                    case "attachmentid ":
                        attachment.Properties.AttachmentId = ReadInt(); break;
                    case "visibility": attachment.VisibilityTransform = ReadStaticOrTransform(ReadFloat, isStatic); break;
                    default: throw Error($"Attachment 块不支持的字段 '{prop}'");
                }
            });
            attachment.Node = node;
            var attachments = new List<Attachment>(_mdx.Attachments ?? Array.Empty<Attachment>()) { attachment };
            _mdx.Attachments = attachments.ToArray();
        }

        private void ParseParticleEmitter()
        {
            var node = NewNode(ReadString(), Node.Flags.ParticleEmitter);
            var properties = new ParticleEmitter.LocalProperties();
            var emitter = new ParticleEmitter();
            var extraFlags = Node.Flags.Helper;
            ParseScopedNode(ref node, (prop, isStatic) =>
            {
                switch (prop.ToLowerInvariant())
                {
                    case "emitterusesmdl": extraFlags |= Node.Flags.PEUsesMdlPE2Unshaded; break;
                    case "emitterusestga": extraFlags |= Node.Flags.PEUsesTgaPE2SortPrimitivesFarZ; break;
                    case "emissionrate":
                        if (isStatic || !LooksLikeTransform()) properties.EmissionRate = ReadFloat();
                        else emitter.EmissionRateTransform = ReadTransform(ReadFloat);
                        break;
                    case "gravity":
                        if (isStatic || !LooksLikeTransform()) properties.Gravity = ReadFloat();
                        else emitter.GravityTransform = ReadTransform(ReadFloat);
                        break;
                    case "longitude":
                        if (isStatic || !LooksLikeTransform()) properties.Longitude = ReadFloat();
                        else emitter.LongitudeTransform = ReadTransform(ReadFloat);
                        break;
                    case "latitude":
                        if (isStatic || !LooksLikeTransform()) properties.Latitude = ReadFloat();
                        else emitter.LatitudeTransform = ReadTransform(ReadFloat);
                        break;
                    case "visibility": emitter.VisibilityTransform = ReadStaticOrTransform(ReadFloat, isStatic); break;
                    case "particle":
                        ExpectSymbol("{");
                        while (true)
                        {
                            SkipCommas();
                            if (CheckSymbol("}")) break;
                            var particleStatic = MatchWord("static");
                            var pp = ReadWord().ToLowerInvariant();
                            switch (pp)
                            {
                                case "lifespan":
                                    if (particleStatic || !LooksLikeTransform()) properties.Lifespan = ReadFloat();
                                    else emitter.LifespanTransform = ReadTransform(ReadFloat);
                                    break;
                                case "initvelocity":
                                    if (particleStatic || !LooksLikeTransform()) properties.Speed = ReadFloat();
                                    else emitter.SpeedTransform = ReadTransform(ReadFloat);
                                    break;
                                case "path": properties.Path = ReadString(); break;
                                default: throw Error($"Particle 块不支持的字段 '{pp}'");
                            }
                        }
                        ExpectSymbol("}");
                        break;
                    default: throw Error($"ParticleEmitter 块不支持的字段 '{prop}'");
                }
            });
            node.Properties.Flags |= extraFlags;
            emitter.Node = node;
            emitter.Properties = properties;
            var emitters = new List<ParticleEmitter>(_mdx.ParticleEmitters ?? Array.Empty<ParticleEmitter>()) { emitter };
            _mdx.ParticleEmitters = emitters.ToArray();
        }

        private void ParseParticleEmitter2()
        {
            var node = NewNode(ReadString(), Node.Flags.ParticleEmitter);
            var properties = new ParticleEmitter2.LocalProperties();
            var emitter = new ParticleEmitter2();
            var extraFlags = Node.Flags.Helper;
            var intervals = new uint[4][];
            ParseScopedNode(ref node, (prop, isStatic) =>
            {
                switch (prop.ToLowerInvariant())
                {
                    case "unshaded": extraFlags |= Node.Flags.PEUsesMdlPE2Unshaded; break;
                    case "sortprimsfarz": extraFlags |= Node.Flags.PEUsesTgaPE2SortPrimitivesFarZ; break;
                    case "lineemitter": extraFlags |= Node.Flags.LineEmitter; break;
                    case "unfogged": extraFlags |= Node.Flags.Unfogged; break;
                    case "modelspace": extraFlags |= Node.Flags.ModelSpace; break;
                    case "xyquad": extraFlags |= Node.Flags.XYQuad; break;
                    case "speed":
                        if (isStatic || !LooksLikeTransform()) properties.Speed = ReadFloat();
                        else emitter.SpeedTransform = ReadTransform(ReadFloat);
                        break;
                    case "variation":
                        if (isStatic || !LooksLikeTransform()) properties.Variation = ReadFloat();
                        else emitter.VariationTransform = ReadTransform(ReadFloat);
                        break;
                    case "latitude":
                        if (isStatic || !LooksLikeTransform()) properties.Latitude = ReadFloat();
                        else emitter.LatitudeTransform = ReadTransform(ReadFloat);
                        break;
                    case "gravity":
                        if (isStatic || !LooksLikeTransform()) properties.Gravity = ReadFloat();
                        else emitter.GravityTransform = ReadTransform(ReadFloat);
                        break;
                    case "emissionrate":
                        if (isStatic || !LooksLikeTransform()) properties.EmissionRate = ReadFloat();
                        else emitter.EmissionRateTransform = ReadTransform(ReadFloat);
                        break;
                    case "width":
                        if (isStatic || !LooksLikeTransform()) properties.Width = ReadFloat();
                        else emitter.WidthTransform = ReadTransform(ReadFloat);
                        break;
                    case "length":
                        if (isStatic || !LooksLikeTransform()) properties.Length = ReadFloat();
                        else emitter.LengthTransform = ReadTransform(ReadFloat);
                        break;
                    case "visibility": emitter.VisibilityTransform = ReadStaticOrTransform(ReadFloat, isStatic); break;
                    case "squirt": properties.Squirt = ParticleEmitter2.Squirt.Squirt; break;
                    case "lifespan": properties.Lifespan = ReadFloat(); break;
                    case "filtermode": properties.FilterMode = ParseEnum<ParticleEmitter2.FilterMode>(ReadWord()); break;
                    case "blend":
                    case "additive":
                    case "modulate":
                    case "modulate2x":
                    case "alphakey":
                        properties.FilterMode = ParseEnum<ParticleEmitter2.FilterMode>(prop);
                        break;
                    case "rows": properties.Rows = ReadUInt(); break;
                    case "columns": properties.Columns = ReadUInt(); break;
                    case "head":
                    case "tail":
                    case "both":
                        properties.HeadTailType = ParseEnum<ParticleEmitter2.HeadTailType>(prop);
                        break;
                    case "taillength": properties.TailLength = ReadFloat(); break;
                    case "time": properties.Time = ReadFloat(); break;
                    case "segmentcolor":
                        ExpectSymbol("{");
                        var colors = new List<Color>();
                        while (true)
                        {
                            SkipCommas();
                            if (CheckSymbol("}")) break;
                            ExpectWord("Color");
                            colors.Add(ReadColor());
                            SkipCommas();
                        }
                        ExpectSymbol("}");
                        if (colors.Count >= 3)
                            properties.SegmentColor = new ParticleEmitter2.SegmentColor { Color1 = colors[0], Color2 = colors[1], Color3 = colors[2] };
                        break;
                    case "alpha":
                        if (LooksLikeTransform()) throw Error("ParticleEmitter2.Alpha 应为三通道字节数组");
                        var alphas = ReadArray(ReadByte);
                        if (alphas.Length >= 3)
                            properties.SegmentAlpha = new ParticleEmitter2.SegmentAlpha { Alpha1 = alphas[0], Alpha2 = alphas[1], Alpha3 = alphas[2] };
                        break;
                    case "particlescaling": properties.SegmentScaling = ReadVec3(); break;
                    case "lifespanuvanim": intervals[0] = ReadUIntArray(); break;
                    case "decayuvanim": intervals[1] = ReadUIntArray(); break;
                    case "tailuvanim": intervals[2] = ReadUIntArray(); break;
                    case "taildecayuvanim": intervals[3] = ReadUIntArray(); break;
                    case "textureid": properties.TextureId = ReadInt(); break;
                    case "priorityplane": properties.PriorityPlane = ReadUInt(); break;
                    case "replaceableid": properties.ReplaceableId = ReadInt(); break;
                    default: throw Error($"ParticleEmitter2 块不支持的字段 '{prop}'");
                }
            });
            var intervalFields = new[]
            {
                properties.HeadInterval, properties.HeadDecayInterval, properties.TailInterval, properties.TailDecayInterval
            };
            for (var i = 0; i < 4; i++)
            {
                if (intervals[i] == null || intervals[i].Length < 3) continue;
                intervalFields[i] = new ParticleEmitter2.Interval { Start = intervals[i][0], End = intervals[i][1], Repeat = intervals[i][2] };
            }
            properties.HeadInterval = intervalFields[0];
            properties.HeadDecayInterval = intervalFields[1];
            properties.TailInterval = intervalFields[2];
            properties.TailDecayInterval = intervalFields[3];
            node.Properties.Flags |= extraFlags;
            emitter.Node = node;
            emitter.Properties = properties;
            var emitters = new List<ParticleEmitter2>(_mdx.ParticleEmitters2 ?? Array.Empty<ParticleEmitter2>()) { emitter };
            _mdx.ParticleEmitters2 = emitters.ToArray();
        }

        private void ParseRibbonEmitter()
        {
            var node = NewNode(ReadString(), Node.Flags.RibbonEmitter);
            var properties = new RibbonEmitter.LocalProperties();
            var emitter = new RibbonEmitter { Node = node };
            ParseScopedNode(ref node, (prop, isStatic) =>
            {
                switch (prop.ToLowerInvariant())
                {
                    case "heightabove":
                        if (isStatic || !LooksLikeTransform()) properties.HeightAbove = ReadFloat();
                        else emitter.HeightAboveTransform = ReadTransform(ReadFloat);
                        break;
                    case "heightbelow":
                        if (isStatic || !LooksLikeTransform()) properties.HeightBelow = ReadFloat();
                        else emitter.HeightBelowTransform = ReadTransform(ReadFloat);
                        break;
                    case "alpha":
                        if (isStatic || !LooksLikeTransform()) properties.Alpha = ReadFloat();
                        else emitter.AlphaTransform = ReadTransform(ReadFloat);
                        break;
                    case "color":
                        if (isStatic || !LooksLikeTransform()) properties.Color = ReadColor();
                        else emitter.ColorTransform = ReadTransform(ReadColor);
                        break;
                    case "textureslot":
                        if (isStatic || !LooksLikeTransform()) properties.TextureSlot = ReadUInt();
                        else emitter.TextureSlotTransform = ReadTransform(ReadUInt);
                        break;
                    case "visibility": emitter.VisibilityTransform = ReadStaticOrTransform(ReadFloat, isStatic); break;
                    case "emissionrate": properties.EmissionRate = ReadUInt(); break;
                    case "lifespan": properties.Lifespan = ReadFloat(); break;
                    case "gravity": properties.Gravity = ReadFloat(); break;
                    case "rows": properties.Rows = ReadUInt(); break;
                    case "columns": properties.Columns = ReadUInt(); break;
                    case "materialid": properties.MaterialId = ReadInt(); break;
                    default: throw Error($"RibbonEmitter 块不支持的字段 '{prop}'");
                }
            });
            emitter.Node = node;
            emitter.Properties = properties;
            var emitters = new List<RibbonEmitter>(_mdx.RibbonEmitters ?? Array.Empty<RibbonEmitter>()) { emitter };
            _mdx.RibbonEmitters = emitters.ToArray();
        }

        private void ParseEventObject()
        {
            var node = NewNode(ReadString(), Node.Flags.EventObject);
            var tracks = new List<uint>();
            var globalSequenceId = -1;
            var eventObject = new EventObject { Node = node, Tracks = Array.Empty<uint>() };
            ParseScopedNode(ref node, (prop, isStatic) =>
            {
                _ = isStatic;
                switch (prop.ToLowerInvariant())
                {
                    case "eventtrack":
                        if (!CheckSymbol("{")) Consume();
                        ExpectSymbol("{");
                        while (true)
                        {
                            SkipCommas();
                            if (CheckSymbol("}")) break;
                            var token = Peek();
                            if (token.Kind == TokenKind.Word && TryParseInterpolation(token.Text, out var _interpolation)) { Consume(); continue; }
                            if (token.Kind == TokenKind.Word && token.Text.Equals("GlobalSeqId", StringComparison.OrdinalIgnoreCase))
                            {
                                Consume();
                                globalSequenceId = ReadInt();
                                continue;
                            }
                            var frame = ReadUInt();
                            tracks.Add(frame);
                            if (MatchSymbol(":")) Consume();
                            SkipCommas();
                        }
                        ExpectSymbol("}");
                        break;
                    default: throw Error($"EventObject 块不支持的字段 '{prop}'");
                }
            });
            eventObject.Node = node;
            eventObject.Tracks = tracks.ToArray();
            eventObject.GlobalSequenceId = globalSequenceId;
            var events = new List<EventObject>(_mdx.EventObjects ?? Array.Empty<EventObject>()) { eventObject };
            _mdx.EventObjects = events.ToArray();
        }

        private void ParseCamera()
        {
            var name = ReadString();
            var camera = new Camera();
            camera.Properties.Name = name;
            ExpectSymbol("{");
            var position = default(Vec3);
            var target = default(Vec3);
            var fov = 0f;
            var far = 0f;
            var near = 0f;
            while (true)
            {
                SkipCommas();
                if (CheckSymbol("}")) break;
                var isStatic = MatchWord("static");
                var prop = ReadWord().ToLowerInvariant();
                switch (prop)
                {
                    case "position": position = ReadVec3(); break;
                    case "fieldofview": fov = ReadFloat(); break;
                    case "farclip": far = ReadFloat(); break;
                    case "nearclip": near = ReadFloat(); break;
                    case "translation": camera.Translation = ReadStaticOrTransform(ReadVec3, isStatic); break;
                    case "rotation": camera.Rotation = ReadStaticOrTransform(ReadFloatBits, isStatic); break;
                    case "target":
                        ExpectSymbol("{");
                        while (true)
                        {
                            SkipCommas();
                            if (CheckSymbol("}")) break;
                            var tstatic = MatchWord("static");
                            var tp = ReadWord().ToLowerInvariant();
                            switch (tp)
                            {
                                case "position": target = ReadVec3(); break;
                                case "translation": camera.TargetTranslation = ReadStaticOrTransform(ReadVec3, tstatic); break;
                                default: throw Error($"Camera.Target 块不支持的字段 '{tp}'");
                            }
                        }
                        ExpectSymbol("}");
                        break;
                    default: throw Error($"Camera 块不支持的字段 '{prop}'");
                }
            }
            ExpectSymbol("}");
            camera.Properties.Position = position;
            camera.Properties.TargetPosition = target;
            camera.Properties.FiledOfView = BitConverter.SingleToUInt32Bits(fov);
            camera.Properties.FarClippingPlane = BitConverter.SingleToUInt32Bits(far);
            camera.Properties.NearClippingPlane = BitConverter.SingleToUInt32Bits(near);
            var cameras = new List<Camera>(_mdx.Cameras ?? Array.Empty<Camera>()) { camera };
            _mdx.Cameras = cameras.ToArray();
        }

        private void ParseCollisionShape()
        {
            var node = NewNode(ReadString(), Node.Flags.CollisionShape);
            var shape = new CollisionShape { Node = node };
            ParseScopedNode(ref node, (prop, _) =>
            {
                switch (prop.ToLowerInvariant())
                {
                    case "box":
                    case "plane":
                    case "sphere":
                    case "cylinder":
                        shape.Type = ParseEnum<CollisionShape.ShapeType>(prop);
                        break;
                    case "vertices":
                        var vertices = ReadArray(ReadVec3);
                        if (vertices.Length > 0) shape.Vertices1 = vertices[0];
                        if (vertices.Length > 1) shape.Vertices2 = vertices[1];
                        break;
                    case "boundsradius": shape.Radius = ReadFloat(); break;
                    default: throw Error($"CollisionShape 块不支持的字段 '{prop}'");
                }
            });
            shape.Node = node;
            var shapes = new List<CollisionShape>(_mdx.CollisionShapes ?? Array.Empty<CollisionShape>()) { shape };
            _mdx.CollisionShapes = shapes.ToArray();
        }

        private void ParseLight()
        {
            var node = NewNode(ReadString(), Node.Flags.Light);
            var properties = new Light.LocalProperties
            {
                Color = new Color { B = 1f, G = 1f, R = 1f },
                AmbientColor = new Color { B = 1f, G = 1f, R = 1f }
            };
            var light = new Light { node = node };
            ParseScopedNode(ref node, (prop, isStatic) =>
            {
                switch (prop.ToLowerInvariant())
                {
                    case "omnidirectional": properties.Type = Light.Type.Omni; break;
                    case "directional": properties.Type = Light.Type.Directional; break;
                    case "ambient": properties.Type = Light.Type.Ambient; break;
                    case "attenuationstart":
                        if (isStatic || !LooksLikeTransform()) properties.AttenuationStart = ReadFloat();
                        else light.AttenuationStartTransform = ReadTransform(ReadFloatBits);
                        break;
                    case "attenuationend":
                        if (isStatic || !LooksLikeTransform()) properties.AttenuationEnd = ReadFloat();
                        else light.AttenuationEndTransform = ReadTransform(ReadFloatBits);
                        break;
                    case "color":
                        if (isStatic || !LooksLikeTransform()) properties.Color = ReadColor();
                        else light.ColorTransform = ReadTransform(ReadColor);
                        break;
                    case "intensity":
                        if (isStatic || !LooksLikeTransform()) properties.Intensity = ReadFloat();
                        else light.IntensityTransform = ReadTransform(ReadFloat);
                        break;
                    case "ambcolor":
                    case "ambientcolor":
                        if (isStatic || !LooksLikeTransform()) properties.AmbientColor = ReadColor();
                        else light.AmbientColorTransform = ReadTransform(ReadColor);
                        break;
                    case "ambintensity":
                    case "ambientintensity":
                        if (isStatic || !LooksLikeTransform()) properties.AmbientIntensity = ReadFloat();
                        else light.AmbientIntensityTransform = ReadTransform(ReadFloat);
                        break;
                    case "visibility": light.VisibilityTransform = ReadStaticOrTransform(ReadFloat, isStatic); break;
                    default: throw Error($"Light 块不支持的字段 '{prop}'");
                }
            });
            light.node = node;
            light.Properties = properties;
            var lights = new List<Light>(_mdx.Lights ?? Array.Empty<Light>()) { light };
            _mdx.Lights = lights.ToArray();
        }

        private InvalidDataException Error(string message)
        {
            var token = Peek();
            return new InvalidDataException($"{_path}:{token.Line}:{token.Column}: {message}");
        }
    }
}
