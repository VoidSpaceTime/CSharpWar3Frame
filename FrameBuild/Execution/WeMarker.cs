namespace War3FrameBuild.Execution;

/// <summary>
/// WE 打开时的内容快照。旧格式（空文件或无键值）解析为 null，按「项目侧已变」处理。
/// </summary>
internal sealed record WeMarker(string MapHash, string ProjectHash)
{
    /// <summary>序列化为 <c>map=</c> / <c>project=</c> 两行。</summary>
    internal string Serialize() => $"map={MapHash}\nproject={ProjectHash}\n";

    /// <summary>读取标记；缺失或旧格式返回 null。</summary>
    internal static WeMarker? TryRead(string path)
    {
        if (!File.Exists(path)) return null;
        string? map = null;
        string? project = null;
        foreach (var line in File.ReadAllLines(path))
        {
            var index = line.IndexOf('=');
            if (index <= 0) continue;
            var key = line[..index].Trim();
            var value = line[(index + 1)..].Trim();
            if (key == "map") map = value;
            else if (key == "project") project = value;
        }
        return string.IsNullOrEmpty(map) || string.IsNullOrEmpty(project) ? null : new WeMarker(map, project);
    }
}
