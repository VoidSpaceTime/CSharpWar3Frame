using System.Diagnostics;

namespace War3FrameBuild.Execution;

/// <summary>按可执行文件名采集客户端进程 ID 快照，用于核实启动器是否真的拉起了新客户端。</summary>
internal static class ClientProcessProbe
{
    /// <summary>返回当前进程 ID 快照；读取失败时返回 null，表示无法核实。</summary>
    public static IReadOnlySet<int>? TrySnapshot(string processName)
    {
        try
        {
            var ids = new HashSet<int>();
            foreach (var process in Process.GetProcessesByName(processName))
                using (process) ids.Add(process.Id);
            return ids;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
