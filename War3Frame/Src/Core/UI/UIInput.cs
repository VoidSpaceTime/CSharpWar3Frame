using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;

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
    /// 是否启用按键输入。默认关闭；开启后在 JASS trigger action 内用字符串函数名版
    /// `DzTriggerRegisterKeyEvent` 注册按键回调；不调用 `DzTriggerRegisterKeyEventByCode`。
    /// </summary>
    public static bool EnableKeyEvents { get; set; }

    /// <summary>默认上下文的按键按下事件门面。</summary>
    public static event Action<UIKeyEvent>? KeyDown
    {
        add => UIContext.Default.KeyDown += value;
        remove => UIContext.Default.KeyDown -= value;
    }

    /// <summary>默认上下文的按键松开事件门面。</summary>
    public static event Action<UIKeyEvent>? KeyUp
    {
        add => UIContext.Default.KeyUp += value;
        remove => UIContext.Default.KeyUp -= value;
    }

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
        // 指针/移动/滚轮/缩放与按键一致，使用字符串函数名版注册（KKWE 下 ByCode 回调不触发）。
        var hasPointer = HasNative("DzTriggerRegisterMouseEvent");
        var hasMove = HasNative("DzTriggerRegisterMouseMoveEvent");
        var hasWheel = HasNative("DzTriggerRegisterMouseWheelEvent") && HasNative("DzGetWheelDelta");
        var hasResize = HasNative("DzTriggerRegisterWindowResizeEvent");
        var hasKey = HasNative("DzTriggerRegisterKeyEvent")
            && HasNative("DzGetTriggerKey")
            && HasNative("DzGetTriggerKeyPlayer")
            && HasNative("DzIsWindowActive")
            && HasNative("DzIsChatBoxOpen");
        if (!hasPointer || !hasMove || !hasWheel || !hasResize || !hasKey)
            Console.WriteLine($"[War3Frame] DzAPI 部分事件不可用，已跳过：pointer={hasPointer} move={hasMove} wheel={hasWheel} resize={hasResize} key={hasKey}");

        if (hasKey && EnableKeyEvents) RegisterKeys();
        else if (hasKey) Console.WriteLine("[War3Frame] 按键事件未启用（UIInput.EnableKeyEvents=false），鼠标输入不受影响");
        RegisterPointerEventsDeferred(hasPointer, hasMove, hasWheel, hasResize);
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

            if (input.PlayerIndex != local) continue;

            if (input.Kind is UIRawKind.KeyDown or UIRawKind.KeyUp)
            {
                try
                {
                    var inputTime = input.Time > 0f ? input.Time : time;
                    DispatchKey(root.Context, input, inputTime);
                }
                catch (Exception exception)
                {
                    Console.WriteLine($"[War3Frame] UI 按键回调异常 kind={input.Kind}: {exception.Message}");
                }
                continue;
            }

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

    /// <summary>默认上下文键盘轮询：查询指定键当前是否按下；原生不可用时返回 false。</summary>
    public static bool IsKeyDown(UIKey key) => IsKeyDown((int)key);

    /// <summary>默认上下文键盘轮询：使用原始虚拟键码查询；原生不可用时返回 false。</summary>
    public static bool IsKeyDown(int keyCode)
    {
        if (!UIRuntime.NativeReady || !HasNative("DzIsKeyDown"))
            return false;

        return DzApi.DzIsKeyDown(keyCode);
    }

    /// <summary>向指定上下文派发一次本地按键事件。</summary>
    private static void DispatchKey(UIContext context, UIRawInput input, float time)
    {
        var keyEvent = new UIKeyEvent((UIKey)input.Key, input.Key, input.PlayerIndex, time);
        if (input.Kind == UIRawKind.KeyDown)
            context.RaiseKeyDown(keyEvent);
        else
            context.RaiseKeyUp(keyEvent);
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

    private static readonly Action MouseLeftDownCallback = () => EnqueuePointer(UIRawKind.LeftDown, 0);
    private static readonly Action MouseLeftUpCallback = () => EnqueuePointer(UIRawKind.LeftUp, 0);
    private static readonly Action MouseRightDownCallback = () => EnqueuePointer(UIRawKind.RightDown, 0);
    private static readonly Action MouseRightUpCallback = () => EnqueuePointer(UIRawKind.RightUp, 0);
    private static readonly Action MouseMoveCallback = () => EnqueuePointer(UIRawKind.Move, 0);
    private static readonly Action MouseWheelCallback = () => EnqueuePointer(UIRawKind.Wheel, DzApi.DzGetWheelDelta());
    private static readonly Action WindowResizeCallback = () => UIInputQueue.Enqueue(new UIRawInput(UIRawKind.Resize, 0, 0, LocalPlayerIndex(), time: Game.AsyncTime));

    /// <summary>延后到首个 Sync tick 注册指针事件，避免地图初始化回调中重入原生事件。</summary>
    private static void RegisterPointerEventsDeferred(bool hasPointer, bool hasMove, bool hasWheel, bool hasResize)
    {
        if (!hasPointer && !hasMove && !hasWheel && !hasResize)
            return;

        Action<UpdateTick>? once = null;
        once = _ =>
        {
            if (once != null)
                Game.Tick -= once;
            RegisterPointerEvents(hasPointer, hasMove, hasWheel, hasResize);
        };
        Game.Tick += once;
    }

    /// <summary>
    /// 在 JASS trigger action 上下文中用字符串函数名版原生 API 注册指针/移动/滚轮/缩放事件（sync=false），
    /// 回调只入队等待 Async tick 派发。
    /// </summary>
    private static void RegisterPointerEvents(bool hasPointer, bool hasMove, bool hasWheel, bool hasResize)
    {
        if (!hasPointer && !hasMove && !hasWheel && !hasResize)
            return;

        if (TryCreateTrigger("UI 输入注册") is not { } bootstrap)
            return;

        JassApi.TriggerAddAction(bootstrap, () =>
        {
            if (hasPointer)
            {
                RegisterMouseButton(1, true, "鼠标左键按下", MouseLeftDownCallback);
                RegisterMouseButton(1, false, "鼠标左键松开", MouseLeftUpCallback);
                RegisterMouseButton(2, true, "鼠标右键按下", MouseRightDownCallback);
                RegisterMouseButton(2, false, "鼠标右键松开", MouseRightUpCallback);
            }

            if (hasMove && TryCreateTrigger("鼠标移动") is { } move && TryGetNamedCallback(MouseMoveCallback, out var moveName))
            {
                DzApi.DzTriggerRegisterMouseMoveEvent(move, false, moveName);
                _triggers.Add(move);
            }

            if (hasWheel && TryCreateTrigger("鼠标滚轮") is { } wheel && TryGetNamedCallback(MouseWheelCallback, out var wheelName))
            {
                DzApi.DzTriggerRegisterMouseWheelEvent(wheel, false, wheelName);
                _triggers.Add(wheel);
            }

            if (hasResize && TryCreateTrigger("窗口缩放") is { } resize && TryGetNamedCallback(WindowResizeCallback, out var resizeName))
            {
                DzApi.DzTriggerRegisterWindowResizeEvent(resize, false, resizeName);
                _triggers.Add(resize);
            }
        });
        JassApi.TriggerExecute(bootstrap);
    }

    private static void RegisterMouseButton(int button, bool down, string label, Action callback)
    {
        if (TryCreateTrigger(label) is not { } trigger)
            return;

        if (!TryGetNamedCallback(callback, out var name))
            return;

        DzApi.DzTriggerRegisterMouseEvent(trigger, button, down ? 1 : 0, false, name);
        _triggers.Add(trigger);
    }

    /// <summary>获取 UI 原生事件具名回调函数名；创建失败时输出诊断并返回 false。</summary>
    private static bool TryGetNamedCallback(Action callback, out string name)
    {
        name = War3.GetOrCreateNamedCodeName(callback);
        if (name.Length != 0)
            return true;

        Console.WriteLine("[War3Frame] 创建 UI 原生事件具名回调失败，已跳过该组");
        return false;
    }

    /// <summary>创建输入触发器并登记句柄；返回 0 句柄时输出诊断并返回 null，调用方跳过注册。</summary>
    private static JTrigger? TryCreateTrigger(string label)
    {
        var trigger = JassApi.CreateTrigger();
        if (trigger.Handle != 0)
        {
            HandleHelper.HandleAdd(trigger);
            return trigger;
        }

        Console.WriteLine($"[War3Frame] 创建{label} trigger 失败（0 句柄），已跳过");
        return null;
    }

    private static readonly Action KeyDownCallback = OnNativeKeyDown;
    private static readonly Action KeyUpCallback = OnNativeKeyUp;

    /// <summary>
    /// 在 JASS trigger action 上下文中用字符串函数名版 `DzTriggerRegisterKeyEvent` 注册 94 键按下/松开；
    /// 不使用 ByCode 系列原生注册。
    /// </summary>
    private static void RegisterKeys()
    {
        if (TryCreateTrigger("按键注册") is not { } bootstrap)
            return;

        JassApi.TriggerAddAction(bootstrap, () =>
        {
            if (TryCreateTrigger("按键") is not { } keyTrigger)
                return;

            var downName = War3.GetOrCreateNamedCodeName(KeyDownCallback);
            var upName = War3.GetOrCreateNamedCodeName(KeyUpCallback);
            if (downName.Length == 0 || upName.Length == 0)
            {
                Console.WriteLine("[War3Frame] 创建按键具名回调失败，跳过按键注册");
                return;
            }

            foreach (var key in KeyCodes)
            {
                DzApi.DzTriggerRegisterKeyEvent(keyTrigger, key, 1, false, downName);
                DzApi.DzTriggerRegisterKeyEvent(keyTrigger, key, 0, false, upName);
            }
            _triggers.Add(keyTrigger);
        });
        JassApi.TriggerExecute(bootstrap);
    }

    /// <summary>按键按下原生回调：只做窗口/聊天过滤并入队。</summary>
    private static void OnNativeKeyDown() => EnqueueKey(UIRawKind.KeyDown);

    /// <summary>按键松开原生回调：只做窗口/聊天过滤并入队。</summary>
    private static void OnNativeKeyUp() => EnqueueKey(UIRawKind.KeyUp);

    /// <summary>按键回调只记录键码与玩家；窗口失焦或聊天框打开时不入队。</summary>
    private static void EnqueueKey(UIRawKind kind)
    {
        if (!UIRuntime.NativeReady) return;
        if (!DzApi.DzIsWindowActive() || DzApi.DzIsChatBoxOpen()) return;

        var key = DzApi.DzGetTriggerKey();
        if (key <= 0) return;

        var player = JassApi.GetPlayerId(DzApi.DzGetTriggerKeyPlayer());
        UIInputQueue.Enqueue(new UIRawInput(kind, 0, 0, player, 0, key, Game.AsyncTime));
    }

    /// <summary>xlik 键码表：字母、数字、F1-F12、方向、小键盘、符号与修饰键共 94 键。</summary>
    private static readonly int[] KeyCodes =
    [
        32,
        48, 49, 50, 51, 52, 53, 54, 55, 56, 57,
        65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90,
        192, 189, 187, 220, 219, 221, 186, 222, 188, 190, 191,
        112, 113, 114, 115, 116, 117, 118, 119, 120, 121, 122, 123,
        96, 97, 98, 99, 100, 101, 102, 103, 104, 105,
        106, 107, 109, 110, 111,
        144,
        8, 27, 9, 20, 37, 39, 38, 40, 45, 46, 36, 35, 33, 34, 13, 16, 17, 18
    ];

    private static void EnqueuePointer(UIRawKind kind, int wheel)
    {
        var player = LocalPlayerIndex();
        if (!UIRuntime.NativeReady) return;
        var width = Math.Max(1, DzApi.DzGetClientWidth());
        var height = Math.Max(1, DzApi.DzGetClientHeight());
        var x = (float)DzApi.DzGetMouseXRelative() / width * 0.8f;
        var y = (float)DzApi.DzGetMouseYRelative() / height * 0.6f;
        UIInputQueue.Enqueue(new UIRawInput(kind, x, y, player, wheel, time: Game.AsyncTime));
    }

    private static int LocalPlayerIndex()
    {
        if (!UIRuntime.NativeReady) return 0;
        return JassApi.GetPlayerId(JassApi.GetLocalPlayer());
    }
}
