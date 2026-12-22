using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace FastMDX;

using static MainBlocks;

public partial class MDX
{
    private const uint VERSION = 800u;

    public MDX()
    {
    }

    /// <summary>读取二进制模型；自定义 .mdl 也必须是二进制 MDX。</summary>
    public MDX(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1, false);
        if (Path.GetExtension(filePath).Equals(".mdl", StringComparison.OrdinalIgnoreCase) && !HasMdxSignature(stream))
            throw new NotSupportedException($"不支持文本 MDL 或非 MDLX 格式的 .mdl，请使用二进制 MDX: {filePath}");
        LoadFrom(stream, stream.Length);
    }

    /// <summary>只检查文件签名，不依赖文本模型的字符编码，并恢复读取位置。</summary>
    private static bool HasMdxSignature(Stream stream)
    {
        Span<byte> signature = stackalloc byte[4];
        if (stream.Length < signature.Length)
            return false;

        stream.ReadExactly(signature);
        stream.Position = 0;
        return signature.SequenceEqual("MDLX"u8);
    }

    public MDX(Stream stream)
    {
        LoadFrom(stream, stream.Length - stream.Position);
    }

    public MDX(Stream stream, uint fileSize)
    {
        LoadFrom(stream, fileSize);
    }

    private unsafe void LoadFrom(Stream stream, long fileSize)
    {
        if (fileSize < sizeof(MDXHeader) || fileSize > int.MaxValue)
            throw new ParsingException();

        var mdxHeader = new MDXHeader();
        stream.ReadExactly(new Span<byte>(&mdxHeader, sizeof(MDXHeader)));
        if (!mdxHeader.Check())
            throw new Exception("Not a MDX file!");

        if (mdxHeader.version != VERSION)
            throw new Exception("Not supported file version!");

        fileSize -= sizeof(MDXHeader);
        if (fileSize == 0)
            return;

        using var ds = new DataStream((uint)fileSize);
        stream.ReadExactly(new Span<byte>(ds.Pointer, (int)fileSize));

        var unknownBlocks = new List<BinaryBlock>();

        while (ds.Offset < ds.Size)
        {
            var blockHeader = ds.ReadStruct<BlockHeader>();
            ds.CheckReadBounds(blockHeader.size);

            _knownParsers.TryGetValue(blockHeader.tag, out var parser);

            if (parser is null)
                unknownBlocks.Add(new BinaryBlock
                    { Tag = blockHeader.tag, Data = ds.ReadStructArray<byte>(blockHeader.size) });
            else
                parser.ReadFrom(this, ds, blockHeader.size);
        }

        if (unknownBlocks.Count > 0)
            UnknownBlocks = unknownBlocks.ToArray();
    }

    public void SaveTo(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Write, 1, false);
        SaveTo(stream);
        stream.Flush(true);
    }

    public unsafe void SaveTo(Stream stream)
    {
        using var ds = new DataStream();

        var mdxHeader = new MDXHeader();
        mdxHeader.Default();
        mdxHeader.version = VERSION;

        ds.WriteStruct(ref mdxHeader);

        foreach (var parser in _knownParsers)
            if (parser.Value.HasData(this))
            {
                ds.WriteStruct(parser.Key);

                var offset = ds.Offset;
                ds.Skip(sizeof(uint));

                parser.Value.WriteTo(this, ds);

                ds.SetValueAt(offset, ds.Offset - (offset + sizeof(uint)));
            }

        if (UnknownBlocks?.Length > 0)
            foreach (var block in UnknownBlocks)
                if (block?.Data?.Length > 0)
                {
                    ds.WriteStruct(block.Tag);
                    ds.WriteStructArray(block.Data);
                }

        stream.Write(new ReadOnlySpan<byte>(ds.Pointer, (int)ds.Offset));
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct MDXHeader
    {
        internal MainBlocks header, versionHeader;
        internal uint versionSize, version;

        internal bool Check()
        {
            return header == MDLX && versionHeader == VERS && versionSize == sizeof(uint);
        }

        internal void Default()
        {
            header = MDLX;
            versionHeader = VERS;
            versionSize = sizeof(uint);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlockHeader
    {
        internal MainBlocks tag;
        internal uint size;
    }
}

public class BinaryBlock
{
    public byte[] Data;
    public MainBlocks Tag;
}
