using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Src.Components;

namespace War3Frame;

/// <summary>
/// 控制效果帮助类 - 检查单位的控制状态
/// 控制效果通过属性系统实现，值 > 0 表示效果生效
/// </summary>
public static class ControlHelper
{
    /// <summary>
    /// 单个控制属性的映射：属性 ID + 免疫属性 ID + 对应 ControlType。
    /// 显式关联，不依赖数组下标与枚举序号对齐。
    /// </summary>
    public readonly record struct ControlAttrEntry(int AttrId, int ImmunityAttrId, ControlType ControlType);

    /// <summary>
    /// 控制属性映射表——控制/免疫映射的唯一权威来源（检测系统与免疫查询共用）。
    /// 新增控制类型时只在本表追加一条。
    /// Stun / CrackFly 的原生暂停动作由 Pause 合成承担；Pause 不进本表（由合成判定单独消费）。
    /// </summary>
    public static readonly ControlAttrEntry[] ControlAttrs =
    {
        new(AttributeHelper.Stun, AttributeHelper.StunImmunity, ControlType.Stun),
        new(AttributeHelper.Silence, AttributeHelper.SilenceImmunity, ControlType.Silence),
        new(AttributeHelper.NoAttack, AttributeHelper.NoAttackImmunity, ControlType.NoAttack),
        new(AttributeHelper.Root, AttributeHelper.RootImmunity, ControlType.Root),
        new(AttributeHelper.CrackFly, AttributeHelper.CrackFlyImmunity, ControlType.CrackFly),
    };

