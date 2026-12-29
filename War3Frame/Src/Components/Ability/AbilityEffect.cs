using System.Numerics;
using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Src.Components;

namespace War3Frame;

/// <summary>
/// 记录一次效果的来源。
/// caster 是执行者；ability 始终指向提供配置的技能，包括物品的 companion ability。
/// </summary>
public struct EffectSource : IComponent
{
    public Entity caster;
    public Entity ability;
}

/// <summary>
/// 记录物品来源施法的显式上下文，延迟结算不得从当前 AbilityOwner 反推 user。
/// </summary>
public struct ItemEffectOrigin : IComponent
{
    public Entity item;
    public Entity user;
}

/// <summary>
/// 记录效果目标。targetUnit 为空时表示点目标或纯区域效果。
/// </summary>
public struct EffectTargetInfo : IComponent
{
    public Entity targetUnit;
    public float targetX;
    public float targetY;
}

/// <summary>
/// 单次效果执行上下文。
/// sourceEffect 用于标记区域搜索产生的子效果，effectId 用于调试和追踪链路。
/// </summary>
public struct AbilityEffectContext : IComponent
{
    public Entity caster;
    public Entity ability;
    public Entity sourceEffect;
    public Entity targetUnit;
    public float targetX;
    public float targetY;
    public int effectId;
}

/// <summary>效果仍在等待 projectile / area / settlement 系统处理。</summary>
/// <summary>
/// 特效待结算标记（effect 实体已生成、等待结算系统处理）。
/// </summary>
public struct EffectPendingTag : ITag;

/// <summary>效果已经完成所有结算，可由生命周期系统清理。</summary>
public struct EffectCompleted : ITag;

/// <summary>
/// 效果被请求过期，通常由弹道或生命周期提前结束触发。
/// 当前无写入方，为后续超距 / 超时能力保留；不是死代码，勿清理。
/// </summary>
public struct EffectExpired : ITag;

public delegate float DamageFormulaFunc(Entity caster, Entity ability, Entity target, DamageEffectData damage);

/// <summary>
/// 伤害效果 payload。
/// damageFunc 是高级覆盖；普通技能优先使用 value 中的 formulaId/statId。
/// </summary>
public struct DamageEffectData : IComponent
{
    public DamageFormulaFunc damageFunc;
    public EffectValueSpec value;
    public DamageType damageType;
    public DamageSrc damageSrc;
}

public delegate float HealFormulaFunc(Entity caster, Entity ability, Entity target, HealEffectData heal);

/// <summary>
/// 治疗效果 payload。
/// healFunc 是高级覆盖；普通技能优先使用 value，旧 amount/valueTypeId 作为兼容回退。
/// </summary>
public struct HealEffectData : IComponent
{
    public HealFormulaFunc healFunc;
    public EffectValueSpec value;
    public int valueTypeId;
    public float amount;
}

/// <summary>
/// Buff 应用 payload。
/// durationValue 和 modifyValue 允许配置表用公式表达持续时间和属性值。
/// </summary>
public struct ApplyBuffData : IComponent
{
    public string buffId;
    public EffectValueSpec durationValue;
    public float duration;
    public int attrTypeId;
    public ModifyType modifyType;
    public EffectValueSpec modifyValue;
    public float value;
    public BuffRefreshBehavior refreshBehavior;
    /// <summary>UI 图标路径（供 buff 图标显示）。</summary>
    public string? icon;
    /// <summary>周期 tick 间隔（秒，0 = 不 tick）。</summary>
    public float tickInterval;
    /// <summary>Tick 行为 ID（DoT 用 "DealDamage"）。</summary>
    public string? tickActionId;
    /// <summary>每跳数值；>0 表示 DoT 型（不产生属性贡献）。</summary>
    public float tickValue;
    /// <summary>分类标签（位组合：Debuff/Control/DoT 等）。</summary>
    public BuffTag tags;
    /// <summary>Buff 实体类型（Attribute/Tick/PureTag）。</summary>
    public BuffKind kind;
    /// <summary>同一效果内多个 Buff 步骤：非空时按列表逐条施加，忽略上面的单 Buff 字段。</summary>
    public List<BuffEffectStepSpec>? buffSteps;
}

