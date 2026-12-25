using System;
using System.Collections.Generic;

namespace War3Frame;

/// <summary>缓存 UI Frame 事件绑定：同一 (frame, eventId) 复用稳定派发委托，避免重复注册创建新 Jass 函数。</summary>
internal static class FrameEventRouter
{
    private sealed class Binding
    {
        public Action Callback = null!;
        public Action Dispatch = null!;
        public bool Registered;
        public bool Sync;
        public bool Async;
    }

    private static readonly Dictionary<(int Frame, int EventId), Binding> Bindings = new();

    /// <summary>注册或替换回调；同模式重复注册只更新回调，不重复调用原生注册。</summary>
    internal static void Register(int frame, int eventId, Action callback, bool sync, bool async)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var key = (frame, eventId);
        if (!Bindings.TryGetValue(key, out var binding))
        {
            binding = new Binding { Dispatch = () => Dispatch(frame, eventId) };
            Bindings[key] = binding;
        }

        binding.Callback = callback;
        if (binding.Registered && binding.Async == async && binding.Sync == sync)
            return;

        if (async)
            DzApi.DzFrameSetScriptByCodeAsync(frame, eventId, binding.Dispatch);
        else
            DzApi.DzFrameSetScriptByCode(frame, eventId, binding.Dispatch, sync);

        binding.Registered = true;
        binding.Async = async;
        binding.Sync = sync;
    }

    /// <summary>移除指定 frame 的全部回调绑定；frame 销毁后不再保留旧回调引用。</summary>
    internal static void RemoveFrame(int frame)
    {
        if (Bindings.Count == 0)
            return;

        List<(int Frame, int EventId)>? keys = null;
        foreach (var key in Bindings.Keys)
        {
            if (key.Frame != frame)
                continue;
            keys ??= new List<(int Frame, int EventId)>();
            keys.Add(key);
        }

        if (keys == null)
            return;
        foreach (var key in keys)
            Bindings.Remove(key);
    }

    private static void Dispatch(int frame, int eventId)
    {
        if (!Bindings.TryGetValue((frame, eventId), out var binding))
            return;

        // sync=true 的 Frame 回调在 Sync 上下文执行；异步回调在 Async 上下文中执行。
        using var scope = binding.Sync && !binding.Async ? GameContext.EnterSync() : GameContext.EnterAsync();
        binding.Callback();
    }
}
