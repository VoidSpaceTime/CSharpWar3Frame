using Friflo.Engine.ECS;
using War3Frame.Components;

namespace War3Frame;

/// <summary>
/// 光环/领域发射器的锚点：区分几何中心与阵营关系 owner。
/// 地面区域保持自身 <see cref="Position"/> 为几何中心，单位光环跟随 <see cref="owner"/>。
/// </summary>
public struct AuraAnchor : IComponent
{
    /// <summary>关系 owner（阵营筛选与成员事件 source）；几何中心仅由 <see cref="followOwner"/> 决定。</summary>
    public Entity owner;

    /// <summary>为 true 时中心取 owner 的 Position；为 false 时中心取发射器自身的 Position。</summary>
    public bool followOwner;
}

/// <summary>发射器作用半径（平面距离）。</summary>
public struct AuraShape : IComponent
{
    public float radius;
}

/// <summary>
/// 发射器目标筛选。
/// <see cref="useRelationFlags"/> 为 false 时走 <see cref="TargetFilter"/>；
/// 为 true 时按 owner 与目标的阵营关系 + 三个开关判定（用于单位光环）。
/// </summary>
public struct AuraFilter : IComponent
{
    public TargetFilter filter;
    public string? customFilterId;
    public bool useRelationFlags;
    public bool affectSelf;
    public bool affectAllies;
    public bool affectEnemies;
}

/// <summary>
/// 发射器施加的 Buff 载荷。
/// 数值与时长都支持公式：每次刷新重新解析，因此施法者升级/属性变化会在下一轮生效。
/// </summary>
public struct AuraPayload : IComponent
{
    public string buffId;
    public int attrTypeId;
    public ModifyType modifyType;

    /// <summary>数值公式；未配置时使用 <see cref="fallbackValue"/>。</summary>
    public EffectValueSpec value;
    public float fallbackValue;

    /// <summary>Buff 持续时间；解析结果 &gt; 0 时离开后按剩余时间到期，&lt;= 0 时离开即移除。</summary>
    public EffectValueSpec duration;
    public float fallbackDuration;

    /// <summary>公式解析所需的施法者/技能来源（地面区域使用）。</summary>
    public Entity caster;
    public Entity ability;
}

/// <summary>发射器刷新节奏。</summary>
public struct AuraPolicy : IComponent
{
    /// <summary>刷新间隔（秒）；&lt;= 0 表示每次系统更新都刷新。</summary>
    public float updateInterval;

    /// <summary>距上次刷新的累计时间，由使用方推进。</summary>
    public float timeSinceUpdate;

    /// <summary>是否在成员进入/离开时广播事件；默认关闭，按玩法需要开启。</summary>
    public bool emitMembershipEvents;
}

/// <summary>单位成为发射器成员的事实（由 Once 事件清理系统统一删除）。</summary>
public struct AuraEnteredEvent : IComponent
{
    /// <summary>发射器实体（光环或地面区域）。</summary>
    public Entity aura;

    /// <summary>进入范围的单位。</summary>
    public Entity unit;
}

/// <summary>单位离开发射器范围（含发射器被移除）的事实。</summary>
public struct AuraExitedEvent : IComponent
{
    /// <summary>发射器实体（光环或地面区域）。</summary>
    public Entity aura;

    /// <summary>离开范围的单位。</summary>
    public Entity unit;
}

/// <summary>
/// 发射器成员关系：成员实体上挂一个独立链实体（链字段指向发射器），
/// 因此同一单位可以同时属于多个发射器，不会互相覆盖。
/// </summary>
public struct AuraMemberLink : ILinkComponent
{
    public Entity emitter;
    public Entity unit;

    public Entity GetIndexedValue() => emitter;
}