    /// <summary>
    /// 判断属性类型是否为控制属性（在 ControlAttrs 权威表内）。
    /// </summary>
    public static bool IsControlAttr(int attrTypeId)
    {
        foreach (var entry in ControlAttrs)
        {
            if (attrTypeId == entry.AttrId)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 施加时吸收判定：目标处于无敌（Invulnerable > 0）或持有对应免疫属性时，
    /// 本次控制贡献计 0，且不会在无敌/免疫解除后延迟生效。
    /// 只影响"施加时刻"——已存在的控制贡献不被回收（仍按原时长保留，由 GetEffectiveValue 压制读取）。
    /// </summary>
    public static bool ShouldAbsorbControl(Entity unit, int attrTypeId)
    {
        if (!IsControlAttr(attrTypeId))
            return false;

        if (GetAttrValue(unit, AttributeHelper.Invulnerable) > 0)
            return true;

        var immunityId = GetImmunityAttrId(attrTypeId);
        return immunityId.HasValue && GetAttrValue(unit, immunityId.Value) > 0;
    }

    /// <summary>
    /// 检查单位是否处于任何禁止行动的控制效果中（眩晕/击飞）
    /// </summary>
    public static bool IsIncapacitated(Entity unit)
    {
        return GetEffectiveValue(unit, AttributeHelper.Stun) > 0
               || GetEffectiveValue(unit, AttributeHelper.CrackFly) > 0;
    }

    /// <summary>
    /// 检查单位是否无法移动（眩晕/定身/击飞）
    /// </summary>
    public static bool IsImmobilized(Entity unit)
    {
        return GetEffectiveValue(unit, AttributeHelper.Stun) > 0
               || GetEffectiveValue(unit, AttributeHelper.Root) > 0
               || GetEffectiveValue(unit, AttributeHelper.CrackFly) > 0;
    }

    /// <summary>
    /// 检查单位是否无法施法（眩晕/沉默/击飞）
    /// </summary>
    public static bool IsSilenced(Entity unit)
    {
        return GetEffectiveValue(unit, AttributeHelper.Stun) > 0
               || GetEffectiveValue(unit, AttributeHelper.Silence) > 0
               || GetEffectiveValue(unit, AttributeHelper.CrackFly) > 0;
    }

    /// <summary>
    /// 检查单位当前是否允许发起新施法。
    /// 眩晕/沉默/击飞期间禁止发起新施法（不打断已开始的前摇吟唱——吟唱打断见 CastingSystem tick 语义）。
    /// </summary>
    public static bool CanCast(Entity unit)
    {
        return !IsSilenced(unit);
    }

    /// <summary>
    /// 检查单位是否无法攻击（眩晕/缴械/击飞）
    /// </summary>
    public static bool IsNoAttack(Entity unit)
    {
        return GetEffectiveValue(unit, AttributeHelper.Stun) > 0
               || GetEffectiveValue(unit, AttributeHelper.NoAttack) > 0
               || GetEffectiveValue(unit, AttributeHelper.CrackFly) > 0;
    }

    /// <summary>
    /// 获取单位某控制效果的有效值（考虑无敌与免疫）
    /// </summary>
    public static float GetEffectiveValue(Entity unit, int controlAttrId)
    {
        // 无敌压制（通用免疫）：Invulnerable 叠加态 >0 时五类控制全部读取为 0。
        // 与 StunImmunity 等免疫同构，在读取出口统一压制，避免施加入口漏拦。
        float invulnerable = GetAttrValue(unit, AttributeHelper.Invulnerable);
        if (invulnerable > 0) return 0;

        float value = GetAttrValue(unit, controlAttrId);
        if (value <= 0) return 0;

        // 检查对应的免疫
        int? immunityId = GetImmunityAttrId(controlAttrId);
        if (immunityId.HasValue)
        {
            float immunity = GetAttrValue(unit, immunityId.Value);
            if (immunity > 0) return 0; // 免疫
        }

        return value;
    }

    /// <summary>
    /// 读取当前生效控制属性上修改器携带的最大触发链深，供施法/引导被动打断继承。
    /// </summary>
    public static int GetCastInterruptChainDepth(Entity unit, bool includeSilence = false)
    {
        if (unit.IsNull)
            return 0;

        var max = 0;
        foreach (var entry in ControlAttrs)
        {
            // 只统计真正会导致当前打断的控制类型：前摇/走位只看眩晕/击飞，引导额外看沉默。
            if (entry.ControlType is not (ControlType.Stun or ControlType.CrackFly)
                && !(includeSilence && entry.ControlType == ControlType.Silence))
                continue;

            // 属性被免疫/无敌压制或最终值未生效时不归因该控制类型。
            if (GetEffectiveValue(unit, entry.AttrId) <= 0)
                continue;

            if (!AttributeHelper.TryGetAttr(unit, entry.AttrId, out var attr))
                continue;

            foreach (var link in attr.GetIncomingLinks<ModifyTarget>())
            {
                var modifier = link.Entity;
                if (modifier.IsNull || !modifier.TryGetComponent<TriggerChain>(out var chain)
                    || chain.depth <= max)
                    continue;
                // 只统计数据上实际有正贡献的修改器：无 ModifyValue 的 PureTag/Tick 实体与零/负贡献残留跳过。
                if (!modifier.TryGetComponent<ModifyValue>(out var modifyValue) || modifyValue.value <= 0f)
                    continue;
                max = chain.depth;
            }
        }

        return max;
    }

    /// <summary>
    /// 获取属性值
    /// </summary>
    private static float GetAttrValue(Entity unit, int attrId)
    {
        var attr = AttributeHelper.GetAttr(unit, attrId);
        return attr?.GetComponent<AttrValue>().finalValue ?? 0;
    }

    /// <summary>
    /// 获取控制效果对应的免疫属性 ID；不在控制表内（如纯 Pause）返回 null。
    /// 查 ControlAttrs 权威表，避免与检测系统双份维护映射。
    /// </summary>
    private static int? GetImmunityAttrId(int controlAttrId)
    {
        foreach (var entry in ControlAttrs)
        {
            if (controlAttrId == entry.AttrId)
                return entry.ImmunityAttrId;
        }

        return null;
    }
}