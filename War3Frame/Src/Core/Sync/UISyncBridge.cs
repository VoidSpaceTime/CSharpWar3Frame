using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>UI 同步请求。处理器只写入请求，不直接改游戏状态；由 UISyncResolveSystem 分发后删除。</summary>
public struct UISyncRequest : IComponent
{
    /// <summary>同步前缀。</summary>
    public string Prefix;

    /// <summary>同步数据。</summary>
    public string Data;

    /// <summary>发送者玩家；本地队列产生时为 null。</summary>
    public JPlayer? player;
}

/// <summary>
/// UI 同步桥。发送走 DzSyncData；接收只落 UISyncRequest。
/// 生命周期：Consume 注册 → Send → 接收入队 → Flush 建实体 → UISyncResolveSystem 分发消费后删除。
/// </summary>
public static class UISyncBridge
{
    private static readonly Queue<UISyncRequest> _pending = new();
    private static readonly HashSet<string> _registeredPrefixes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Action<JPlayer, string>> _consumers = new(StringComparer.Ordinal);

    /// <summary>
    /// 单入口注册：登记消费处理器，原生环境再接入 SyncHelper 接收（重复调用幂等）。
    /// 须在原生就绪（War3Init 之后）调用；处理器由 UISyncResolveSystem 分发，所有玩家一致。
    /// </summary>
    public static void Consume(string prefix, Action<string> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Consume(prefix, (_, data) => handler(data));
    }

    /// <summary>带发送者身份的注册入口；本地队列产生的请求 player 为 null。</summary>
    public static void Consume(string prefix, Action<JPlayer, string> handler)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        ArgumentNullException.ThrowIfNull(handler);

        _consumers[prefix] = handler;
        RegisterNativePrefix(prefix);
    }

    /// <summary>
    /// 原生就绪后补注册此前已 Consume、但当时尚未就绪的 prefix；重复调用幂等。
    /// 由 War3Init 在 SyncHelper.Initialize 之后调用。
    /// </summary>
    public static void Activate()
    {
        foreach (var prefix in _consumers.Keys)
            RegisterNativePrefix(prefix);
    }

    /// <summary>是否已接入原生同步事件（仅表示已注册，不保证原生实际可用）。</summary>
    public static bool IsPrefixRegistered(string prefix)
    {
        return !string.IsNullOrEmpty(prefix) && _registeredPrefixes.Contains(prefix);
    }

    private static void RegisterNativePrefix(string prefix)
    {
        if (!UIRuntime.NativeReady || !SyncHelper.IsInitialized || !_registeredPrefixes.Add(prefix))
            return;

        var registered = SyncHelper.TryRegisterNative(prefix, (player, data) => EnqueueInbound(prefix, data, player));
        if (!registered)
            _registeredPrefixes.Remove(prefix);
    }

    private static void EnqueueInbound(string prefix, string data, JPlayer? player)
    {
        _pending.Enqueue(new UISyncRequest { Prefix = prefix, Data = data, player = player });
    }

    /// <summary>回归用：在不依赖原生初始化的情况下把已 Consume 的 prefix 接到 SyncHelper 入站链路。</summary>
    internal static bool BindConsumerForTests(string prefix)
    {
        if (!_consumers.ContainsKey(prefix))
            return false;
        SyncHelper.Register(prefix, (player, data) => EnqueueInbound(prefix, data, player));
        return true;
    }

    /// <summary>发送一次同步数据。非原生环境直接入队，便于逻辑验证。</summary>
    public static void Send(string prefix, string data)
    {
        if (!UIRuntime.NativeReady)
        {
            _pending.Enqueue(new UISyncRequest { Prefix = prefix, Data = data });
            return;
        }

        AsyncHelper.Send(prefix, data);
    }

    /// <summary>把本帧收到的同步数据写入 ECS 请求。</summary>
    public static void Flush(EntityStore store)
    {
        GameContext.RequireSync();
        while (_pending.Count > 0)
            store.CreateEntity(_pending.Dequeue());
    }

    /// <summary>分发一条请求到消费处理器；未注册前缀丢弃（实体仍由消费系统删除）。</summary>
    internal static void Dispatch(string prefix, string data, JPlayer? player)
    {
        if (!_consumers.TryGetValue(prefix, out var handler))
            return;

        try
        {
            handler(player!, data);
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[War3Frame] UI 同步处理器异常 prefix={prefix} player={player?.Handle}: {exception.Message}");
        }
    }

    /// <summary>测试隔离：清空待处理队列、接收注册与消费处理器。</summary>
    public static void Reset()
    {
        _pending.Clear();
        _consumers.Clear();
        _registeredPrefixes.Clear();
    }
}
