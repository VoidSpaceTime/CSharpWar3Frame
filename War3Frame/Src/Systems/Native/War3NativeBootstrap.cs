using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace War3Frame.Systems.Native;

public static class War3NativeBootstrap
{
    /// <summary>
    /// 初始化玩家
    /// </summary>
    /// <param name="store"></param>
    /// <param name="count"></param>
    /// <returns></returns>
    public static PlayerNative[] CreatePlayers(EntityStore store, int count)
    {
        var players = new PlayerNative[count];

        for (var i = 0; i < count; i++)
        {
            var entity = store.CreateEntity();
            var player = JassApi.Player(i);
            players[i] = new PlayerNative
            {
                player = player,
                color = i,
                name = JassApi.GetPlayerName(player),
                index = i,
                getentity = entity
            };
            entity.AddComponent(players[i]);
        }

        return players;
    }

    /// <summary>读取初始化时的原生玩家联盟快照，返回按玩家索引排列的 ECS 联盟位。</summary>
    public static byte[][] ReadAllianceSnapshot(PlayerNative[] players)
    {
        var snapshot = new byte[players.Length][];
        for (var i = 0; i < players.Length; i++)
        {
            snapshot[i] = new byte[players.Length];
            for (var j = 0; j < players.Length; j++)
            {
                if (i == j)
                {
                    snapshot[i][j] = PlayerAllianceState.AllianceBitBasic;
                    continue;
                }

                var source = players[i].player;
                var target = players[j].player;
                snapshot[i][j] = PlayerAllianceState.FromNativeFlags(
                    JassApi.GetPlayerAlliance(source, target, Blizzard.ALLIANCE_PASSIVE),
                    JassApi.GetPlayerAlliance(source, target, Blizzard.ALLIANCE_HELP_REQUEST),
                    JassApi.GetPlayerAlliance(source, target, Blizzard.ALLIANCE_HELP_RESPONSE),
                    JassApi.GetPlayerAlliance(source, target, Blizzard.ALLIANCE_SHARED_SPELLS),
                    JassApi.GetPlayerAlliance(source, target, Blizzard.ALLIANCE_SHARED_VISION),
                    JassApi.GetPlayerAlliance(source, target, Blizzard.ALLIANCE_SHARED_CONTROL),
                    JassApi.GetPlayerAlliance(source, target, Blizzard.ALLIANCE_SHARED_ADVANCED_CONTROL));
            }
        }

        return snapshot;
    }

    /// <summary>
    /// 启动中心计时器
    /// </summary>
    /// <param name="tickRate"></param>
    /// <param name="onTick"></param>
    public static void StartMainTimer(float tickRate, Action<UpdateTick> onTick)
    {
        StartPeriodicTimer(tickRate, () => onTick(new UpdateTick(tickRate, Game.TimeSpan)));
    }

    /// <summary>启动本地异步 tick 计时器（只驱动 UI/本地表现，不推进同步 Root）。</summary>
    public static void StartAsyncTimer(float tickRate, Action<float> onTick)
    {
        StartPeriodicTimer(tickRate, () => onTick(tickRate));
    }

    /// <summary>成对启动同步/异步计时器；任一失败时销毁已创建计时器，允许安全重试。</summary>
    public static void StartTimers(float syncRate, Action<UpdateTick> syncTick, float asyncRate, Action<float> asyncTick)
    {
        var createTimer = War3.GetNativeFunction("CreateTimer");
        var timerStart = War3.GetNativeFunction("TimerStart");
        var destroyTimer = War3.GetNativeFunction("DestroyTimer");
        var syncTimer = War3.CallNative<int>(createTimer);
        if (syncTimer == 0)
            throw new InvalidOperationException("创建同步计时器失败（0 句柄）");

        var asyncTimer = 0;
        try
        {
            asyncTimer = War3.CallNative<int>(createTimer);
            if (asyncTimer == 0)
                throw new InvalidOperationException("创建异步计时器失败（0 句柄）");
            War3.CallNative<int>(timerStart, syncTimer, syncRate, true,
                () => syncTick(new UpdateTick(syncRate, Game.TimeSpan)));
            War3.CallNative<int>(timerStart, asyncTimer, asyncRate, true, () => asyncTick(asyncRate));
        }
        catch
        {
            if (destroyTimer != IntPtr.Zero)
            {
                if (asyncTimer != 0) War3.CallNative<int>(destroyTimer, asyncTimer);
                if (syncTimer != 0) War3.CallNative<int>(destroyTimer, syncTimer);
            }

            throw;
        }
    }

    /// <summary>创建并启动周期计时器。</summary>
    private static void StartPeriodicTimer(float tickRate, Action onTick)
    {
        var createTimer = War3.GetNativeFunction("CreateTimer");
        var timer = War3.CallNative<int>(createTimer);
        if (timer == 0)
            throw new InvalidOperationException("创建周期计时器失败（0 句柄）");

        var timerStart = War3.GetNativeFunction("TimerStart");
        War3.CallNative<int>(timerStart, timer, tickRate, true, onTick);
    }
}