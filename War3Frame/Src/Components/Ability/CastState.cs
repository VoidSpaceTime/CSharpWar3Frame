using Friflo.Engine.ECS;

namespace War3Frame;

// ============================================================================

/// <summary>
/// 记录由物品使用发起的施法来源；普通施法保持默认空值。
/// </summary>
public struct ItemCastOrigin
{
    public Entity item;
    public Entity user;
}
// 施法状态机组件
// ============================================================================

/// <summary>
/// 施法阶段枚举
/// </summary>
public enum CastPhase
{
    None,           // 空闲
    MovingToCast,   // 移动到施法范围
    Casting,        // 吟唱中
    Channeling,     // 持续施法中
    Backswing,      // 后摇中
}

/// <summary>
/// 施法请求组件 - 表示玩家/AI 想要施放技能的意图
/// 由输入系统添加，由施法系统处理后移除
/// </summary>
public struct CastRequest : IComponent
{
    /// <summary>要施放的技能 Entity</summary>
    public Entity ability;

    /// <summary>目标单位（对单位施法时）</summary>
    public Entity targetUnit;

    /// <summary>目标点 X 坐标（对点施法时）</summary>
    public float targetX;

    /// <summary>目标点 Y 坐标（对点施法时）</summary>
    public float targetY;

    /// <summary>物品施法来源，供提交效果时固化 ItemEffectOrigin。</summary>
    public ItemCastOrigin itemOrigin;

    /// <summary>触发链深度；由触发动作创建请求时写入，用于驱动事件链深上限。</summary>
    public int chainDepth;
}

/// <summary>
/// 施法状态组件 - 附加到单位 Entity 上，表示当前的施法状态
/// </summary>
public struct CastState : IComponent
{
    /// <summary>当前施法阶段</summary>
    public CastPhase phase;

    /// <summary>当前施放的技能 Entity</summary>
    public Entity ability;

    /// <summary>目标单位</summary>
    public Entity targetUnit;

    /// <summary>目标点 X</summary>
    public float targetX;

    /// <summary>目标点 Y</summary>
    public float targetY;

    /// <summary>阶段计时器（吟唱/持续时间倒计时）</summary>
    public float timer;

    /// <summary>生效点是否已经提交。</summary>
    public bool effectCommitted;

    /// <summary>从请求复制的物品施法来源。</summary>
    public ItemCastOrigin itemOrigin;

    /// <summary>
    /// 施法开始时是否带单位目标。目标实体被删除后 <see cref="targetUnit"/> 会变成空引用，
    /// 需要这份快照才能区分“本来就是点/无目标”和“目标已丢失”。
    /// </summary>
    public bool hasUnitTarget;

    /// <summary>本次施法继承的触发链深度。</summary>
    public int chainDepth;

    /// <summary>当前目标最近一次死亡的链深；仅目标丢失打断时合并，复活或再次死亡会覆盖。</summary>
    public int targetDeathDepth;
}

/// <summary>
/// 持续施法状态组件 - 当技能需要持续施法时添加
/// </summary>
public struct ChannelState : IComponent
{
    /// <summary>持续施法剩余时间</summary>
    public float remaining;

    /// <summary>持续施法总时长</summary>
    public float duration;

    /// <summary>持续施法的技能 Entity</summary>
    public Entity ability;

    /// <summary>持续施法 tick 间隔。</summary>
    public float tickInterval;

    /// <summary>下一次 tick 的剩余时间。</summary>
    public float tickTimer;
}

/// <summary>
/// 施法被打断标记 - 用于标识施法被外部因素打断。
/// 消费方：CastingSystem / ChannelingSystem / MoveToCastSystem（读到后执行 InterruptCast / InterruptChannel / CancelCastMovement）。
/// 添加方：外部显式打断请求（如剧情/主动取消，由调用方 AddTag）；受控打断（眩晕/沉默/击飞）由施法/引导系统 tick 轮询 ControlHelper 直接调用打断，不依赖本 Tag。
/// </summary>
public struct CastInterruptedTag : ITag { }

/// <summary>触发动作打断施法时携带的链深；由施法系统消费并继承到打断事件与 OnInterrupted 效果。</summary>
public struct CastInterruptDepth : IComponent
{
    /// <summary>触发打断链路的下一跳链深。</summary>
    public int chainDepth;
}

/// <summary>挂起的施法打断请求深度（例如死亡导致），由施法系统消费；与 CastInterruptDepth 合并取最大值。</summary>
public struct PendingCastInterrupt : IComponent
{
    /// <summary>触发打断链路的下一跳链深。</summary>
    public int chainDepth;
}

/// <summary>移动命令携带的触发链深，用于 Move 动作替换走位施法时继承打断链深。</summary>
public struct MoveChainDepth : IComponent
{
    /// <summary>产生该移动命令的触发链深。</summary>
    public int chainDepth;
}


