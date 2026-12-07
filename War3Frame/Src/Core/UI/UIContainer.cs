namespace War3Frame;

/// <summary>按方向自动排布子控件：先测量最小尺寸，再把剩余空间分配给声明扩展的子控件。</summary>
public abstract class UIBoxContainer : UIComponent, ILayout
{
    private bool _arranging;

    /// <summary>子控件间距，屏幕比例。</summary>
    public float Spacing { get; set; }

    /// <summary>构造容器。</summary>
    protected UIBoxContainer(int parent, bool vertical) : base(parent)
    {
        Vertical = vertical;
        MouseFilter = MouseFilter.Ignore;
        Interactive = false;
    }

    /// <summary>true 为竖排。</summary>
    protected bool Vertical { get; }

    /// <summary>子节点加入后重排。</summary>
    protected override void OnChildAdded(UIComponent child) => Arrange();

    /// <summary>自身尺寸变化后重排。</summary>
    protected override void OnSizeChanged() => Arrange();

    /// <summary>子控件尺寸变化后重排。</summary>
    protected internal override void OnChildGeometryChanged() => Arrange();

    /// <summary>本容器完成批算后重排。</summary>
    internal override void OnResolved() => Arrange();

    /// <summary>测量：主轴为子节点最小尺寸之和加间距，交叉轴取最大。</summary>
    public UIVec Measure()
    {
        var main = 0f;
        var cross = 0f;
        var count = 0;
        foreach (var child in Children)
        {
            if (child.IsDestroyed) continue;
            var min = child.LayoutMinSize;
            main += Vertical ? min.Y : min.X;
            cross = MathF.Max(cross, Vertical ? min.X : min.Y);
            count++;
        }

        if (count > 1)
            main += Spacing * (count - 1);

        return Vertical ? new UIVec(cross, main) : new UIVec(main, cross);
    }

    /// <summary>按当前矩形排布：满足最小尺寸后，把剩余主轴空间均分给扩展项。</summary>
    public void Arrange()
    {
        if (_arranging || !AnchorResolved) return;
        _arranging = true;

        var children = new List<UIComponent>();
        foreach (var child in Children)
        {
            if (!child.IsDestroyed)
                children.Add(child);
        }

        var needed = 0f;
        var expandCount = 0;
        foreach (var child in children)
        {
            var min = child.LayoutMinSize;
            needed += Vertical ? min.Y : min.X;
            if (Vertical ? child.ExpandHeight : child.ExpandWidth)
                expandCount++;
        }

        needed += Spacing * Math.Max(0, children.Count - 1);
        var available = Vertical ? Anchor.H : Anchor.W;
        var extra = MathF.Max(0f, available - needed);
        var share = expandCount > 0 ? extra / expandCount : 0f;

        var cursor = Vertical ? Anchor.Y + Anchor.H * 0.5f : Anchor.X - Anchor.W * 0.5f;
        foreach (var child in children)
        {
            var min = child.LayoutMinSize;
            var expanded = Vertical ? child.ExpandHeight : child.ExpandWidth;
            var mainSize = (Vertical ? min.Y : min.X) + (expanded ? share : 0f);
            var crossSize = Vertical ? Anchor.W : Anchor.H;

            child.Size = Vertical ? new UIVec(crossSize, mainSize) : new UIVec(mainSize, crossSize);
            var center = Vertical ? cursor - mainSize * 0.5f : cursor + mainSize * 0.5f;
            child.Position = Vertical ? new UIVec(Anchor.X, center) : new UIVec(center, Anchor.Y);

            cursor = Vertical ? cursor - mainSize - Spacing : cursor + mainSize + Spacing;
        }

        _arranging = false;
    }
}

/// <summary>竖排容器。</summary>
public sealed class VBoxContainer : UIBoxContainer
{
    /// <summary>构造竖排容器。</summary>
    public VBoxContainer(int parent) : base(parent, true)
    {
    }
}

/// <summary>横排容器。</summary>
public sealed class HBoxContainer : UIBoxContainer
{
    /// <summary>构造横排容器。</summary>
    public HBoxContainer(int parent) : base(parent, false)
    {
    }
}

/// <summary>把唯一子控件居中到容器矩形。</summary>
public sealed class CenterContainer : UIComponent, ILayout
{
    private bool _arranging;

    /// <summary>构造居中容器。</summary>
    public CenterContainer(int parent) : base(parent)
    {
        MouseFilter = MouseFilter.Ignore;
        Interactive = false;
    }

    /// <summary>子节点加入后重排。</summary>
    protected override void OnChildAdded(UIComponent child) => Arrange();

    /// <summary>自身尺寸变化后重排。</summary>
    protected override void OnSizeChanged() => Arrange();

    /// <summary>本容器完成批算后重排。</summary>
    internal override void OnResolved() => Arrange();

    /// <summary>测量：取第一个有效子节点的最小尺寸。</summary>
    public UIVec Measure()
    {
        foreach (var child in Children)
        {
            if (!child.IsDestroyed)
                return child.LayoutMinSize;
        }

        return new UIVec(0f, 0f);
    }

    /// <summary>居中第一个有效子控件。</summary>
    public void Arrange()
    {
        if (_arranging || !AnchorResolved) return;
        _arranging = true;
        foreach (var child in Children)
        {
            if (child.IsDestroyed) continue;
            child.Position = new UIVec(Anchor.X, Anchor.Y);
            break;
        }

        _arranging = false;
    }
}

/// <summary>按四边距收缩子控件。</summary>
public sealed class MarginContainer : UIComponent, ILayout
{
    private bool _arranging;

    /// <summary>四边距，屏幕比例。</summary>
    public float Margin { get; set; }

    /// <summary>构造边距容器。</summary>
    public MarginContainer(int parent) : base(parent)
    {
        MouseFilter = MouseFilter.Ignore;
        Interactive = false;
    }

    /// <summary>子节点加入后重排。</summary>
    protected override void OnChildAdded(UIComponent child) => Arrange();

    /// <summary>自身尺寸变化后重排。</summary>
    protected override void OnSizeChanged() => Arrange();

    /// <summary>本容器完成批算后重排。</summary>
    internal override void OnResolved() => Arrange();

    /// <summary>测量：第一个有效子节点的最小尺寸加上四边距。</summary>
    public UIVec Measure()
    {
        foreach (var child in Children)
        {
            if (child.IsDestroyed) continue;
            var min = child.LayoutMinSize;
            return new UIVec(min.X + Margin * 2f, min.Y + Margin * 2f);
        }

        return new UIVec(Margin * 2f, Margin * 2f);
    }

    /// <summary>把子控件缩进到内矩形。</summary>
    public void Arrange()
    {
        if (_arranging || !AnchorResolved) return;
        _arranging = true;
        var width = Math.Max(0f, Anchor.W - Margin * 2f);
        var height = Math.Max(0f, Anchor.H - Margin * 2f);
        foreach (var child in Children)
        {
            if (child.IsDestroyed) continue;
            child.Size = new UIVec(width, height);
            child.Position = new UIVec(Anchor.X, Anchor.Y);
        }

        _arranging = false;
    }
}
