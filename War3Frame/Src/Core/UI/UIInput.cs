using System;
using System.Collections.Generic;

namespace War3Frame;

/// <summary>
/// UI 输入服务。消费原始队列，命中后直接投递控件 C# 事件，不创建 ECS 实体。
/// </summary>
public static class UIInput
{
    /// <summary>双击窗口默认 0.3 秒。</summary>
    public const float DoubleClickSeconds = 0.3f;

    private static UIComponent? _root;
    private static bool _nativeRegistered;
    private static readonly List<JTrigger> _triggers = [];

    /// <summary>当前派发根。面板创建后由 kit 或测试设置。</summary>
    public static UIComponent? Root
    {
        get => _root;
        set => _root = value;
    }

    /// <summary>
    /// 是否注册按键事件。默认关闭：部分 DzAPI 实现（如 YDWE 1.27）暴露了函数指针，
    /// 但调用会直接崩溃，无法通过指针探测区分；需要键盘输入的实现须自行开启并验证。
    /// </summary>
    public static bool EnableKeyEvents { get; set; }

    /// <summary>当前指针捕获。松开后清空。</summary>
    /// <summary>默认上下文中当前捕获指针的控件。</summary>
    public static UIComponent? Capture => UIContext.Default.Capture;

    /// <summary>War3 启动后注册一次全局鼠标、滚轮、移动和窗口缩放。回调只入队。</summary>
    public static void RegisterNative()
    {
        if (_nativeRegistered || !UIRuntime.NativeReady) return;
        _nativeRegistered = true;
        UIAdaptive.RefreshFromNative();

        // 各事件组独立探测：原版 1.27、KKWE、YDWE 暴露的 DzAPI 子集不同（例如 YDWE 有鼠标事件但没有按键事件）。
        // UI 输入属可选能力，缺失的组跳过，其余玩家、事件桥、同步与主计时器照常启动。
        var hasPointer = HasNative("DzTriggerRegisterMouseEventByCode");
        var hasMove = HasNative("DzTriggerRegisterMouseMoveEventByCode");
        var hasWheel = HasNative("DzTriggerRegisterMouseWheelEventByCode") && HasNative("DzGetWheelDelta");
        var hasResize = HasNative("DzTriggerRegisterWindowResizeEventByCode");
        var hasKey = HasNative("DzTriggerRegisterKeyEventByCode");
        if (!hasPointer || !hasMove || !hasWheel || !hasResize || !hasKey)
            Console.WriteLine($"[War3Frame] DzAPI 部分事件不可用，已跳过：pointer={hasPointer} move={hasMove} wheel={hasWheel} resize={hasResize} key={hasKey}");

        if (hasPointer)
        {
            RegisterButton(1, true, UIRawKind.LeftDown);
            RegisterButton(1, false, UIRawKind.LeftUp);
            RegisterButton(2, true, UIRawKind.RightDown);
            RegisterButton(2, false, UIRawKind.RightUp);
        }

        if (hasMove)
        {
            var move = JassApi.CreateTrigger();
            HandleHelper.HandleAdd(move);
            DzApi.DzTriggerRegisterMouseMoveEventByCode(move, true, () => EnqueuePointer(UIRawKind.Move, 0));
            _triggers.Add(move);
        }

        if (hasWheel)
        {
            var wheel = JassApi.CreateTrigger();
            HandleHelper.HandleAdd(wheel);
            DzApi.DzTriggerRegisterMouseWheelEventByCode(wheel, true, () => EnqueuePointer(UIRawKind.Wheel, DzApi.DzGetWheelDelta()));
            _triggers.Add(wheel);
        }

        if (hasResize)
        {
            var resize = JassApi.CreateTrigger();
            HandleHelper.HandleAdd(resize);
            DzApi.DzTriggerRegisterWindowResizeEventByCode(resize, true, () => UIInputQueue.Enqueue(new UIRawInput(UIRawKind.Resize, 0, 0, LocalPlayerIndex(), time: Game.AsyncTime)));
            _triggers.Add(resize);
        }

        if (hasKey && EnableKeyEvents) RegisterKeys();
        else if (hasKey) Console.WriteLine("[War3Frame] 按键事件未启用（UIInput.EnableKeyEvents=false），鼠标输入不受影响");
    }

    /// <summary>探测原生函数是否可用；未命中返回 0。</summary>
    private static bool HasNative(string name) => War3.GetNativeFunction(name) != IntPtr.Zero;

    /// <summary>按下即捕获，直到松开。</summary>
    public static void CapturePointer(UIComponent control) => control.Context.Capture = control;

