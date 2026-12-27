using System.Globalization;
using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>
/// 同步数据接收端 - 注册 prefix 处理器，接收所有玩家同步过来的数据
/// 
/// War3 的 UI 操作是异步的（只有操作玩家本地触发）。
/// 要执行游戏逻辑必须先通过 DzSyncData 同步给所有玩家，
/// 所有玩家在 SyncHelper 回调中统一执行，保证 lockstep 一致。
/// </summary>
public static class SyncHelper
{
    private static readonly SortedDictionary<string, Action<JPlayer, string>> _handlers = new(StringComparer.Ordinal);
    private static readonly HashSet<string> _nativeRegistered = new(StringComparer.Ordinal);
    private static JTrigger _syncTrigger;
    private static bool _initialized;

    /// <summary>单 prefix 待发队列；只在主线程访问。</summary>
    private static readonly Dictionary<string, List<string>> _pending = new(StringComparer.Ordinal);

    private readonly struct InboundMessage
    {
        public readonly string Prefix;
        public readonly string Data;
        public readonly JPlayer? Player;

        public InboundMessage(string prefix, string data, JPlayer? player)
        {
            Prefix = prefix;
            Data = data;
            Player = player;
        }
    }

    /// <summary>原生同步回调写入的入站队列；由 Sync tick 统一分发。</summary>
    private static readonly Queue<InboundMessage> _inbox = new();
    internal const int MaxInboundMessages = 256;
    private static bool _inboundOverflowWarned;
    private static bool _syncRegisterUnavailableWarned;
    private static bool _syncSendUnavailableWarned;
    private static bool _syncTriggerUnavailableWarned;
    private static bool _decodeFormatWarned;
    private static bool _decodeFloatWarned;
    private static bool _inboundFormatWarned;

    /// <summary>单 prefix 上次发送时间，用于 0.07s 发送限流。</summary>
    private static readonly Dictionary<string, float> _lastFlush = new(StringComparer.Ordinal);

    /// <summary>发送最小间隔（秒）；首次发送不受限。</summary>
    private const float MinFlushInterval = 0.07f;

    /// <summary>测试/工具注入的发送出口；为空时走 DzSyncData。</summary>
    internal static Action<string, string>? TransportOverride { get; set; }

    private static EntityStore? _store;

    /// <summary>Entity Store 引用（用于 DecodeEntity）；Async 上下文拒绝访问。</summary>
    public static EntityStore? Store
    {
        get
        {
            GameContext.RequireSync();
            return _store;
        }
        set
        {
            GameContext.RequireSync();
            _store = value;
        }
    }

    /// <summary>测试观察：当前是否已有前缀订阅原生同步事件。</summary>
    internal static bool IsNativePrefixRegistered(string prefix) => _nativeRegistered.Contains(prefix);

    /// <summary>
    /// 初始化同步系统 — 在游戏开始时调用一次
    /// 创建 trigger 并注册同步事件
    /// </summary>
    public static void Initialize(EntityStore store)
    {
        GameContext.RequireSync();
        if (_initialized) return;
        Store = store;
        _initialized = true;

        _syncTrigger = JassApi.CreateTrigger();
        if (_syncTrigger.Handle == 0)
        {
            _syncTrigger = null;
            WarnOnce(ref _syncTriggerUnavailableWarned, "创建同步 trigger 失败（0 句柄），同步接收已禁用（本地处理器保留）");
            return;
        }

        HandleHelper.HandleAdd(_syncTrigger); // 保活：原生 trigger 需登记句柄引用
        JassApi.TriggerAddAction(_syncTrigger, OnSyncReceived);

        // 初始化前已登记的非原生处理器在原生接口可用时补订阅一次。
        if (War3.GetNativeFunction("DzTriggerRegisterSyncData") != IntPtr.Zero)
        {
            foreach (var prefix in _handlers.Keys.ToArray())
                TryRegisterNativePrefix(prefix);
        }
    }

    /// <summary>是否已执行 Initialize。</summary>
    public static bool IsInitialized => _initialized;

