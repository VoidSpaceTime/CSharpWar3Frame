namespace War3Frame;

/// <summary>
/// 分辨率自适应换算：以 4:3 为逻辑空间，把按宽高比设计的比例值换算到当前客户区。
/// 公式与 xlik 一致：宽基准 = clientWidth/4，高基准 = clientHeight/3。
/// </summary>
public static class UIAdaptive
{
    private static float _clientWidth = 4f;
    private static float _clientHeight = 3f;

    /// <summary>当前客户区宽度（逻辑像素）。</summary>
    public static float ClientWidth => _clientWidth;

    /// <summary>当前客户区高度（逻辑像素）。</summary>
    public static float ClientHeight => _clientHeight;

    /// <summary>写入客户区尺寸；非有限或非正数回退 4:3（换算为单位 1）。</summary>
    public static void SetClientSize(float width, float height)
    {
        _clientWidth = float.IsFinite(width) && width > 0f ? width : 4f;
        _clientHeight = float.IsFinite(height) && height > 0f ? height : 3f;
    }

    /// <summary>从原生读取客户区尺寸；非原生环境或 DzAPI 缺失时保持当前值。</summary>
    public static void RefreshFromNative()
    {
        if (!UIRuntime.NativeReady)
            return;

        if (War3.GetNativeFunction("DzGetClientWidth") == IntPtr.Zero
            || War3.GetNativeFunction("DzGetClientHeight") == IntPtr.Zero)
            return;

        SetClientSize(DzApi.DzGetClientWidth(), DzApi.DzGetClientHeight());
    }

    /// <summary>横向比例换算。</summary>
    public static float ScaleX(float value) => Scale(value, HorizontalBase);

    /// <summary>纵向比例换算。</summary>
    public static float ScaleY(float value) => Scale(value, VerticalBase);

    /// <summary>把已换算的横向比例还原到 4:3 逻辑空间。</summary>
    public static float UnscaleX(float value) => Unscale(value, HorizontalBase);

    /// <summary>把已换算的纵向比例还原到 4:3 逻辑空间。</summary>
    public static float UnscaleY(float value) => Unscale(value, VerticalBase);

    /// <summary>当前是否比 4:3 更宽。</summary>
    public static bool IsWideScreen => _clientWidth / _clientHeight > 4f / 3f;

    private static float HorizontalBase => _clientWidth / 4f;

    private static float VerticalBase => _clientHeight / 3f;

    private static float Scale(float value, float baseValue)
    {
        if (value == 0f)
            return 0f;

        var min = MathF.Min(HorizontalBase, VerticalBase);
        return value * min / baseValue;
    }

    private static float Unscale(float value, float baseValue)
    {
        var min = MathF.Min(HorizontalBase, VerticalBase);
        return min == 0f ? value : value * baseValue / min;
    }
}