    /// <summary>消费队列并投递事件。time 由帧循环传入。</summary>
    public static void Pump(float time)
    {
        var root = _root;
        if (root == null || root.IsDestroyed)
        {
            // 无派发根时丢弃本轮输入，避免积压的旧按下在之后设置的根上被当成点击或双击。
            // 窗口缩放仍需要在有根后重算一次，保留为一条待处理的 resize。
            var dropped = UIInputQueue.Drain();
            if (dropped.Exists(static input => input.Kind == UIRawKind.Resize))
                UIInputQueue.Enqueue(new UIRawInput(UIRawKind.Resize, 0, 0, LocalPlayerIndex(), time: Game.AsyncTime));
            return;
        }

        var batch = UIInputQueue.Drain();
        if (batch.Count == 0) return;
        PollFocus();
        var local = LocalPlayerIndex();
        foreach (var input in batch)
        {
            root = _root;
            if (root == null || root.IsDestroyed)
                break;

            if (input.Kind == UIRawKind.Resize)
            {
                MarkAllRootsResize();
                root.FlushLayout();
                continue;
            }

            if (input.Kind is UIRawKind.KeyDown or UIRawKind.KeyUp)
                continue;

            if (input.PlayerIndex != local) continue;
            root.FlushLayout();
            try
            {
                var inputTime = input.Time > 0f ? input.Time : time;
                DispatchTo(root, input, inputTime);
            }
            catch (Exception exception)
            {
                // 单个 UI 回调异常不应丢弃同批后续输入或中断 Async tick。
                Console.WriteLine($"[War3Frame] UI 输入回调异常 kind={input.Kind}: {exception.Message}");
            }
        }
    }

    /// <summary>主 tick 统一投影所有活动 UIContext 的脏变化，无输入时也执行。</summary>
    public static void ProjectAll()
    {
        if (UIInputQueue.ConsumeResize())
            MarkAllRootsResize();

        var defaultProjected = false;
        foreach (var context in UIContext.ActiveContexts)
        {
            if (ReferenceEquals(context, UIContext.Default))
                defaultProjected = true;
            if (context.Root is { IsDestroyed: false } activeRoot)
                activeRoot.FlushLayout();
        }

        if (!defaultProjected && _root is { IsDestroyed: false } fallbackRoot)
            fallbackRoot.FlushLayout();
    }

    /// <summary>窗口尺寸变化时刷新客户区尺寸并标记所有活动 UI 根，而非只标记默认根。</summary>
    private static void MarkAllRootsResize()
    {
        UIAdaptive.RefreshFromNative();
        var defaultMarked = false;
        foreach (var context in UIContext.ActiveContexts)
        {
            if (ReferenceEquals(context, UIContext.Default))
                defaultMarked = true;
            if (context.Root is { IsDestroyed: false } activeRoot)
                UILayout.MarkResize(activeRoot);
        }

        if (!defaultMarked && _root is { IsDestroyed: false } fallbackRoot)
            UILayout.MarkResize(fallbackRoot);
    }

    /// <summary>读取原生鼠标焦点并同步到默认上下文；非原生环境为空操作。</summary>
    public static void PollFocus()
    {
        PollFocus(UIContext.Default);
    }

    /// <summary>读取原生鼠标焦点并同步到指定上下文。</summary>
    public static void PollFocus(UIContext context)
    {
        if (!UIRuntime.NativeReady || context is null)
            return;

        context.Focus(context.FindByHandle(DzApi.DzGetMouseFocus()));
    }

    /// <summary>测试隔离。</summary>
    public static void ResetDispatch()
    {
        UIContext.Default.ResetInputState();
        _root = null;
    }

    /// <summary>
    /// 控件销毁时清理悬空引用：捕获、悬停与双击候选都不应继续指向已销毁控件。
    /// </summary>
    internal static void NotifyDestroyed(UIComponent control)
    {
        var context = control.Context;
        if (ReferenceEquals(context.Capture, control))
            context.Capture = null;

        if (ReferenceEquals(context.Hover, control))
            context.Hover = null;

        if (ReferenceEquals(context.LastPressed, control))
        {
            context.LastPressed = null;
            context.LastPressedTime = float.NegativeInfinity;
        }
    }

