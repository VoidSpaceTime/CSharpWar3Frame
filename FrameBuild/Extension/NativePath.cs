using System.Runtime.InteropServices;
using System.Text;

namespace War3FrameBuild.Extension;

/// <summary>
/// Windows 原生路径辅助。
/// JIT 回调仍通过 ANSI 的 LoadLibraryA/SetDllDirectoryA 加载模块；
/// 把构建目录转换为 8.3 短路径，可避开非 ANSI 字符导致的加载失败。
/// </summary>
public static class NativePath
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetShortPathName(string longPath, StringBuilder shortPath, int bufferLength);

    /// <summary>
    /// 返回路径的 8.3 短路径；路径不存在或系统未启用短名时返回规范化后的原路径。
    /// </summary>
    public static string Shorten(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return path;

        var full = Path.GetFullPath(path);
        var buffer = new StringBuilder(260);
        var length = GetShortPathName(full, buffer, buffer.Capacity);
        if (length <= 0)
            return full;

        if (length >= buffer.Capacity)
        {
            buffer = new StringBuilder(length + 1);
            length = GetShortPathName(full, buffer, buffer.Capacity);
            if (length <= 0)
                return full;
        }

        return buffer.ToString().TrimEnd('\0');
    }
}
