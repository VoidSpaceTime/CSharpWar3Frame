using Friflo.Engine.ECS;
using War3Frame.Components;

namespace War3Frame.Helpers;

/// <summary>
/// 攻击形态预设：通过现有单位属性与 AttackTypeState/AttackChainConfig 配置近战/远程/闪电链攻击。
/// 只写 ECS 状态与属性，不调用原生攻击设置 API；重复应用覆盖既有攻击类型与配置。
/// </summary>
public static class AttackPreset
{
    /// <summary>配置近战攻击形态并写入 AttackDamage/AttackRange 等属性（attackInterval 仅写属性，当前攻击流程未读取，不改变攻速）。</summary>
    public static void ApplyMelee(Entity unit, float damage, float range, float? attackInterval = null)
    {
        ApplyBase(unit, AttackType.Melee, damage, range, attackInterval);
        unit.RemoveComponent<AttackChainConfig>();
    }

    /// <summary>配置远程攻击形态并写入攻击属性（attackInterval 仅写属性，当前攻击流程未读取，不改变攻速）；远程弹道由 AttackSimulationSystem 既有路径创建。</summary>
    public static void ApplyRanged(Entity unit, float damage, float range, float? attackInterval = null)
    {
        ApplyBase(unit, AttackType.Ranged, damage, range, attackInterval);
        unit.RemoveComponent<AttackChainConfig>();
    }

    /// <summary>配置闪电链攻击形态，写入跳跃数、衰减、可选连线编码与攻击属性（attackInterval 仅写属性，当前攻击流程未读取，不改变攻速）。</summary>
    public static void ApplyChain(Entity unit, float damage, float range, int maxJumps = 4, float decay = 0.85f,
        float? attackInterval = null, string? lightningCode = null, float lightningDuration = 0.2f)
    {
        if (maxJumps < 1)
            throw new System.ArgumentOutOfRangeException(nameof(maxJumps), maxJumps, "跳跃数必须大于等于 1");
        if (!float.IsFinite(decay) || decay <= 0f || decay > 1f)
            throw new System.ArgumentOutOfRangeException(nameof(decay), decay, "衰减系数必须在 (0,1] 内");
        if (!float.IsFinite(lightningDuration) || lightningDuration <= 0f)
            throw new System.ArgumentOutOfRangeException(nameof(lightningDuration), lightningDuration, "连线时长必须为正");
        if (lightningCode is not null && string.IsNullOrWhiteSpace(lightningCode))
            throw new System.ArgumentException("闪电编码不能为空字符串", nameof(lightningCode));

        ApplyBase(unit, AttackType.Chain, damage, range, attackInterval);
        unit.AddComponent(new AttackChainConfig
        {
            maxJumps = maxJumps,
            decay = decay,
            lightningCode = lightningCode,
            lightningDuration = lightningDuration
        });
    }

    private static void ApplyBase(Entity unit, AttackType attackType, float damage, float range, float? attackInterval)
    {
        GameContext.RequireSync();
        if (unit.IsNull)
            throw new System.ArgumentException("单位实体不能为空", nameof(unit));
        if (!float.IsFinite(damage) || damage <= 0f)
            throw new System.ArgumentOutOfRangeException(nameof(damage), damage, "攻击伤害必须为正的有限值");
        if (!float.IsFinite(range) || range <= 0f)
            throw new System.ArgumentOutOfRangeException(nameof(range), range, "攻击射程必须为正的有限值");
        if (attackInterval.HasValue && (!float.IsFinite(attackInterval.Value) || attackInterval.Value <= 0f))
            throw new System.ArgumentOutOfRangeException(nameof(attackInterval), attackInterval, "攻击间隔必须为正的有限值");

        AttackHelper.SetAttackType(unit, attackType);
        SetBaseValue(unit, AttributeHelper.AttackDamage, damage);
        SetBaseValue(unit, AttributeHelper.AttackRange, range);
        if (attackInterval.HasValue)
            SetBaseValue(unit, AttributeHelper.AttackInterval, attackInterval.Value);
    }

    /// <summary>覆盖写入属性基础值并按共享属性公式同步计算 finalValue，保证切换后首击立即读到新值。</summary>
    private static void SetBaseValue(Entity unit, int attrTypeId, float value)
    {
        var attr = AttributeHelper.GetOrCreateAttr(unit, attrTypeId, value);
        if (attr.TryGetComponent<AttrValue>(out var attrValue))
        {
            var computed = AttributeHelper.ComputeAttrValue(attr, value);
            attrValue.baseValue = value;
            attrValue.flatBonus = computed.FlatBonus;
            attrValue.percentBonus = computed.PercentBonus;
            attrValue.finalValue = computed.FinalValue;
            if (attrValue.current > attrValue.finalValue)
                attrValue.current = MathF.Max(0f, attrValue.finalValue);
            attr.AddComponent(attrValue);
        }
        attr.AddTag<AttrDirty>();
    }
}
