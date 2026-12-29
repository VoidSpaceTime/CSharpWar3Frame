using Friflo.Engine.ECS;
using War3Frame.Components;

namespace War3Frame.Helpers;

/// <summary>
/// 完整技能 Builder，统一写入基础信息、数值和行为配置。
/// </summary>
public sealed class AbilitySpecBuilder
{
    private readonly AbilitySpec _spec = new();

    private AbilitySpecBuilder(string templateName)
    {
        _spec.templateName = templateName;
    }

    /// <summary>
    /// 创建指定模板名的技能规格 Builder。
    /// </summary>
    public static AbilitySpecBuilder Create(string templateName)
    {
        return new AbilitySpecBuilder(templateName);
    }

    /// <summary>
    /// 设置技能显示名称。
    /// </summary>
    public AbilitySpecBuilder Name(string name)
    {
        _spec.name = name;
        return this;
    }

    /// <summary>
    /// 设置技能说明文本。
    /// </summary>
    public AbilitySpecBuilder Description(string description)
    {
        _spec.description = description;
        return this;
    }

    /// <summary>
    /// 设置技能目标类型。
    /// </summary>
    public AbilitySpecBuilder TargetType(AbilityTargetType targetType)
    {
        _spec.targetType = targetType;
        return this;
    }

    /// <summary>
    /// 设置技能固定基础数值。
    /// </summary>
    public AbilitySpecBuilder BaseValue(int statId, float value)
    {
        return BaseValue(statId, LevelValue.Fixed(value));
    }

    /// <summary>
    /// 设置技能按等级解析的基础数值。
    /// </summary>
    public AbilitySpecBuilder BaseValue(int statId, LevelValue value)
    {
        _spec.baseValues[statId] = value;
        return this;
    }

    /// <summary>
    /// 设置释放前摇时长，完成后进入技能生效点。
    /// </summary>
    public AbilitySpecBuilder CastPoint(float seconds)
    {
        return CastPoint(LevelValue.Fixed(seconds));
    }

    /// <summary>
    /// 设置按等级解析的释放前摇时长。
    /// </summary>
    public AbilitySpecBuilder CastPoint(LevelValue seconds)
    {
        _spec.castPoint = seconds;
        return this;
    }

    /// <summary>
    /// 设置释放后摇时长，技能生效后进入该阶段。
    /// </summary>
    public AbilitySpecBuilder Backswing(float seconds)
    {
        return Backswing(LevelValue.Fixed(seconds));
    }

    /// <summary>
    /// 设置按等级解析的释放后摇时长。
    /// </summary>
    public AbilitySpecBuilder Backswing(LevelValue seconds)
    {
        _spec.backswing = seconds;
        return this;
    }

    /// <summary>
    /// 设置持续吟唱时长和 tick 间隔。
    /// </summary>
    public AbilitySpecBuilder Channel(float duration, float tickInterval = 0f)
    {
        return Channel(LevelValue.Fixed(duration), LevelValue.Fixed(tickInterval));
    }

    /// <summary>
    /// 设置按等级解析的持续吟唱时长和 tick 间隔。
    /// </summary>
    public AbilitySpecBuilder Channel(LevelValue duration, LevelValue tickInterval = default)
    {
        _spec.channelDuration = duration;
        _spec.channelTickInterval = tickInterval.kind == default && tickInterval.Resolve(1) == 0f
            ? LevelValue.Fixed(0f)
            : tickInterval;
        return this;
    }

    /// <summary>
    /// 设置技能经验曲线和最高等级。
    /// </summary>
    public AbilitySpecBuilder Experience(ExperienceCurve curve, int maxLevel = 0, float currentExp = 0f)
    {
        _spec.experience = new ExperienceData
        {
            currentExp = currentExp,
            totalExp = currentExp,
            maxLevel = maxLevel,
            curve = curve
        };
        return this;
    }

    /// <summary>
    /// 设置技能点加点上限；&gt; 0 表示该技能可被技能点升级，且经验系统不对其做熟练度自动升级。
    /// </summary>
    public AbilitySpecBuilder MaxLevel(int maxLevel)
    {
        _spec.maxLevel = Math.Max(0, maxLevel);
        return this;
    }

