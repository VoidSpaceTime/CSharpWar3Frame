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
    private static JTrigger _syncTrigger;
    private static bool _initialized;

    /// <summary>单 prefix 待发队列；只在主线程访问。</summary>
    private static readonly Dictionary<string, List<string>> _pending = new(StringComparer.Ordinal);
    private static bool _syncRegisterUnavailableWarned;
    private static bool _syncSendUnavailableWarned;

    /// <summary>单 prefix 上次发送时间，用于 0.07s 发送限流。</summary>
    private static readonly Dictionary<string, float> _lastFlush = new(StringComparer.Ordinal);

    /// <summary>发送最小间隔（秒）；首次发送不受限。</summary>
    private const float MinFlushInterval = 0.07f;

    /// <summary>测试/工具注入的发送出口；为空时走 DzSyncData。</summary>
    internal static Action<string, string>? TransportOverride { get; set; }

    /// <summary>Entity Store 引用（用于 DecodeEntity）</summary>
    public static EntityStore? Store { get; set; }

    /// <summary>
    /// 初始化同步系统 — 在游戏开始时调用一次
    /// 创建 trigger 并注册同步事件
    /// </summary>
    public static void Initialize(EntityStore store)
    {
        if (_initialized) return;
        _initialized = true;
        Store = store;

        _syncTrigger = JassApi.CreateTrigger();
        HandleHelper.HandleAdd(_syncTrigger); // 保活：原生 trigger 需登记句柄引用
        JassApi.TriggerAddAction(_syncTrigger, OnSyncReceived);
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

        if (_handlers.ContainsKey(prefix))
        {
            // 同前缀重复注册只更新处理器；原生事件只注册一次，避免重复投递。
            _handlers[prefix] = handler;
            return;
        }

        _handlers[prefix] = handler;

        if (_syncTrigger is null)
        {
            if (UIRuntime.NativeReady)
                throw new InvalidOperationException("SyncHelper.Register 必须在 SyncHelper.Initialize 之后调用");

            // 非原生环境（回归/工具）：只登记处理器，供 Dispatch 驱动。
            return;
        }

        // 注册 War3 同步事件监听；DzAPI 缺失时保留本地处理器并降级。
        if (!HasNativeSyncRegistration)
        {
            WarnOnce(ref _syncRegisterUnavailableWarned, "DzAPI 同步注册接口不可用，跳过原生同步注册（本地处理器保留）");
            return;
        }

        DzApi.DzTriggerRegisterSyncData(_syncTrigger, prefix, false);
    }

    /// <summary>原生 DzAPI 是否已提供同步注册入口。</summary>
    internal static bool HasNativeSyncRegistration =>
        _syncTrigger is not null && UIRuntime.NativeReady
        && War3.GetNativeFunction("DzTriggerRegisterSyncData") != IntPtr.Zero;

    /// <summary>供 UI 同步桥判断本次注册是否真正接入了原生同步。</summary>
    internal static bool TryRegisterNative(string prefix, Action<JPlayer, string> handler)
    {
        Register(prefix, handler);
        return HasNativeSyncRegistration;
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
        if (string.IsNullOrEmpty(prefix) || !_handlers.TryGetValue(prefix, out var handler))
            return;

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
        foreach (var message in SyncBatch.SplitPayload(data))
            Dispatch(prefix, message, player);
    }

    /// <summary>
    /// Trigger 回调 — 所有玩家都会执行
    /// </summary>
    private static void OnSyncReceived()
    {
        var prefix = DzApi.DzGetTriggerSyncPrefix();
        var data = DzApi.DzGetTriggerSyncData();
        var player = DzApi.DzGetTriggerSyncPlayer();

        DispatchPayload(prefix, data, player);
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
        {
            _pending.Remove(prefix);
            _lastFlush.Remove(prefix);
        }
        else
        {
            _lastFlush[prefix] = now;
        }

        if (payload.Length == 0)
            return;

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
        _lastFlush.Clear();
        _syncRegisterUnavailableWarned = false;
        _syncSendUnavailableWarned = false;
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
    /// 解码紧凑字符串为参数数组
    /// 示例: Decode("use|a3|b7") → ["use", "a3", "b7"]
    /// </summary>
    public static string[] Decode(string data)
    {
        return data.Split(Separator);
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
    /// 解码浮点数；无效输入抛 FormatException。
    /// 与 <see cref="EncodeFloat"/> 对称，固定按不变区域解析。
    /// </summary>
    public static float DecodeFloat(string encoded)
    {
        if (!TryDecodeFloat(encoded, out var value))
            throw new FormatException($"无效的同步浮点数：{encoded}");
        return value;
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

    #endregion
}
