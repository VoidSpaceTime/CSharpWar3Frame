using Friflo.Engine.ECS;

namespace War3Frame;

public struct UnitOwner : ILinkComponent
{
    public Entity GetIndexedValue()
    {
        return player;
    }

    public UnitOwner(Entity player)
    {
        this.player = player;
    }

    public Entity player;
}

/// <summary>
/// 单位攻击形态。区分攻击方式的离散分类，与数值属性（AttackRange 等）分离：
/// 攻击类型是"形态切换"语义（近战单位装备弓可临时变远程），需运行时改写，故为状态组件而非 UnitBase 静态字段。
/// </summary>
public enum AttackType
{
    /// <summary>近战：攻击命中直接结算伤害。</summary>
    Melee,

    /// <summary>远程：攻击命中生成投射物，命中后再结算伤害（投射物模拟为后续增量）。</summary>
    Ranged,

    /// <summary>闪电链攻击（实现细节待后续增量）。</summary>
    Chain,
}

/// <summary>
/// 单位攻击形态状态。缺省 Melee（无此组件 = 近战）。
/// 运行时通过 AttackHelper.SetAttackType 改写（装备/技能/buff 临时变更），
/// 不进入 Attr 数值模型——形态切换是覆盖语义，非数值加减。
/// </summary>
public struct AttackTypeState : IComponent
{
    public AttackType value;
}

/// <summary>
/// 远程攻击弹道的命中结算快照。到达后按快照发伤害，过期则丢弃。
/// </summary>
public struct AttackProjectileImpact : IComponent
{
    public Entity attacker;
    public Entity target;
    public float damage;
    public int token;
}

/// <summary>
/// 闪电链跳数与衰减。缺省 4 跳（含第一跳）、每跳乘 0.85。
/// </summary>
public struct AttackChainConfig : IComponent
{
    public int maxJumps;
    public float decay;
    /// <summary>原生闪电四字码；为空时不创建闪电连线。</summary>
    public string? lightningCode;
    /// <summary>闪电连线持续时间（秒）；<=0 使用默认 0.2。</summary>
    public float lightningDuration;
}

public struct UnitBase : IComponent
{
    public string templateName;
    public string name;
}

/// <summary>
/// War3 原生单位句柄缓存。
/// 仅供 Native/Execution 层执行副作用使用，长期语义仍以 ECS 组件为准。
/// </summary>
public struct UnitNative : IComponent
{
    public JUnit unit;
    public JPlayer player;
    /// <summary>是否已同步过原生当前订单快照。</summary>
    public bool orderSynced;
    /// <summary>原生当前订单是否为 move。</summary>
    public bool isMoveOrder;
}

/// <summary>原生生命/法力上限已统一为 10000；原生同步系统首次见到该单位时打标，只处理一次。</summary>
public struct UnitNativeScaleTag : ITag;

/// <summary>
/// 原生同步快照，仅用于连续字段 compare-sync。
/// </summary>
public struct UnitNativeSyncSnapshot : IComponent
{
    public UnitNativeSyncEntry entry0;
    public UnitNativeSyncEntry entry1;
    public UnitNativeSyncEntry entry2;

    /// <summary>无 MoveSpeed 属性时捕获的原生默认移速基线。</summary>
    public float moveSpeedBaseline;

    /// <summary>是否已捕获移速基线。</summary>
    public bool moveSpeedBaselineCaptured;
}

/// <summary>
/// 单个原生同步条目快照。
/// </summary>
public struct UnitNativeSyncEntry
{
    public int attrTypeId;
    public bool initialized;
    public float lastCurrent;
    public float lastFinal;
}

/// <summary>
/// 原生单位创建请求
/// </summary>
public struct UnitCreateNativeRequest : IComponent
{
    public JPlayer player;
    public float x;
    public float y;
    public float facing;
    public int unitTypeId;
}
