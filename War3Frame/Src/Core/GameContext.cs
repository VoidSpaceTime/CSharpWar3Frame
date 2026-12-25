using System;
using System.Collections.Generic;

namespace War3Frame;

/// <summary>执行上下文：Sync 为同步游戏逻辑，Async 为本地 UI/表现，Neutral 为测试/初始化。</summary>
public enum GameContextKind
{
    Neutral,
    Sync,
    Async
}

/// <summary>维护当前执行上下文；Async 不能直接进入 Sync，只能通过队列提交同步意图。</summary>
public static class GameContext
{
    private readonly struct Frame
    {
        public readonly GameContextKind Kind;
        public readonly int Id;

        public Frame(GameContextKind kind, int id)
        {
            Kind = kind;
            Id = id;
        }
    }

    private static readonly Stack<Frame> Stack = new();
    private static int _nextId;

    /// <summary>当前上下文。</summary>
    public static GameContextKind Current => Stack.Count == 0 ? GameContextKind.Neutral : Stack.Peek().Kind;

    /// <summary>是否处于同步上下文。</summary>
    public static bool IsSync => Current == GameContextKind.Sync;

    /// <summary>是否处于异步上下文。</summary>
    public static bool IsAsync => Current == GameContextKind.Async;

    /// <summary>同步写入口守卫：Async 上下文直接访问同步状态时抛异常；Sync/Neutral 允许。</summary>
    public static void RequireSync()
    {
        if (IsAsync)
            throw new InvalidOperationException("异步上下文禁止直接读写同步状态，请通过 UISyncBridge/AsyncHelper 提交同步请求");
    }

    /// <summary>进入同步上下文；Async 中直接进入会被拒绝。</summary>
    public static Scope EnterSync()
    {
        if (IsAsync)
            throw new InvalidOperationException("Async 上下文不能直接进入 Sync 上下文，请通过同步队列提交意图");
        return Push(GameContextKind.Sync);
    }

    /// <summary>进入异步上下文；允许从 Neutral 或 Sync 进入。</summary>
    public static Scope EnterAsync() => Push(GameContextKind.Async);

    private static Scope Push(GameContextKind kind)
    {
        var id = ++_nextId;
        Stack.Push(new Frame(kind, id));
        return new Scope(id);
    }

    /// <summary>上下文作用域，离开时必须按嵌套顺序恢复上一层。</summary>
    public readonly struct Scope : IDisposable
    {
        private readonly int _id;

        internal Scope(int id)
        {
            _id = id;
        }

        /// <summary>退出当前作用域；乱序、重复或过期副本释放会抛异常，避免上下文残留。</summary>
        public void Dispose()
        {
            if (Stack.Count == 0 || Stack.Peek().Id != _id)
                throw new InvalidOperationException("GameContext 作用域必须按嵌套顺序释放且不得释放过期副本");
            Stack.Pop();
        }
    }
}
