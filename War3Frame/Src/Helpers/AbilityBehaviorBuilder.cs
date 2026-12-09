namespace War3Frame.Helpers;

/// <summary>
/// 技能行为 Builder，表达触发入口和调用的效果规格。
/// </summary>
public sealed class AbilityBehaviorBuilder
{
    private readonly AbilityBehaviorSpec _spec = new();

    private AbilityBehaviorBuilder(AbilityBehaviorTrigger trigger)
    {
        _spec.trigger = trigger;
    }

    /// <summary>
    /// 创建技能真正生效点触发的行为配置。
    /// </summary>
    public static AbilityBehaviorBuilder OnEffect()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnEffect);
    }

    /// <summary>
    /// 创建持续吟唱每跳触发的行为配置。
    /// </summary>
    public static AbilityBehaviorBuilder OnChannelTick()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnChannelTick);
    }

    /// <summary>
    /// 创建技能被打断时触发的行为配置。
    /// </summary>
    public static AbilityBehaviorBuilder OnInterrupted()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnInterrupted);
    }

    /// <summary>
    /// 创建技能完整结束时触发的行为配置。
    /// </summary>
    public static AbilityBehaviorBuilder OnFinished()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnFinished);
    }

    /// <summary>
    /// 创建技能授予到单位时触发的行为配置。
    /// </summary>
    public static AbilityBehaviorBuilder OnGranted()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnGranted);
    }

    /// <summary>
    /// 创建技能从单位移除时触发的行为配置。
    /// </summary>
    public static AbilityBehaviorBuilder OnRemoved()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnRemoved);
    }

    /// <summary>
    /// 创建技能拥有者受到伤害时触发的行为配置；效果目标为伤害来源。
    /// </summary>
    public static AbilityBehaviorBuilder OnOwnerDamaged()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnOwnerDamaged);
    }

    /// <summary>
    /// 创建技能拥有者造成伤害时触发的行为配置；效果目标为被伤害单位。
    /// </summary>
    public static AbilityBehaviorBuilder OnOwnerDealDamage()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnOwnerDealDamage);
    }

    /// <summary>创建攻击命中时触发的行为配置；效果目标为被命中单位。</summary>
    public static AbilityBehaviorBuilder OnHit()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnHit);
    }

    /// <summary>创建拥有者死亡时触发的行为配置；效果目标为击杀者（可能为空）。</summary>
    public static AbilityBehaviorBuilder OnDeath()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnDeath);
    }

    /// <summary>创建拥有者装备物品时触发的行为配置。</summary>
    public static AbilityBehaviorBuilder OnEquip()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnEquip);
    }

    /// <summary>创建拥有者卸下物品时触发的行为配置。</summary>
    public static AbilityBehaviorBuilder OnUnequip()
    {
        return new AbilityBehaviorBuilder(AbilityBehaviorTrigger.OnUnequip);
    }

    /// <summary>
    /// 设置该行为触发后要执行的技能效果规格。
    /// </summary>
    public AbilityBehaviorBuilder Do(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return Do(configure(EffectChainBuilder.Chain()).Build());
    }

    /// <summary>
    /// 设置该行为触发后要执行的预构建效果规格。
    /// </summary>
    public AbilityBehaviorBuilder Do(EffectSpec effect)
    {
        _spec.effect = effect;
        return this;
    }

    /// <summary>
    /// 构建只保存触发和效果引用的行为规格。
    /// </summary>
    public AbilityBehaviorSpec Build()
    {
        return _spec;
    }
}