    /// <summary>
    /// 注册同步前缀处理器
    /// 每个套件注册自己的 prefix（如 "inv", "abl", "buf"）
    /// </summary>
    /// <param name="prefix">前缀标识（最多 3 字符以节省同步带宽）</param>
    /// <param name="handler">处理回调 (发送者玩家, 数据字符串)</param>
    public static void Register(string prefix, Action<JPlayer, string> handler)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        ArgumentNullException.ThrowIfNull(handler);

        if (prefix.Contains(Separator))
            throw new ArgumentException("同步前缀不得包含 | 分隔符", nameof(prefix));

        // 同前缀重复注册只更新处理器；原生事件由 _nativeRegistered 保证只注册一次。
        _handlers[prefix] = handler;

        if (_syncTrigger is null)
        {
            if (UIRuntime.NativeReady && !_initialized)
                throw new InvalidOperationException("SyncHelper.Register 必须在 SyncHelper.Initialize 之后调用");

            // 非原生环境（回归/工具）或初始化时 trigger 创建失败：只登记处理器供 Dispatch 驱动。
            return;
        }

        if (!TryRegisterNativePrefix(prefix))
            WarnOnce(ref _syncRegisterUnavailableWarned, "DzAPI 同步注册接口不可用，跳过原生同步注册（本地处理器保留）");
    }

    /// <summary>为 prefix 注册一次原生同步事件；已注册或接口不可用时返回 false 且不重复调用。</summary>
    private static bool TryRegisterNativePrefix(string prefix)
    {
        if (_syncTrigger is null || War3.GetNativeFunction("DzTriggerRegisterSyncData") == IntPtr.Zero)
            return false;
        if (!_nativeRegistered.Add(prefix))
            return true;
        DzApi.DzTriggerRegisterSyncData(_syncTrigger, prefix, false);
        return true;
    }

    /// <summary>原生 DzAPI 是否已提供同步注册入口。</summary>
    internal static bool HasNativeSyncRegistration =>
        _syncTrigger is not null && UIRuntime.NativeReady
        && War3.GetNativeFunction("DzTriggerRegisterSyncData") != IntPtr.Zero;

    /// <summary>供 UI 同步桥判断本次注册是否真正接入了原生同步。</summary>
    internal static bool TryRegisterNative(string prefix, Action<JPlayer, string> handler)
    {
        Register(prefix, handler);
        return HasNativeSyncRegistration && _nativeRegistered.Contains(prefix);
    }

    /// <summary>同一类可选能力缺失只告警一次，避免启动或每帧刷屏。</summary>
    private static void WarnOnce(ref bool warned, string message)
    {
        if (warned)
            return;

        warned = true;
        Console.WriteLine($"[War3Frame] {message}");
    }

    /// <summary>移除同步前缀处理器；返回是否实际移除。原生事件注册保留。</summary>
    public static bool Unregister(string prefix)
    {
        return !string.IsNullOrEmpty(prefix) && _handlers.Remove(prefix);
    }

    /// <summary>
    /// 分发一条同步数据给已注册处理器。
    /// 处理器异常只记录日志，不穿透到原生同步回调和后续消息。
    /// </summary>
    public static void Dispatch(string prefix, string data, JPlayer? player)
    {
        GameContext.RequireSync();
        if (string.IsNullOrEmpty(prefix) || !_handlers.TryGetValue(prefix, out var handler))
            return;

        if (!TryDecode(data, out _))
        {
            WarnOnce(ref _inboundFormatWarned, $"同步单条消息格式无效，已丢弃（示例：{Sample(data)}）");
            return;
        }

        try
        {
            handler(player!, data);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[War3Frame] 同步处理器异常 prefix={prefix} player={player?.Handle}: {ex.Message}");
        }
    }

    /// <summary>按外层 "||" 拆分批量载荷，逐条分发；空片段跳过。</summary>
    public static void DispatchPayload(string prefix, string data, JPlayer? player)
    {
        GameContext.RequireSync();
        foreach (var message in SyncBatch.SplitPayload(data))
            Dispatch(prefix, message, player);
    }

    /// <summary>按外层 "||" 拆分批量载荷并写入入站队列；空片段跳过，超限丢弃最旧消息。</summary>
    internal static void EnqueuePayload(string prefix, string data, JPlayer? player)
    {
        foreach (var message in SyncBatch.SplitPayload(data))
        {
            if (!TryDecode(message, out _))
            {
                WarnOnce(ref _inboundFormatWarned, $"同步单条消息格式无效，已丢弃（示例：{Sample(message)}）");
                continue;
            }

            if (_inbox.Count >= MaxInboundMessages)
            {
                _inbox.Dequeue();
                WarnOnce(ref _inboundOverflowWarned, "同步入站队列积压，已丢弃最旧消息");
            }
            _inbox.Enqueue(new InboundMessage(prefix, message, player));
        }
    }

    /// <summary>在 Sync tick 中按入站顺序分发全部同步消息；单条异常由 Dispatch 隔离。</summary>
    internal static void DispatchInbox()
    {
        GameContext.RequireSync();
        while (_inbox.Count > 0)
        {
            var message = _inbox.Dequeue();
            Dispatch(message.Prefix, message.Data, message.Player);
        }
    }

    /// <summary>当前待分发入站消息数（测试观察用）。</summary>
    internal static int InboundCount => _inbox.Count;

    /// <summary>
    /// Trigger 回调 — 所有玩家都会执行；只入队，业务处理器在 Sync tick 分发。
    /// </summary>
    private static void OnSyncReceived()
    {
        using var scope = GameContext.EnterAsync();
        var prefix = DzApi.DzGetTriggerSyncPrefix();
        var data = DzApi.DzGetTriggerSyncData();
        var player = DzApi.DzGetTriggerSyncPlayer();

        EnqueuePayload(prefix, data, player);
    }

    #region 发送队列

    /// <summary>
    /// 把一条消息写入 prefix 待发队列；同一 prefix 保序，队列满时丢弃最旧消息。
    /// 实际发送由 <see cref="FlushDue"/> 在下一次系统更新时完成，便于同帧合并。
    /// </summary>
    internal static void Enqueue(string prefix, string data)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);
        if (prefix.Contains(Separator))
            throw new ArgumentException("同步前缀不得包含 | 分隔符", nameof(prefix));
        if (string.IsNullOrEmpty(data))
            throw new ArgumentException("同步消息不能为空", nameof(data));
        if (data.Contains(SyncBatch.MessageSeparator))
            throw new ArgumentException("单条同步消息不得包含 || 批量分隔符", nameof(data));

        if (!_pending.TryGetValue(prefix, out var queue))
        {
            queue = new List<string>();
            _pending[prefix] = queue;
        }

        if (queue.Count >= SyncBatch.MaxPendingMessages)
        {
            queue.RemoveAt(0);
            Console.WriteLine($"[War3Frame] 同步队列积压 prefix={prefix}，丢弃最旧消息");
        }

        queue.Add(data);
    }

    /// <summary>按当前时间刷新到期的 prefix；同一 prefix 每 0.07s 最多发送一次。</summary>
    internal static void FlushDue(float now)
    {
        if (_pending.Count == 0)
            return;

        foreach (var prefix in _pending.Keys.ToArray())
        {
            if (_lastFlush.TryGetValue(prefix, out var last) && now - last < MinFlushInterval)
                continue;

            FlushPrefix(prefix, now);
        }
    }

    private static void FlushPrefix(string prefix, float now)
    {
        if (!_pending.TryGetValue(prefix, out var queue) || queue.Count == 0)
        {
            _pending.Remove(prefix);
            _lastFlush.Remove(prefix);
            return;
        }

        var payload = SyncBatch.BuildPayload(queue, out var consumed);
        if (consumed > 0)
            queue.RemoveRange(0, consumed);

        if (queue.Count == 0)
            _pending.Remove(prefix);

        if (payload.Length == 0)
            return;

        // 空队列后仍保留上次发送时间，防止重新入队时绕过 0.07s 限流。
        _lastFlush[prefix] = now;
        SendPayload(prefix, payload);
    }

    /// <summary>发送出口：测试注入优先；非原生环境只保留队列行为，不触发原生调用。</summary>
    private static void SendPayload(string prefix, string payload)
    {
        if (TransportOverride != null)
        {
            TransportOverride(prefix, payload);
            return;
        }

        if (!UIRuntime.NativeReady)
            return;

        if (War3.GetNativeFunction("DzSyncData") == IntPtr.Zero)
        {
            WarnOnce(ref _syncSendUnavailableWarned, "DzAPI 同步发送接口不可用，已丢弃待发同步载荷");
            return;
        }

        DzApi.DzSyncData(prefix, payload);
    }

    /// <summary>测试隔离：清空待发队列、限流记录与注入出口。</summary>
    internal static void ResetForTests()
    {
        _pending.Clear();
        _inbox.Clear();
        _lastFlush.Clear();
        _nativeRegistered.Clear();
        _syncRegisterUnavailableWarned = false;
        _syncSendUnavailableWarned = false;
        _syncTriggerUnavailableWarned = false;
        _inboundOverflowWarned = false;
        _decodeFormatWarned = false;
        _decodeFloatWarned = false;
        _inboundFormatWarned = false;
        TransportOverride = null;
    }

    /// <summary>测试注入发送出口，避免非原生环境触发 DzSyncData。</summary>
    internal static void SetTransportForTests(Action<string, string>? transport)
    {
        TransportOverride = transport;
    }

    /// <summary>测试观察：指定 prefix 当前待发条数。</summary>
    internal static int PendingCount(string prefix)
    {
        return _pending.TryGetValue(prefix, out var queue) ? queue.Count : 0;
    }

    #endregion

    #region Entity 编解码

    // 使用 Base36 编码 Entity.Id，比十进制更紧凑
    private const string Base36Chars = "0123456789abcdefghijklmnopqrstuvwxyz";

    /// <summary>编码当前同步 Store 的实体身份。e1:id:revision 不占用消息分隔符 |。</summary>
    public static string EncodeEntity(Entity entity)
    {
        if (entity.IsNull || Store == null || !ReferenceEquals(entity.Store, Store))
            throw new ArgumentException("同步实体必须存活并属于当前 Store", nameof(entity));
        return $"e1:{IntToBase36(entity.Id)}:{IntToBase36(entity.Revision)}";
    }

    /// <summary>将紧凑字符串解码为 Entity</summary>
    public static Entity DecodeEntity(string encoded)
    {
        return TryDecodeEntity(encoded, out var entity) ? entity : default;
    }

    public static bool TryDecodeEntity(string? encoded, out Entity entity)
    {
        entity = default;
        if (Store == null || encoded == null || encoded.Length > 24) return false;
        var parts = encoded.Split(':');
        if (parts.Length != 3 || parts[0] != "e1"
            || !TryBase36ToInt(parts[1], out var id) || id <= 0
            || !TryBase36ToInt(parts[2], out var revision) || revision < short.MinValue || revision > short.MaxValue
            || !Store.TryGetEntityById(id, out var candidate) || candidate.IsNull || candidate.Revision != revision)
            return false;
        entity = candidate;
        return true;
    }

    /// <summary>将 int 编码为 Base36 字符串</summary>
    public static string IntToBase36(int value)
    {
        if (value == 0) return "0";

        var result = "";
        bool negative = value < 0;
        long magnitude = negative ? -(long)value : value;

        while (magnitude > 0)
        {
            result = Base36Chars[(int)(magnitude % 36)] + result;
            magnitude /= 36;
        }

        return negative ? "-" + result : result;
    }

    /// <summary>将 Base36 字符串解码为 int；无效输入抛 FormatException。</summary>
    public static int Base36ToInt(string encoded)
    {
        if (!TryBase36ToInt(encoded, out var value))
            throw new FormatException("无效或超出 Int32 范围的 Base36 数值");
        return value;
    }

    /// <summary>尝试将 Base36 字符串解码为 int，失败返回 false（供外部数据解析使用）。</summary>
    public static bool TryBase36ToInt(string encoded, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(encoded) || encoded.Length > 8) return false;
        bool negative = encoded[0] == '-';
        int start = negative ? 1 : 0;
        if (start == encoded.Length) return false;
        long result = 0;

        for (int i = start; i < encoded.Length; i++)
        {
            result *= 36;
            char c = encoded[i];
            if (c >= '0' && c <= '9')
                result += c - '0';
            else if (c >= 'a' && c <= 'z')
                result += c - 'a' + 10;
            else
                return false;
            if (result > (negative ? 2147483648L : int.MaxValue)) return false;
        }

        value = (int)(negative ? -result : result);
        return true;
    }

    #endregion

    #region 数据编解码

    private const char Separator = '|';

    /// <summary>
    /// 编码多个参数为紧凑字符串
    /// 示例: Encode("use", entity1, entity2) → "use|a3|b7"
    /// </summary>
    public static string Encode(string action, params string[] args)
    {
        if (string.IsNullOrEmpty(action))
            throw new ArgumentException("同步动作不能为空", nameof(action));
        if (action.Contains(Separator))
            throw new ArgumentException("同步动作不得包含 | 分隔符", nameof(action));

        args ??= Array.Empty<string>();
        foreach (var arg in args)
        {
            if (string.IsNullOrEmpty(arg))
                throw new ArgumentException("同步参数不能为空", nameof(args));
            if (arg.Contains(Separator))
                throw new ArgumentException("同步参数不得包含 | 分隔符", nameof(args));
        }

        if (args.Length == 0) return action;
        return action + Separator + string.Join(Separator, args);
    }

    /// <summary>
    /// 解码紧凑字符串为参数数组。
    /// 示例: Decode("use|a3|b7") → ["use", "a3", "b7"]
    /// 失败时记录诊断并返回空数组，不抛异常（同步数据属于信任边界）。
    /// </summary>
    public static string[] Decode(string data)
    {
        if (TryDecode(data, out var fields))
            return fields;

        WarnOnce(ref _decodeFormatWarned, $"同步文本格式无效，返回空字段（示例：{Sample(data)}）");
        return fields;
    }

    /// <summary>
    /// 尝试把紧凑字符串解码为字段数组：空串或任一空字段返回 false，不抛异常。
    /// </summary>
    public static bool TryDecode(string? data, out string[] fields)
    {
        fields = Array.Empty<string>();
        if (string.IsNullOrEmpty(data))
            return false;

        var parts = data.Split(Separator);
        foreach (var part in parts)
        {
            if (part.Length == 0)
                return false;
        }

        fields = parts;
        return true;
    }

    /// <summary>
    /// 编码整数参数（区域无关，负号固定为 ASCII '-'）
    /// </summary>
    public static string EncodeInt(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 编码浮点数（保留1位小数，减少字符数）
    /// 固定使用不变区域格式，避免不同玩家语言区写出不同符号导致同步不一致。
    /// </summary>
    public static string EncodeFloat(float value)
    {
        return ((int)(value * 10)).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 解码浮点数；无效输入记录诊断并返回 0，不抛异常。
    /// 与 <see cref="EncodeFloat"/> 对称，固定按不变区域解析。
    /// </summary>
    public static float DecodeFloat(string encoded)
    {
        if (TryDecodeFloat(encoded, out var value))
            return value;

        WarnOnce(ref _decodeFloatWarned, $"同步浮点格式无效，返回 0（示例：{Sample(encoded)}）");
        return 0f;
    }

    /// <summary>尝试解析同步浮点数（1 位小数定点），失败返回 false。</summary>
    public static bool TryDecodeFloat(string? encoded, out float value)
    {
        value = 0f;
        if (!int.TryParse(encoded, NumberStyles.Integer, CultureInfo.InvariantCulture, out var scaled))
            return false;

        value = scaled / 10f;
        return true;
    }

    /// <summary>尝试解析同步整数（不变区域），失败返回 false。</summary>
    public static bool TryDecodeInt(string? encoded, out int value)
    {
        value = 0;
        return int.TryParse(encoded, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>日志样本截断，避免畸形同步数据刷屏或泄露过长内容。</summary>
    private static string Sample(string? data)
    {
        if (data is null)
            return "<null>";
        return data.Length <= 24 ? data : data[..24] + "...";
    }

    #endregion
}
