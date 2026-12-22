using Serilog;
using War3FrameBuild.Extension;

namespace War3FrameBuild.Execution;

/// <summary>隔离构建副作用；最终路径固定，地图发布失败时恢复原模块目录。</summary>
internal sealed class BuildWorkspace : IDisposable
{
    private readonly string _destination;
    private readonly string _backup;
    internal string WorkingDirectory { get; }
    /// <summary>本次是否实际复制了具备必需输入的历史构建目录。</summary>
    internal bool CacheHit { get; }

    internal BuildWorkspace(string destination, bool copyPrevious)
    {
        _destination = Path.GetFullPath(destination);
        var parent = Path.GetDirectoryName(_destination) ?? throw new ArgumentException("不能用文件系统根作为构建目录");
        Directory.CreateDirectory(parent);
        var suffix = Guid.NewGuid().ToString("N");
        WorkingDirectory = _destination + ".staging-" + suffix;
        _backup = _destination + ".previous-" + suffix;
        Directory.CreateDirectory(WorkingDirectory);
        try
        {
            // ProcessCallback 会预先创建最终 map 目录以解析 8.3 路径；空壳或缺少必要输入的缓存须重建。
            if (copyPrevious && HasRestorableContent(_destination))
            {
                DirectoryExtensions.CopyDir(_destination, WorkingDirectory);
                CacheHit = true;
            }
        }
        catch
        {
            Directory.Delete(WorkingDirectory, true);
            throw;
        }
    }

    /// <summary>判断历史目录是否含有已发布的载荷与重新打包所需的输入。</summary>
    private static bool HasRestorableContent(string destination) =>
        HasLniMarker(Path.Combine(destination, ".w3x"))
        && (HasContent(Path.Combine(destination, "map", "war3map.j"))
            || HasContent(Path.Combine(destination, "map", "scripts", "war3map.j")))
        && HasContent(Path.Combine(destination, "map", "callback"))
        && HasContent(Path.Combine(destination, "map", "project.dll"))
        && Directory.Exists(Path.Combine(destination, "table"))
        && Directory.Exists(Path.Combine(destination, "resource"))
        && Directory.Exists(Path.Combine(destination, "w3x2lni"));

    /// <summary>按 w2l 的 LNI 判定读取从第 9 字节开始的四字节签名。</summary>
    private static bool HasLniMarker(string path)
    {
        if (!File.Exists(path)) return false;
        using var stream = File.OpenRead(path);
        if (stream.Length < 12) return false;
        stream.Position = 8;
        Span<byte> signature = stackalloc byte[4];
        return stream.ReadAtLeast(signature, signature.Length, throwOnEndOfStream: false) == signature.Length
            && signature.SequenceEqual("W2L\u0001"u8);
    }

    /// <summary>关键缓存文件即使路径仍存在，空文件也不能用于重新打包。</summary>
    private static bool HasContent(string path)
    {
        var file = new FileInfo(path);
        return file.Exists && file.Length > 0;
    }

    internal void Commit(string stagedMap, string destinationMap)
    {
        var hadPrevious = Directory.Exists(_destination);
        if (hadPrevious) Directory.Move(_destination, _backup);
        var installed = false;
        try
        {
            Directory.Move(WorkingDirectory, _destination);
            installed = true;
            File.Move(stagedMap, destinationMap, true);
        }
        catch
        {
            if (installed) Directory.Move(_destination, WorkingDirectory);
            if (hadPrevious) Directory.Move(_backup, _destination);
            throw;
        }
        if (hadPrevious)
        {
            try { Directory.Delete(_backup, true); }
            catch (IOException exception) { Log.Warning(exception, "构建已发布，旧模块目录稍后可清理: {Path}", _backup); }
            catch (UnauthorizedAccessException exception) { Log.Warning(exception, "构建已发布，旧模块目录稍后可清理: {Path}", _backup); }
        }
    }

    public void Dispose()
    {
        // 两个待清理位置均由本对象创建的唯一名称持有，绝不清理最终发布目录。
        if (Directory.Exists(WorkingDirectory)) Directory.Delete(WorkingDirectory, true);
    }
}