    /// <summary>
    /// 设置被动属性贡献；BuildTo 时写入 AttributeContributionEntry，挂载到技能槽后按属性贡献层生效。
    /// </summary>
    public AbilitySpecBuilder AttributeContribution(int attrTypeId, ModifyType modifyType, float value, int priority = 0)
    {
        _spec.attributeContribution = new AttributeContributionEntry
        {
            attrTypeId = attrTypeId,
            modifyType = modifyType,
            value = value,
            priority = priority
        };
        return this;
    }

    /// <summary>
    /// 添加完整行为规格，适合需要显式控制触发时机和流程的技能。
    /// </summary>
    public AbilitySpecBuilder Behavior(AbilityBehaviorSpec behavior)
    {
        _spec.behaviors.Add(behavior);
        return this;
    }

    /// <summary>
    /// 添加技能真正生效点触发的效果链；同一技能已有 OnEffect 时把步骤合并进同一效果链（运行时只取第一条 OnEffect）。
    /// 注意：同一效果内同类结算步骤（如两个 Damage）仍受单组件承载限制，建议追加不同类别步骤或使用 OnFinished。
    /// </summary>
    public AbilitySpecBuilder OnEffect(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        for (var i = 0; i < _spec.behaviors.Count; i++)
        {
            var behavior = _spec.behaviors[i];
            if (behavior.trigger != AbilityBehaviorTrigger.OnEffect || behavior.effect == null)
                continue;

            // 克隆原效果链与行为对象，避免原地修改通过 Behavior(...) 共享给其他技能的 EffectSpec/行为实例。
            var merged = new EffectSpec();
            merged.steps.AddRange(behavior.effect.steps);
            var builder = EffectChainBuilder.Continue(merged);
            var returned = configure(builder);
            if (returned != null && !ReferenceEquals(returned, builder))
                merged.steps.AddRange(returned.Build().steps);
            _spec.behaviors[i] = new AbilityBehaviorSpec
            {
                trigger = AbilityBehaviorTrigger.OnEffect,
                effect = merged
            };
            return this;
        }

        return AddEffectBehavior(AbilityBehaviorTrigger.OnEffect, configure);
    }

