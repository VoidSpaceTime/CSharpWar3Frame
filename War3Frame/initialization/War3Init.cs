using Friflo.Engine.ECS;
using War3Frame.Initialization;
using War3Frame.Systems.Native;

namespace War3Frame;

public static partial class Game
{
    public const float TICK_RATE = 0.01f;
    public const float ASYNC_TICK_RATE = 0.02f;
    public static float TimeSpan;
    /// <summary>本地异步时钟（UI/表现使用）；不参与同步逻辑。</summary>
    public static float AsyncTime { get; internal set; }

    /// <summary>每 tick 扩展点：在 Root.Update 之后、同一 tick 内触发。</summary>
    public static event Action<UpdateTick>? Tick;

    private static bool _war3Initialized;

    /// <summary>初始化玩家、预置单位、事件桥、同步与 UI，并启动主计时器；只能调用一次。</summary>
    public static void War3Init()
    {
        // Async 中误调用必须在设置初始化标记前被拒绝，避免后续正确调用被误判为重复初始化。
        GameContext.RequireSync();
        if (_war3Initialized)
            throw new InvalidOperationException("War3Init 只能调用一次");
        _war3Initialized = true;
        try
        {
            var players = War3NativeBootstrap.CreatePlayers(Store, 16);
            // 从原生读取联盟初值；之后 ECS 为唯一真相，初始化不回写原生。
            var initialAlliances = War3NativeBootstrap.ReadAllianceSnapshot(players);
            // 初始化玩家
            PlayerHelper.InitializePlayers(ref players, initialAlliances);
            // 枚举 WE/编辑器预置单位与可破坏物并登记反查（须在攻击桥注册前、主计时器启动前）
            PresetEntityAdoption.AdoptAll(Store);
            // 注册原生玩家单位事件桥（攻击事件等 → ECS 事件实体）
            NativePlayerEventBridge.Initialize();
            // 初始化同步接收端：DzSyncData → 全玩家回调 → UISyncRequest（tick 内消费）
            SyncHelper.Initialize(Store);
            UIRuntime.NativeReady = true;
            UILoader.LoadTemplates();
            UISyncBridge.Activate();
            UIInput.RegisterNative();
            // 启动同步主计时器与本地异步计时器；UI 输入/投影只在异步 tick 执行。
            War3NativeBootstrap.StartTimers(TICK_RATE, SyncTick, ASYNC_TICK_RATE, AsyncTick);
        }
        catch
        {
            // 初始化失败时回滚已初始化标记；成对计时器由 StartTimers 自行销毁，允许安全重试。
            _war3Initialized = false;
            throw;
        }
    }

    /// <summary>同步主 tick：推进同步 ECS 与同步链路，不处理 UI 输入/投影。</summary>
    internal static void SyncTick(UpdateTick tick)
    {
        using var scope = GameContext.EnterSync();
        SyncHelper.DispatchInbox();
        UISyncBridge.Flush(Store);
        Root.Update(tick);
        TimeSpan += TICK_RATE;
        Tick?.Invoke(tick);
    }

    /// <summary>本地异步 tick：推进 AsyncTime 并派发/投影 UI 本地表现。</summary>
    internal static void AsyncTick(float delta)
    {
        using var scope = GameContext.EnterAsync();
        AsyncTime += delta;
        UIInput.Pump(AsyncTime);
        UIInput.ProjectAll();
    }
}