namespace War3Frame;

/// <summary>
/// UI 主题：集中文本颜色与字体。
/// 控件显式设置颜色/字体后，主题不再覆盖该控件。
/// </summary>
public sealed class UITheme
{
    /// <summary>默认主题：白色文字、不指定字体（保持现有表现）。</summary>
    public static UITheme Default { get; } = new();

    /// <summary>文字透明度 0-255。</summary>
    public int TextAlpha { get; set; } = 255;

    /// <summary>文字红色通道 0-255。</summary>
    public int TextRed { get; set; } = 255;

    /// <summary>文字绿色通道 0-255。</summary>
    public int TextGreen { get; set; } = 255;

    /// <summary>文字蓝色通道 0-255。</summary>
    public int TextBlue { get; set; } = 255;

    /// <summary>字体文件；为空表示不覆盖控件字体。</summary>
    public string? FontFile { get; set; }

    /// <summary>字体高度；仅在 <see cref="FontFile"/> 非空时生效。</summary>
    public float FontHeight { get; set; }
}
