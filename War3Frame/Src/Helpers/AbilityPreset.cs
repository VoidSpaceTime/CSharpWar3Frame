using System;
using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Src.Components;

namespace War3Frame.Helpers;

/// <summary>控制预设类型：映射现有 Stun/Root/Silence/NoAttack 控制属性，不走单独字符串控制 ID。</summary>
public enum ControlKind
{
    /// <summary>眩晕：Buff 写入 Stun 属性，暂停由原生投影层处理。</summary>
    Stun,
    /// <summary>定身：Buff 写入 Root 属性，移速 0 由原生投影层处理。</summary>
    Root,
    /// <summary>沉默：Buff 写入 Silence 属性，施法锁定由原生投影层处理。</summary>
    Silence,
    /// <summary>缴械：Buff 写入 NoAttack 属性，禁攻由原生投影层处理。</summary>
    Disarm
}

/// <summary>
/// 常用技能预设：返回配置好的 <see cref="AbilitySpecBuilder"/>，只组合现有 Builder 与组件/属性，
/// 不新增系统/组件/事件，不调用 War3 原生 API，也不内置任何模型/贴图/音效路径。
/// 成长性：伤害/治疗/半径/控制与变形时长使用 AbilityHelper.* 属性 ID 与 AbilityValue.AbilityStat；
/// DoT 每跳伤害、SelfBuff 贡献值、PassiveAttribute 贡献值为固定数值（不随等级变化）。
/// </summary>
public static class AbilityPreset
{
    private const float DefaultArrivalThreshold = 30f;