/// <summary>
/// 单位形态覆盖效果 payload：独立于通用 Buff 管线，由 UnitFormEffectSystem 消费并在目标上写 UnitFormState。
/// 来源绑定到 buffId 对应的 Buff 实体，Buff 到期/驱散后自动清理。
/// </summary>
public struct UnitFormEffectData : IComponent
{
    public string buffId;
    public int attrTypeId;
    public string model;
    public string restoreModel;
}

/// <summary>
/// Buff 由哪个效果实体新建/替换产生的关联标记：仅新建/替换时写入，供 UnitFormEffectSystem 等订阅者判断本次效果是否真正被接受。
/// </summary>
public struct BuffEffectOrigin : IComponent
{
    public Entity effect;
}

[Flags]
/// <summary>
/// 区域搜索目标过滤条件。
/// 只保留框架可评估的语义位：阵营（Self/Ally/Enemy/Neutral）、存活（Alive/Dead）与无敌（Invulnerable）。
/// 位值保持历史编号稳定：已移除的类型/隐形/魔免位不回填、不复用，避免外部按整数值持久化时错位。
/// </summary>
public enum TargetFilter
{
    None = 0,

    Self = 1 << 0,
    Ally = 1 << 1,
    Enemy = 1 << 2,
    Neutral = 1 << 3,

    // 1 << 4 ~ 1 << 8：原 Hero/Normal/Building/Summon/Ward 编号，已移除；若恢复同名能力沿用原编号，勿改作他用。
    Alive = 1 << 9,
    Dead = 1 << 10,
    Invulnerable = 1 << 11,
    // 1 << 12 ~ 1 << 13：原 Invisible/MagicImmune 编号，已移除；若恢复同名能力沿用原编号，勿改作他用。

    EnemyAlive = Enemy | Alive,
    AllyAlive = Ally | Alive,
    AllAlive = Enemy | Ally | Alive,
    AllAliveIncludeSelf = Enemy | Ally | Self | Alive,
}

/// <summary>
/// 区域搜索 payload。搜索结果会生成子 effect，让伤害/治疗/Buff 对每个目标单独结算。
/// </summary>
public struct AreaSearchData : IComponent
{
    public float centerX;
    public float centerY;
    public EffectValueSpec radiusValue;
    public int maxTargets;
    public TargetFilter filter;
    public string? customFilterId;
}

/// <summary>线形搜索 payload，用于喷火、穿刺等沿线命中的效果。</summary>
public struct LineSearchData : IComponent
{
    public EffectValueSpec rangeValue;
    public float range;
    public EffectValueSpec widthValue;
    public float width;
    public int maxTargets;
    public TargetFilter filter;
    public string? customFilterId;
    public GroundAreaTag reactionTag;
}

/// <summary>地面区域语义标签，用于区分油污、火焰和燃烧区域等反应类型。</summary>
[Flags]
public enum GroundAreaTag
{
    None = 0,
    Oil = 1 << 0,
    Fire = 1 << 1,
    Burning = 1 << 2
}

/// <summary>地面区域基础数据；位置由同实体的 Position 组件提供。</summary>
public struct GroundAreaData : IComponent
{
    public GroundAreaTag tags;
    public EffectValueSpec radiusValue;
    public float radius;
}

/// <summary>地面区域来源，用于伤害、Buff 和反应追踪。</summary>
public struct GroundAreaSource : IComponent
{
    public Entity caster;
    public Entity ability;
    public Entity sourceEffect;
}

/// <summary>地面区域创建 payload；效果结算时会生成独立的 ground area entity。</summary>
public struct GroundAreaCreateData : IComponent
{
    public GroundAreaTag tags;
    public EffectValueSpec radiusValue;
    public float radius;
    public EffectValueSpec durationValue;
    public float duration;
    public AuraPayload buff;
    public GroundAreaPeriodicDamageData periodicDamage;
    public GroundAreaReactionData reaction;
}

/// <summary>地面区域周期伤害配置；系统只发 DamageRequest，不直接扣血。</summary>
public struct GroundAreaPeriodicDamageData : IComponent
{
    public bool enabled;
    public EffectValueSpec damageValue;
    public float fallbackDamage;
    public float tickInterval;
    public float timeSinceTick;
    public DamageType damageType;
    public DamageSrc damageSrc;
    public TargetFilter filter;
    public string? customFilterId;
}

