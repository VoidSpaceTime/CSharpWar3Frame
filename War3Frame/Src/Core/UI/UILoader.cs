namespace War3Frame;

/// <summary>
/// UI 模板加载器：原生就绪后加载最小 FDF 模板集。
/// 当前只包含多行文本区（WF_TEXTAREA）及其滚动条；加载失败只告警，控件退回默认模板。
/// </summary>
public static class UILoader
{
    /// <summary>最小模板集 TOC 路径（相对地图根）。</summary>
    public const string DefaultToc = "UI\\War3Frame.toc";

    /// <summary>多行文本区模板名。</summary>
    public const string TextAreaTemplate = "WF_TEXTAREA";

    /// <summary>正文文字模板名。</summary>
    public const string TextTemplate = "WF_TEXT";

    /// <summary>次要文字模板名。</summary>
    public const string SmallTextTemplate = "WF_TEXT_SMALL";

    /// <summary>标题文字模板名。</summary>
    public const string TitleTextTemplate = "WF_TEXT_TITLE";

    /// <summary>面板底板模板名。</summary>
    public const string PanelTemplate = "WF_PANEL";

    private static bool _loaded;

    /// <summary>是否已尝试加载模板。</summary>
    public static bool TemplatesLoaded => _loaded;

    /// <summary>加载模板集；非原生环境或重复调用时直接返回。</summary>
    public static void LoadTemplates(string toc = DefaultToc)
    {
        if (_loaded || !UIRuntime.NativeReady)
            return;

        _loaded = true;
        try
        {
            FrameHelper.LoadToc(toc);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[War3Frame] UI 模板加载失败：{toc}（{ex.Message}），控件使用默认模板");
        }
    }

    /// <summary>测试隔离：允许重新尝试加载。</summary>
    public static void ResetForTest() => _loaded = false;
}