    /// <summary>单体伤害预设：Unit 目标 + DamageAmount/Range/Cooldown/Mana 属性 + OnEffect 伤害步骤。</summary>
    public static AbilitySpecBuilder SingleTargetDamage(string templateName, float damage, DamageType damageType,
        float range, float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(damage, nameof(damage));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));

        return CreateAbility(templateName, AbilityTargetType.Unit, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.DamageAmount, damage)
            .OnEffect(e => e.Damage(AbilityValue.AbilityStat(AbilityHelper.DamageAmount), damageType, DamageSrc.Skill));
    }

    /// <summary>区域伤害预设：Point 目标 + Area(EnemyAlive) + 伤害步骤。</summary>
    public static AbilitySpecBuilder AreaDamage(string templateName, float damage, DamageType damageType,
        float radius, float range, float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(damage, nameof(damage));
        RequirePositive(radius, nameof(radius));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));

        return CreateAbility(templateName, AbilityTargetType.Point, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.DamageAmount, damage)
            .BaseValue(AbilityHelper.Radius, radius)
            .OnEffect(e => e
                .Area(TargetFilter.EnemyAlive, radius: AbilityValue.AbilityStat(AbilityHelper.Radius))
                .Damage(AbilityValue.AbilityStat(AbilityHelper.DamageAmount), damageType, DamageSrc.Skill));
    }

    /// <summary>
    /// 弹道伤害预设：radius &gt; 0 为 Point 目标（到达后按区域选敌），radius = 0 为 Unit 目标（到达后单体伤害）。
    /// 弹道视觉模型留空，由调用方追加 Effect 步骤或配置；拒绝永不触发到达结算的 Linear 轨迹。
    /// </summary>
    public static AbilitySpecBuilder ProjectileDamage(string templateName, float damage, DamageType damageType,
        float radius, float speed, ProjectileTrajectoryType trajectoryType, float range,
        float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(damage, nameof(damage));
        RequireNonNegative(radius, nameof(radius));
        RequirePositive(speed, nameof(speed));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));
        if (trajectoryType == ProjectileTrajectoryType.Linear)
            throw new ArgumentOutOfRangeException(nameof(trajectoryType), trajectoryType,
                "Linear 轨迹按飞行距离过期、不会触发到达伤害，请使用 Tracking/曲线轨迹");

        var targetType = radius > 0f ? AbilityTargetType.Point : AbilityTargetType.Unit;
        return CreateAbility(templateName, targetType, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.DamageAmount, damage)
            .BaseValue(AbilityHelper.ProjectileSpeed, speed)
            .BaseValue(AbilityHelper.ArrivalThreshold, DefaultArrivalThreshold)
            .BaseValue(AbilityHelper.Radius, radius)
            .OnEffect(e => e.Projectile(
                model: string.Empty,
                speed: AbilityValue.AbilityStat(AbilityHelper.ProjectileSpeed),
                trajectoryType: trajectoryType,
                arrivalThreshold: AbilityValue.AbilityStat(AbilityHelper.ArrivalThreshold),
                // 发射时按生效后的技能 Range/ProjectileSpeed 计算独立飞行时限（避免射程/弹速成长后误过期）。
                maxLifetime: AbilityValue.Formula(EffectFormulaIds.AbilityProjectileLifetime),
                onArrive: arrive => radius > 0f
                    ? arrive
                        .Area(TargetFilter.EnemyAlive, radius: AbilityValue.AbilityStat(AbilityHelper.Radius))
                        .Damage(AbilityValue.AbilityStat(AbilityHelper.DamageAmount), damageType, DamageSrc.Skill)
                    : arrive.Damage(AbilityValue.AbilityStat(AbilityHelper.DamageAmount), damageType, DamageSrc.Skill)));
    }

    /// <summary>单体治疗预设：Unit 目标 + HealAmount/Range 等属性 + OnEffect 治疗步骤。</summary>
    public static AbilitySpecBuilder SingleTargetHeal(string templateName, float heal, float range,
        float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(heal, nameof(heal));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));

        return CreateAbility(templateName, AbilityTargetType.Unit, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.HealAmount, heal)
            .OnEffect(e => e.Heal(AbilityValue.AbilityStat(AbilityHelper.HealAmount)));
    }

    /// <summary>单体控制预设：Unit 目标 + 对应控制属性 Buff（ReplaceIfLonger，独占时长）。</summary>
    public static AbilitySpecBuilder UnitControl(string templateName, ControlKind control, float duration,
        float range, float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(duration, nameof(duration));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));
        RequireControl(control);

        return CreateAbility(templateName, AbilityTargetType.Unit, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.Duration, duration)
            .OnEffect(e => AppendControl(e, templateName, control, AbilityValue.AbilityStat(AbilityHelper.Duration)));
    }

    /// <summary>区域控制预设：Point 目标 + Area(EnemyAlive) + 对应控制属性 Buff。</summary>
    public static AbilitySpecBuilder AreaControl(string templateName, ControlKind control, float duration,
        float radius, float range, float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(duration, nameof(duration));
        RequirePositive(radius, nameof(radius));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));
        RequireControl(control);

        return CreateAbility(templateName, AbilityTargetType.Point, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.Duration, duration)
            .BaseValue(AbilityHelper.Radius, radius)
            .OnEffect(e => AppendControl(
                e.Area(TargetFilter.EnemyAlive, radius: AbilityValue.AbilityStat(AbilityHelper.Radius)),
                templateName, control, AbilityValue.AbilityStat(AbilityHelper.Duration)));
    }

    /// <summary>
    /// 变形预设：缴械 Buff + 沉默并承载模型覆盖的 Buff（UnitFormState 来源=Buff 实体）+ 移速百分比减速 Buff。
    /// polymorphModel 与 restoreModel 必须显式提供；模型投影由 Native 层负责。
    /// </summary>
    public static AbilitySpecBuilder Polymorph(string templateName, string polymorphModel, string restoreModel,
        float duration, float slowPercent, float range,
        float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequireName(polymorphModel, nameof(polymorphModel));
        RequireName(restoreModel, nameof(restoreModel));
        RequirePositive(duration, nameof(duration));
        if (!float.IsFinite(slowPercent) || slowPercent < 0f || slowPercent >= 1f)
            throw new ArgumentOutOfRangeException(nameof(slowPercent), slowPercent, "减速比例必须在 [0,1) 内");
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));

        var durationValue = AbilityValue.AbilityStat(AbilityHelper.Duration);
        return CreateAbility(templateName, AbilityTargetType.Unit, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.Duration, duration)
            .BaseValue(AbilityHelper.Range, range)
            .OnEffect(e => e
                .Buff($"{templateName}:disarm", durationValue, AttributeHelper.NoAttack, ModifyType.Flat,
                    AbilityValue.Constant(1f), BuffRefreshBehavior.ReplaceIfLonger,
                    tags: BuffTag.Debuff | BuffTag.Control)
                .Buff($"{templateName}:form", durationValue, AttributeHelper.Silence, ModifyType.Flat,
                    AbilityValue.Constant(1f), BuffRefreshBehavior.ReplaceIfLonger,
                    tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Silence)
                .Buff($"{templateName}:slow", durationValue, AttributeHelper.MoveSpeed, ModifyType.PercentAdd,
                    AbilityValue.Constant(-slowPercent), BuffRefreshBehavior.ReplaceIfLonger,
                    tags: BuffTag.Debuff)
                // 形态覆盖走独立 UnitForm 效果步骤，绑定到本次效果新建/替换的 :form Silence Buff 实体。
                .UnitForm(AttributeHelper.Silence, $"{templateName}:form", polymorphModel, restoreModel));
    }

    /// <summary>闪电链预设：Unit 目标 + ECS 链式结算步骤；原生连线由 Native 层按请求创建。</summary>
    public static AbilitySpecBuilder ChainLightning(string templateName, float damage, DamageType damageType,
        int jumps, float decay, float radius, float range,
        float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f,
        string lightningCode = "", float lightningDuration = 0.2f,
        float lightningRed = 1f, float lightningGreen = 1f, float lightningBlue = 1f, float lightningAlpha = 1f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(damage, nameof(damage));
        if (jumps < 1)
            throw new ArgumentOutOfRangeException(nameof(jumps), jumps, "跳数必须大于等于 1");
        if (!float.IsFinite(decay) || decay <= 0f || decay > 1f)
            throw new ArgumentOutOfRangeException(nameof(decay), decay, "衰减系数必须在 (0,1] 内");
        RequirePositive(radius, nameof(radius));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));
        RequirePositive(lightningDuration, nameof(lightningDuration));
        RequireColor(lightningRed, nameof(lightningRed));
        RequireColor(lightningGreen, nameof(lightningGreen));
        RequireColor(lightningBlue, nameof(lightningBlue));
        RequireColor(lightningAlpha, nameof(lightningAlpha));

        return CreateAbility(templateName, AbilityTargetType.Unit, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.DamageAmount, damage)
            .BaseValue(AbilityHelper.Radius, radius)
            .OnEffect(e => e.ChainLightning(
                AbilityValue.AbilityStat(AbilityHelper.DamageAmount), damageType, DamageSrc.Skill,
                jumps, decay, AbilityValue.AbilityStat(AbilityHelper.Radius),
                lightningCode, lightningDuration,
                lightningRed, lightningGreen, lightningBlue, lightningAlpha));
    }

    /// <summary>持续伤害预设：Unit 目标 + DealDamage 周期 Buff，Buff ID 使用模板名前缀隔离。</summary>
    public static AbilitySpecBuilder DamageOverTime(string templateName, float duration, float tickValue,
        float tickInterval, float range, float cooldown = 0f, float manaCost = 0f, float castPoint = 0f,
        float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(duration, nameof(duration));
        RequirePositive(tickValue, nameof(tickValue));
        RequirePositive(tickInterval, nameof(tickInterval));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));

        return CreateAbility(templateName, AbilityTargetType.Unit, range, cooldown, manaCost, castPoint, backswing)
            .BaseValue(AbilityHelper.Duration, duration)
            .OnEffect(e => e.DoT($"{templateName}:dot",
                AbilityValue.AbilityStat(AbilityHelper.Duration), tickValue, tickInterval));
    }

    /// <summary>自身增益预设：Self 目标（施法时绑定施法者）+ Buff（默认 RefreshDuration）。</summary>
    public static AbilitySpecBuilder SelfBuff(string templateName, string buffId, float duration,
        int attrTypeId, ModifyType modifyType, float value, float cooldown = 0f, float backswing = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequireName(buffId, nameof(buffId));
        RequirePositive(duration, nameof(duration));
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "Buff 数值必须为有限值");
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(backswing, nameof(backswing));

        return AbilitySpecBuilder.Create(templateName)
            .TargetType(AbilityTargetType.Self)
            .BaseValue(AbilityHelper.Duration, duration)
            .BaseValue(AbilityHelper.CooldownDuration, cooldown)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .Backswing(backswing)
            .OnEffect(e => e.Buff(buffId, AbilityValue.AbilityStat(AbilityHelper.Duration),
                attrTypeId, modifyType, AbilityValue.Constant(value)));
    }

    /// <summary>
    /// 引导伤害预设：Channel 时长/间隔 + OnChannelTick 伤害步骤；
    /// radius &gt; 0 为 Point 目标（区域选取敌人），radius = 0 为 Unit 目标（单体伤害）。
    /// </summary>
    public static AbilitySpecBuilder ChanneledDamage(string templateName, float duration, float tickInterval,
        float damage, DamageType damageType, float range,
        float cooldown = 0f, float manaCost = 0f, float castPoint = 0f, float backswing = 0f,
        float radius = 0f)
    {
        RequireName(templateName, nameof(templateName));
        RequirePositive(duration, nameof(duration));
        RequirePositive(tickInterval, nameof(tickInterval));
        RequirePositive(damage, nameof(damage));
        RequirePositive(range, nameof(range));
        RequireNonNegative(cooldown, nameof(cooldown));
        RequireNonNegative(manaCost, nameof(manaCost));
        RequireNonNegative(castPoint, nameof(castPoint));
        RequireNonNegative(backswing, nameof(backswing));
        RequireNonNegative(radius, nameof(radius));

        var builder = AbilitySpecBuilder.Create(templateName)
            .TargetType(radius > 0f ? AbilityTargetType.Point : AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.DamageAmount, damage)
            .BaseValue(AbilityHelper.Range, range)
            .BaseValue(AbilityHelper.CooldownDuration, cooldown)
            .BaseValue(AbilityHelper.ManaCost, manaCost)
            .CastPoint(castPoint)
            .Backswing(backswing)
            .Channel(duration, tickInterval);
        if (radius > 0f)
            builder.BaseValue(AbilityHelper.Radius, radius);

        return builder.OnChannelTick(e => radius > 0f
            ? e.Area(TargetFilter.EnemyAlive, radius: AbilityValue.AbilityStat(AbilityHelper.Radius))
                .Damage(AbilityValue.AbilityStat(AbilityHelper.DamageAmount), damageType, DamageSrc.Skill)
            : e.Damage(AbilityValue.AbilityStat(AbilityHelper.DamageAmount), damageType, DamageSrc.Skill));
    }

    /// <summary>被动属性预设：None 目标 + AttributeContributionEntry，挂载到技能槽后按属性贡献层生效。</summary>
    public static AbilitySpecBuilder PassiveAttribute(string templateName, int attrTypeId, ModifyType modifyType, float value)
    {
        RequireName(templateName, nameof(templateName));
        if (AttributeHelper.GetName(attrTypeId) is null)
            throw new ArgumentException($"未注册的属性 ID：{attrTypeId}", nameof(attrTypeId));
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value), value, "属性贡献值必须为有限值");

        return AbilitySpecBuilder.Create(templateName)
            .TargetType(AbilityTargetType.None)
            .AttributeContribution(attrTypeId, modifyType, value);
    }

    private static AbilitySpecBuilder CreateAbility(string templateName, AbilityTargetType targetType,
        float range, float cooldown, float manaCost, float castPoint, float backswing)
    {
        return AbilitySpecBuilder.Create(templateName)
            .TargetType(targetType)
            .BaseValue(AbilityHelper.Range, range)
            .BaseValue(AbilityHelper.CooldownDuration, cooldown)
            .BaseValue(AbilityHelper.ManaCost, manaCost)
            .CastPoint(castPoint)
            .Backswing(backswing);
    }

    private static EffectChainBuilder AppendControl(EffectChainBuilder chain, string templateName,
        ControlKind control, AbilityValue duration)
    {
        var durationSpec = duration.EffectValue;
        return control switch
        {
            ControlKind.Stun => chain.Buff($"{templateName}:stun", durationSpec, AttributeHelper.Stun,
                ModifyType.Flat, EffectValueSpec.Constant(1f), BuffRefreshBehavior.ReplaceIfLonger,
                tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun),
            ControlKind.Root => chain.Buff($"{templateName}:root", durationSpec, AttributeHelper.Root,
                ModifyType.Flat, EffectValueSpec.Constant(1f), BuffRefreshBehavior.ReplaceIfLonger,
                tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Root),
            ControlKind.Silence => chain.Buff($"{templateName}:silence", durationSpec, AttributeHelper.Silence,
                ModifyType.Flat, EffectValueSpec.Constant(1f), BuffRefreshBehavior.ReplaceIfLonger,
                tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Silence),
            ControlKind.Disarm => chain.Buff($"{templateName}:disarm", durationSpec, AttributeHelper.NoAttack,
                ModifyType.Flat, EffectValueSpec.Constant(1f), BuffRefreshBehavior.ReplaceIfLonger,
                tags: BuffTag.Debuff | BuffTag.Control),
            _ => throw new ArgumentOutOfRangeException(nameof(control), control, "未知控制类型")
        };
    }

    private static void RequireControl(ControlKind control)
    {
        if (control is not (ControlKind.Stun or ControlKind.Root or ControlKind.Silence or ControlKind.Disarm))
            throw new ArgumentOutOfRangeException(nameof(control), control, "未知控制类型");
    }

    private static void RequireName(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("参数不能为空", paramName);
    }

    private static void RequirePositive(float value, string paramName)
    {
        if (!float.IsFinite(value) || value <= 0f)
            throw new ArgumentOutOfRangeException(paramName, value, "必须为正的有限值");
    }

    private static void RequireNonNegative(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f)
            throw new ArgumentOutOfRangeException(paramName, value, "必须为非负的有限值");
    }

    private static void RequireColor(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f || value > 1f)
            throw new ArgumentOutOfRangeException(paramName, value, "颜色分量必须在 [0,1] 内");
    }
}
