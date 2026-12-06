using System.Security.Cryptography;
using System.Text;

namespace War3FrameBuild.Execution;

/// <summary>内容摘要：覆盖文件相对路径与字节，忽略时间戳，用于判断地图与项目是否真的变化。</summary>
internal static class ContentHasher
{
    /// <summary>单个文件内容的 SHA256（大写十六进制）。</summary>
    internal static string OfFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    /// <summary>目录内容的 SHA256：按相对路径 Ordinal 排序后依次写入路径与文件字节。</summary>
    internal static string OfDirectory(string path)
    {
        using var sha = SHA256.Create();
        var files = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .OrderBy(p => Path.GetRelativePath(path, p), StringComparer.Ordinal);
        var buffer = new byte[64 * 1024];
        foreach (var file in files)
        {
            var relative = Encoding.UTF8.GetBytes(Path.GetRelativePath(path, file).Replace('\\', '/'));
            sha.TransformBlock(relative, 0, relative.Length, null, 0);
            using var stream = File.OpenRead(file);
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                sha.TransformBlock(buffer, 0, read, null, 0);
        }
        sha.TransformFinalBlock([], 0, 0);
        return Convert.ToHexString(sha.Hash!);
    }
}
