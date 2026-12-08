using Friflo.Engine.ECS;
using War3Frame.Initialization;
using War3Frame.Systems.Native;

namespace War3Frame;

public static partial class Game
{
    public const float TICK_RATE = 0.01f;
    public static float TimeSpan;

    /// <summary>每 tick 扩展点：在 Root.Update 之后、同一 tick 内触发。</summary>
    public static event Action<UpdateTick>? Tick;

    private static bool _war3Initialized;

    /// <summary>初始化玩家、预置单位、事件桥、同步与 UI，并启动主计时器；只能调用一次。</summary>
    public static void War3Init()
    {
        if (_war3Initialized)
            throw new InvalidOperationException("War3Init 只能调用一次");
        _war3Initialized = true;

        var players = War3NativeBootstrap.CreatePlayers(Store, 16);
        // 初始化玩家
        PlayerHelper.InitializePlayers(ref players);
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
        //启动中心计时器
        War3NativeBootstrap.StartMainTimer(TICK_RATE, tick =>
        {
            UIInput.Pump(tick.time);
            UISyncBridge.Flush(Store);
            Root.Update(tick);
            TimeSpan += TICK_RATE;
            Tick?.Invoke(tick);
        });
    }
}