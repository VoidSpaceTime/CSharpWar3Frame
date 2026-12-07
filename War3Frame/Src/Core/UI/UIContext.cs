using System.Collections.Generic;

namespace War3Frame;

/// <summary>
/// UI 上下文：命中表与根容器的归属单位。
/// 默认上下文承接现有静态 API；额外实例用于多套 UI 并存与测试隔离。
/// </summary>
public sealed class UIContext
{
    /// <summary>进程内默认上下文，静态门面都转调它。</summary>
    public static UIContext Default { get; } = new();

    private readonly Dictionary<int, UIComponent> _hits = new();

    /// <summary>本上下文的根容器（由 UIKit.Build 写入）。</summary>
    public UIComponent? Root { get; internal set; }

    /// <summary>当前捕获指针的控件。</summary>
    public UIComponent? Capture { get; internal set; }

    /// <summary>当前悬停控件。</summary>
    public UIComponent? Hover { get; internal set; }

    internal UIComponent? LastPressed;
    internal float LastPressedTime = float.NegativeInfinity;

    /// <summary>清空输入派发状态（测试隔离与上下文销毁时使用）。</summary>
    internal void ResetInputState()
    {
        Capture = null;
        Hover = null;
        LastPressed = null;
        LastPressedTime = float.NegativeInfinity;
    }

    /// <summary>当前进入命中集的控件数量。</summary>
    public int HitCount => _hits.Count;

    /// <summary>布局真正执行解析的次数（诊断用；无脏变化时不增加）。</summary>
    public int LayoutResolveCount { get; internal set; }

    internal bool LayoutDirty { get; private set; }

    internal void MarkLayoutDirty() => LayoutDirty = true;

    internal void ClearLayoutDirty() => LayoutDirty = false;

    /// <summary>控件是否属于本上下文的命中集。</summary>
    public bool Contains(UIComponent control) => _hits.ContainsKey(control.ControlId);

    internal IReadOnlyCollection<UIComponent> Hits => _hits.Values;

    internal void AddHit(UIComponent control)
    {
        if (!control.AnchorResolved || !control.Interactive || !control.IsVisibleEffective)
            return;

        _hits[control.ControlId] = control;
    }

    internal void RemoveHit(UIComponent control) => _hits.Remove(control.ControlId);

    internal void ClearHits() => _hits.Clear();
}
