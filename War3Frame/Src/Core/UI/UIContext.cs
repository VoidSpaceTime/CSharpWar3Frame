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

    private static readonly List<UIContext> _activeContexts = [];

    /// <summary>当前已 Build 根控件的活动上下文。</summary>
    internal static IReadOnlyList<UIContext> ActiveContexts => _activeContexts;

    /// <summary>登记活动上下文，供主 tick 统一投影。</summary>
    internal static void RegisterActive(UIContext context)
    {
        if (!_activeContexts.Contains(context))
            _activeContexts.Add(context);
    }

    /// <summary>移除活动上下文；根控件销毁后不再参与主 tick 投影。</summary>
    internal static void UnregisterActive(UIContext context)
    {
        _activeContexts.Remove(context);
    }

    private readonly Dictionary<int, UIComponent> _hits = new();

    /// <summary>本上下文的根容器（由 UIKit.Build 写入）。</summary>
    public UIComponent? Root { get; internal set; }

    /// <summary>本上下文的 UI 主题；控件挂入上下文时应用。</summary>
    public UITheme Theme { get; set; } = UITheme.Default;

    /// <summary>当前获得焦点的控件（鼠标焦点；键盘导航仍 opt-in）。</summary>
    public UIComponent? Focused { get; private set; }

    /// <summary>切换焦点；同一控件重复调用无副作用。</summary>
    public void Focus(UIComponent? control)
    {
        if (ReferenceEquals(Focused, control))
            return;

        if (Focused is { IsDestroyed: false } previous)
            previous.SetFocused(false);

        Focused = control;
        control?.SetFocused(true);
    }

    /// <summary>按原生 Frame 句柄查找可聚焦控件（只看命中表）。</summary>
    internal UIComponent? FindByHandle(int handle)
    {
        if (handle == 0)
            return null;

        foreach (var control in _hits.Values)
        {
            if (control.Handle == handle)
                return control;
        }

        return null;
    }

    /// <summary>当前捕获指针的控件。</summary>
    public UIComponent? Capture { get; internal set; }

    /// <summary>当前悬停控件。</summary>
    public UIComponent? Hover { get; internal set; }

    /// <summary>本地按键按下事件；只在 Async tick 的输入派发中触发。</summary>
    public event Action<UIKeyEvent>? KeyDown;

    /// <summary>本地按键松开事件；只在 Async tick 的输入派发中触发。</summary>
    public event Action<UIKeyEvent>? KeyUp;

    /// <summary>派发按键按下事件。</summary>
    internal void RaiseKeyDown(UIKeyEvent keyEvent) => KeyDown?.Invoke(keyEvent);

    /// <summary>派发按键松开事件。</summary>
    internal void RaiseKeyUp(UIKeyEvent keyEvent) => KeyUp?.Invoke(keyEvent);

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

    /// <summary>最近一次布局解析处理的节点数（诊断用）。</summary>
    public int LastLayoutResolveNodes { get; internal set; }

    internal bool LayoutDirty { get; private set; }

    private readonly HashSet<UIComponent> _layoutQueue = [];

    /// <summary>把单个节点加入布局队列（去重）。</summary>
    internal void EnqueueLayout(UIComponent control)
    {
        if (_layoutQueue.Add(control))
            LayoutDirty = true;
    }

    /// <summary>把节点及其低节点闭包加入队列；依赖节点必须随源一起重算。</summary>
    internal void EnqueueLayoutClosure(UIComponent control)
    {
        if (!_layoutQueue.Add(control))
            return;

        control.AnchorDirty = true;
        LayoutDirty = true;
        foreach (var low in control.LowNodes)
            EnqueueLayoutClosure(low);
    }

    /// <summary>把整棵子树加入队列（新增子树或窗口 resize 使用）。</summary>
    internal void EnqueueLayoutTree(UIComponent control)
    {
        if (_layoutQueue.Add(control))
            LayoutDirty = true;

        foreach (var child in control.Children)
            EnqueueLayoutTree(child);

        foreach (var low in control.LowNodes)
            EnqueueLayoutClosure(low);
    }

    /// <summary>取走当前队列并清空，供一次布局解析消费。</summary>
    internal List<UIComponent> TakeLayoutQueue()
    {
        var nodes = new List<UIComponent>(_layoutQueue);
        _layoutQueue.Clear();
        return nodes;
    }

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

    /// <summary>测试复位：清空命中表、布局队列和输入状态，避免跨用例残留。</summary>
    internal void ResetForTests()
    {
        ResetInputState();
        _hits.Clear();
        _layoutQueue.Clear();
        LayoutDirty = false;
        Focused = null;
    }
}