    /// <summary>
    /// 添加持续吟唱每跳触发的效果链。
    /// </summary>
    public AbilitySpecBuilder OnChannelTick(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnChannelTick, configure);
    }

    /// <summary>
    /// 添加施法被打断时触发的效果链。
    /// </summary>
    public AbilitySpecBuilder OnInterrupted(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnInterrupted, configure);
    }

    /// <summary>
    /// 添加技能完整结束时触发的效果链。
    /// </summary>
    public AbilitySpecBuilder OnFinished(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnFinished, configure);
    }

    /// <summary>
    /// 添加技能授予时触发的效果链。
    /// </summary>
    public AbilitySpecBuilder OnGranted(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnGranted, configure);
    }

    /// <summary>
    /// 添加技能移除时触发的效果链。
    /// </summary>
    public AbilitySpecBuilder OnRemoved(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnRemoved, configure);
    }

    /// <summary>
    /// 添加拥有者受到伤害时触发的效果链（目标为伤害来源）。
    /// </summary>
    public AbilitySpecBuilder OnOwnerDamaged(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnOwnerDamaged, configure);
    }

    /// <summary>
    /// 添加拥有者造成伤害时触发的效果链（目标为被伤害单位）。
    /// </summary>
    public AbilitySpecBuilder OnOwnerDealDamage(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnOwnerDealDamage, configure);
    }

    /// <summary>添加攻击命中时触发的效果链（目标为被命中单位）。</summary>
    public AbilitySpecBuilder OnHit(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnHit, configure);
    }

    /// <summary>添加拥有者死亡时触发的效果链（目标为击杀者，可能为空）。</summary>
    public AbilitySpecBuilder OnDeath(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnDeath, configure);
    }

    /// <summary>添加拥有者装备物品时触发的效果链。</summary>
    public AbilitySpecBuilder OnEquip(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnEquip, configure);
    }

    /// <summary>添加拥有者卸下物品时触发的效果链。</summary>
    public AbilitySpecBuilder OnUnequip(Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        return AddEffectBehavior(AbilityBehaviorTrigger.OnUnequip, configure);
    }

    /// <summary>
    /// 添加周期被动：每 interval 秒触发一次效果链。
    /// </summary>
    public AbilitySpecBuilder Periodic(float interval, Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        _spec.periodicInterval = interval;
        return AddEffectBehavior(AbilityBehaviorTrigger.Periodic, configure);
    }

    /// <summary>
    /// 构建完整技能规格数据。
    /// </summary>
    public AbilitySpec Build()
    {
        return _spec;
    }

    /// <summary>
    /// 将技能规格写入现有 ability entity；写入前对 spec 做快照，后续在同一 Builder 上追加修改不影响已构建技能。
    /// </summary>
    public Entity BuildTo(Entity ability, int level)
    {
        Apply(ability, level, Snapshot(_spec));
        return ability;
    }

    /// <summary>复制构建规格与行为列表，隔离同一 Builder 多次 BuildTo 及后续 OnEffect 追加。</summary>
    private static AbilitySpec Snapshot(AbilitySpec source)
    {
        var copy = new AbilitySpec
        {
            templateName = source.templateName,
            name = source.name,
            description = source.description,
            targetType = source.targetType,
            experience = source.experience,
            maxLevel = source.maxLevel,
            castPoint = source.castPoint,
            backswing = source.backswing,
            channelDuration = source.channelDuration,
            channelTickInterval = source.channelTickInterval,
            periodicInterval = source.periodicInterval,
            attributeContribution = source.attributeContribution
        };
        foreach (var pair in source.baseValues)
            copy.baseValues[pair.Key] = pair.Value;
        foreach (var behavior in source.behaviors)
        {
            copy.behaviors.Add(new AbilityBehaviorSpec
            {
                trigger = behavior.trigger,
                effect = behavior.effect
            });
        }
        return copy;
    }

    private AbilitySpecBuilder AddEffectBehavior(AbilityBehaviorTrigger trigger,
        Func<EffectChainBuilder, EffectChainBuilder> configure)
    {
        var effect = configure(EffectChainBuilder.Chain()).Build();
        _spec.behaviors.Add(new AbilityBehaviorSpec
        {
            trigger = trigger,
            effect = effect
        });
        return this;
    }

    /// <summary>
    /// 将已完成的技能规格按指定等级写入 ability，供内部模板复用统一应用逻辑。
    /// </summary>
    internal static void Apply(Entity ability, int level, AbilitySpec spec)
    {
        ability.AddComponent(new AbilityBase
        {
            templateName = spec.templateName,
            level = level,
            Name = spec.name,
            Description = spec.description,
            state = AbilityState.Ready,
            targetType = spec.targetType
        });

        ApplyLevelValues(ability, spec, level);

        if (spec.experience.HasValue)
            ability.AddComponent(spec.experience.Value);

        ability.AddComponent(new AbilitySpecData { spec = spec });
        if (spec.attributeContribution.HasValue)
            ability.AddComponent(spec.attributeContribution.Value);
        if (spec.periodicInterval > 0f)
        {
            ability.AddComponent(new AbilityPeriodicState
            {
                interval = spec.periodicInterval,
                remaining = spec.periodicInterval
            });
        }

        if (spec.behaviors.Count > 0)
        {
            ability.AddComponent(new AbilityBehaviorData
            {
                behaviors = spec.behaviors
            });

            var effect = FindEffect(spec.behaviors, AbilityBehaviorTrigger.OnEffect);
            if (effect != null)
                AbilityHelper.SetEffectSpec(ability, effect);
        }
    }

    internal static void ApplyLevelValues(Entity ability, AbilitySpec spec, int level)
    {
        foreach (var (statId, value) in spec.baseValues)
            AbilityHelper.SetBaseValue(ability, statId, value.Resolve(level));

        AbilityHelper.SetBaseValue(ability, AbilityHelper.CastTime, spec.castPoint.Resolve(level));
        AbilityHelper.SetBaseValue(ability, AbilityHelper.BackswingDuration, spec.backswing.Resolve(level));
        AbilityHelper.SetBaseValue(ability, AbilityHelper.ChannelDuration, spec.channelDuration.Resolve(level));
        AbilityHelper.SetBaseValue(ability, AbilityHelper.ChannelTickInterval, spec.channelTickInterval.Resolve(level));
    }

    private static EffectSpec? FindEffect(List<AbilityBehaviorSpec> behaviors, AbilityBehaviorTrigger trigger)
    {
        foreach (var behavior in behaviors)
        {
            if (behavior.trigger == trigger && behavior.effect != null)
                return behavior.effect;
        }

        return null;
    }
}