/// <summary>地面区域反应配置，例如油污遇火后生成燃烧地面。</summary>
public struct GroundAreaReactionData : IComponent
{
    public bool enabled;
    public GroundAreaTag triggerTag;
    public GroundAreaTag resultTags;
    public EffectValueSpec resultDuration;
    public float fallbackDuration;
    public GroundAreaPeriodicDamageData resultPeriodicDamage;
}

/// <summary>地面区域反应请求，表示某类效果接触到了指定区域。</summary>
public struct GroundAreaReactionRequest : IComponent
{
    public Entity source;
    public Entity groundArea;
    public GroundAreaTag incomingTag;
}

/// <summary>
/// 视觉特效 payload。系统会把它转换成 EffectBase/EffectAttachment 等 ECS 视觉实体。
/// </summary>
public struct EffectVisualData : IComponent
{
    public EffectVisualKind kind;
    public string model;
    public string? key;
    public EffectAttachType attachPoint;
    public EffectValueSpec durationValue;
    public float duration;
    public bool hasPoint;
    public float x;
    public float y;
    public float z;
    public List<EffectVisualStepSpec>? steps;
    public int nextIndex;
}

/// <summary>
/// 弹道生命周期阶段。
/// Request 阶段用于跨系统交接，避免在移动系统里直接执行到达/过期副作用。
/// </summary>
public enum ProjectileLifecyclePhase
{
    PendingStart,
    InFlight,
    ArriveRequested,
    Arrived,

    // 以下两个阶段当前无写入方，为后续超距 / 超时能力保留；不是死代码，勿清理。
    ExpireRequested,
    Expired
}

/// <summary>弹道轨迹类型。Custom 保留给后续扩展。</summary>
public enum ProjectileTrajectoryType
{
    Tracking,
    Linear,
    Bezier,
    Parabolic,
    Sinusoidal,
    Spiral,
    Custom
}

/// <summary>
/// 弹道运行时状态，只属于运行时 effect 实体，不应写回 ability 模板。
/// </summary>
public struct ProjectileRuntimeState : IComponent
{
    public ProjectileLifecyclePhase phase;
    public float elapsedTime;
    public float traveled;
    public float normalizedProgress;
    public Vector3 controlPoint1;
    public Vector3 controlPoint2;
    public float phaseOffset;
    public float dirX;
    public float dirY;
    public Entity visualEntity;

    /// <summary>曲线轨迹首帧锁定的起点；startInitialized 为 false 时尚未锁定。</summary>
    public float startX;
    public float startY;
    public float startZ;
    public bool startInitialized;
}

/// <summary>
/// 弹道效果 payload。
/// 数值字段优先支持 EffectValueSpec，旧 float 字段保留为兼容回退。
/// </summary>
public struct ProjectileData : IComponent
{
    public ProjectileTrajectoryType trajectoryType;
    public string model;
    public EffectValueSpec speedValue;
    public float speed;
    public Entity effectEntity;
    public EffectValueSpec arrivalThresholdValue;
    public float arrivalThreshold;
    public EffectValueSpec maxDistanceValue;
    public float maxDistance;
    /// <summary>配置的 maxDistance 公式算出非有限值：该弹道直接进入过期回收，避免 0 上限变成无限飞行。</summary>
    public bool maxDistanceInvalid;
    public EffectValueSpec hitRadiusValue;
    public float hitRadius;
    public TargetFilter hitFilter;
    public bool canHitSameTarget;
    public EffectSpec? arriveEffect;
}

/// <summary>
/// 请求弹道进入到达结算。
/// </summary>
public struct ProjectileArriveRequest : IComponent;

/// <summary>
/// 请求弹道进入过期结算。当前无写入方，为后续超距 / 超时能力保留；不是死代码，勿清理。
/// </summary>
public struct ProjectileExpireRequest : IComponent;

/// <summary>
/// 弹道最大存活。maxLifetime &lt;= 0 表示不启用超时；攻击弹道不挂本组件。
/// </summary>
public struct ProjectileLifetime : IComponent
{
    public float maxLifetime;
}

public struct ProjectileArrived : ITag;

/// <summary>
/// 弹道因超距或超时结束的对外事实。挂独立事件实体，不区分原因。
/// </summary>
public struct ProjectileExpiredEvent : IComponent
{
    public Entity projectile;
    public Entity source;
    public Entity target;
}
