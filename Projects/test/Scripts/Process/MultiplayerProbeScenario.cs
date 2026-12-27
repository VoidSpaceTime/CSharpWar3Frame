using System;
using System.Collections.Generic;

namespace War3Frame.Scripts.Process;

/// <summary>
/// 最小双客户端联机同步探针：本地按 A 经 UISyncBridge 发送 mpv 消息，
/// 记录发送与接收的数据及确定性摘要，用于真实双客户端 LAN 联机比对。
/// </summary>
public static class MultiplayerProbeScenario
{
    private const string Prefix = "mpv";
    private static readonly List<string> Received = [];
    private static int _sendSequence;
    private static UIComponent? _root;

    /// <summary>在 War3Init 前注册同步处理器并开启事件驱动键盘（不命名为 Initialize，避免回归自动收集）。</summary>
    public static void Register(JPlayer player)
    {
        _ = player;
        UIInput.EnableKeyEvents = true;
        UIInput.KeyDown += OnKeyDown;
        UISyncBridge.Consume(Prefix, OnSyncReceived);
    }

    /// <summary>War3Init 后挂一个无原生句柄根控件，让 UIInput.Pump 派发按键事件。</summary>
    public static void AttachRoot()
    {
        _root = new UIFrame(0);
        UIInput.Root = _root;
        Console.WriteLine($"MPV-ACTIVE pid={Environment.ProcessId} active={UISyncBridge.IsPrefixRegistered(Prefix)}");
    }

    private static void OnKeyDown(UIKeyEvent keyEvent)
    {
        if (keyEvent.Key != UIKey.A)
            return;

        var localPlayer = JassApi.GetPlayerId(JassApi.GetLocalPlayer());
        var sequence = ++_sendSequence;
        var data = SyncHelper.Encode("key", SyncHelper.EncodeInt(localPlayer), SyncHelper.EncodeInt(sequence));
        Console.WriteLine($"MPV-SEND pid={Environment.ProcessId} player={localPlayer} seq={sequence} data={data}");
        UISyncBridge.Send(Prefix, data);
    }

    private static void OnSyncReceived(JPlayer sender, string data)
    {
        Received.Add(data);
        var senderHandle = sender is null ? 0 : sender.Handle.ToInt64();
        Console.WriteLine($"MPV-RECV pid={Environment.ProcessId} sender={senderHandle} data={data} n={Received.Count} digest={Digest()}");
    }

    /// <summary>按接收顺序计算 FNV-1a 摘要，用于比对两个客户端收到的消息序列。</summary>
    private static string Digest()
    {
        var hash = 2166136261u;
        foreach (var item in Received)
        {
            foreach (var ch in item)
            {
                hash ^= ch;
                hash *= 16777619u;
            }

            hash ^= '\n';
            hash *= 16777619u;
        }

        return hash.ToString("x8");
    }
}