    /// <summary>向指定根容器派发一次输入；捕获/悬停/双击状态按根容器所属上下文隔离。</summary>
    public static void DispatchTo(UIComponent root, UIRawInput input, float time)
    {
        var context = root.Context;
        var hit = UILayout.Hit(root, input.X, input.Y, context.Capture);
        var pointer = new UIPointer(input.X, input.Y, ButtonOf(input.Kind), time);
        var kind = input.Kind;
        if (kind is UIRawKind.LeftDown or UIRawKind.RightDown)
        {
            if (hit.Winner != null)
            {
                context.Capture = hit.Winner;
                hit.Winner.RaiseDragStart(pointer);
                hit.Winner.RaisePressed(pointer);
                if (ReferenceEquals(context.LastPressed, hit.Winner)
                    && time - context.LastPressedTime <= DoubleClickSeconds)
                {
                    hit.Winner.RaiseDoublePressed(pointer);
                    context.LastPressed = null;
                    context.LastPressedTime = float.NegativeInfinity;
                }
                else
                {
                    context.LastPressed = hit.Winner;
                    context.LastPressedTime = time;
                }
            }

            return;
        }

        if (kind is UIRawKind.LeftUp or UIRawKind.RightUp)
        {
            var captured = context.Capture;
            var target = captured ?? hit.Winner;
            try
            {
                target?.RaiseReleased(pointer);
                captured?.RaiseDragStop(pointer);
            }
            finally
            {
                // 松开回调抛异常时也必须释放捕获，避免后续输入一直落到旧控件。
                context.Capture = null;
            }
            return;
        }

        if (kind == UIRawKind.Move)
        {
            var target = context.Capture ?? hit.Winner;
            if (context.Capture == null && !ReferenceEquals(context.Hover, hit.Winner))
            {
                context.Hover?.RaisePointerExited(pointer);
                hit.Winner?.RaisePointerEntered(pointer);
                context.Hover = hit.Winner;
            }

            target?.RaiseDrag(pointer);
            return;
        }

        if (kind == UIRawKind.Wheel)
            hit.Winner?.RaiseWheel(pointer, input.Wheel);
    }



    private static int ButtonOf(UIRawKind kind)
        => kind is UIRawKind.RightDown or UIRawKind.RightUp ? 2 : 1;

    private static void RegisterButton(int button, bool down, UIRawKind kind)
    {
        var trigger = JassApi.CreateTrigger();
        HandleHelper.HandleAdd(trigger);
        DzApi.DzTriggerRegisterMouseEventByCode(trigger, button, down ? 1 : 0, true, () => EnqueuePointer(kind, 0));
        _triggers.Add(trigger);
    }

    /// <summary>常用键各注册按下与松开一次。回调只入队，不派发焦点。</summary>
    private static void RegisterKeys()
    {
        Span<int> keys = stackalloc int[46];
        var count = 0;
        keys[count++] = 0x08;
        keys[count++] = 0x09;
        keys[count++] = 0x0D;
        keys[count++] = 0x1B;
        keys[count++] = 0x20;
        for (var key = 0x25; key <= 0x28; key++)
            keys[count++] = key;
        for (var key = 0x30; key <= 0x39; key++)
            keys[count++] = key;
        for (var key = 0x41; key <= 0x5A; key++)
            keys[count++] = key;

        for (var i = 0; i < count; i++)
        {
            var key = keys[i];
            RegisterKey(key, 1, UIRawKind.KeyDown);
            RegisterKey(key, 0, UIRawKind.KeyUp);
        }
    }

    /// <summary>注册单个按键。status 与鼠标一致：1 按下，0 松开。</summary>
    private static void RegisterKey(int key, int status, UIRawKind kind)
    {
        var trigger = JassApi.CreateTrigger();
        HandleHelper.HandleAdd(trigger);
        DzApi.DzTriggerRegisterKeyEventByCode(trigger, key, status, true, () => EnqueueKey(kind));
        _triggers.Add(trigger);
    }

    /// <summary>按键回调只记录键码与玩家。</summary>
    private static void EnqueueKey(UIRawKind kind)
    {
        if (!UIRuntime.NativeReady) return;
        var player = JassApi.GetPlayerId(DzApi.DzGetTriggerKeyPlayer());
        UIInputQueue.Enqueue(new UIRawInput(kind, 0, 0, player, 0, DzApi.DzGetTriggerKey(), Game.AsyncTime));
    }

    private static void EnqueuePointer(UIRawKind kind, int wheel)
    {
        var player = LocalPlayerIndex();
        if (!UIRuntime.NativeReady) return;
        var width = Math.Max(1, DzApi.DzGetClientWidth());
        var height = Math.Max(1, DzApi.DzGetClientHeight());
        var x = DzApi.DzGetMouseXRelative() / width * 0.8f;
        var y = DzApi.DzGetMouseYRelative() / height * 0.6f;
        UIInputQueue.Enqueue(new UIRawInput(kind, x, y, player, wheel, time: Game.AsyncTime));
    }

    private static int LocalPlayerIndex()
    {
        if (!UIRuntime.NativeReady) return 0;
        return JassApi.GetPlayerId(JassApi.GetLocalPlayer());
    }
}
