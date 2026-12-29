using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>施法开始事实：有效施法请求被接受并建立施法状态时广播一次。</summary>
public struct CastStartedEvent : IComponent
{
    public Entity caster;
    public Entity ability;
    public Entity targetUnit;
    public float targetX;
    public float targetY;
}

/// <summary>施法效果提交事实：前摇完成并提交效果（扣费/效果触发）时广播一次。</summary>
public struct CastCommittedEvent : IComponent
{
    public Entity caster;
    public Entity ability;
    public Entity targetUnit;
    public float targetX;
    public float targetY;
}

/// <summary>施法正常结束事实：施法/引导完成后进入收尾或直接结束时广播一次。</summary>
public struct CastFinishedEvent : IComponent
{
    public Entity caster;
    public Entity ability;
    public Entity targetUnit;
    public float targetX;
    public float targetY;
}

/// <summary>施法被打断/取消事实：施法、引导或走位施法未正常完成时广播一次。</summary>
public struct CastInterruptedEvent : IComponent
{
    public Entity caster;
    public Entity ability;
    public Entity targetUnit;
    public float targetX;
    public float targetY;
}

/// <summary>技能成功装配到单位的事实。</summary>
public struct AbilityGrantedEvent : IComponent
{
    public Entity unit;
    public Entity ability;
}

/// <summary>技能从单位移除的事实。</summary>
public struct AbilityRemovedEvent : IComponent
{
    public Entity unit;
    public Entity ability;
}
