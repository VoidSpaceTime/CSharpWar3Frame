using Friflo.Engine.ECS;

namespace War3Frame.Helpers;

public delegate float EffectFormulaFunc(EffectFormulaContext context);

/// <summary>
/// 公式解析上下文。
/// 公式只读取 ECS 真相并返回数值，不应在这里执行 native 副作用。
/// </summary>
public struct EffectFormulaContext
{
    public Entity caster;
    public Entity ability;
    public Entity target;
    public Entity effectEntity;
    public AbilityEffectContext effectContext;
    public EffectValueSpec value;

    /// <summary>
    /// 从参数表读取浮点参数；缺省值用于让简单公式保持配置友好。
    /// </summary>
    public float GetParameter(string key, float defaultValue = 0f)
    {
        return value.parameters != null && value.parameters.TryGetValue(key, out var parameter)
            ? parameter
            : defaultValue;
    }
}

/// <summary>
/// 技能效果公式注册表。
/// 普通技能通过 formulaId 使用这里的公式，复杂技能仍可用 delegate 覆盖。
/// </summary>
public static class EffectFormulaRegistry
{
    private static readonly SortedDictionary<string, EffectFormulaFunc> _formulas = new(StringComparer.OrdinalIgnoreCase);

    static EffectFormulaRegistry()
    {
        Register(EffectFormulaIds.StatFinal, ResolveStatFinal);
        Register(EffectFormulaIds.Constant, ResolveConstant);
        Register(EffectFormulaIds.Linear, ResolveLinear);
        Register(EffectFormulaIds.OwnerAttrFinal, ResolveOwnerAttrFinal);
        Register(EffectFormulaIds.CasterAttrFinal, ResolveCasterAttrFinal);
        Register(EffectFormulaIds.TargetAttrFinal, ResolveTargetAttrFinal);
        Register(EffectFormulaIds.AbilityProjectileLifetime, ResolveAbilityProjectileLifetime);
    }

    public static void Register(string formulaId, EffectFormulaFunc formula)
    {
        if (string.IsNullOrWhiteSpace(formulaId))
            throw new ArgumentException("Formula id cannot be empty.", nameof(formulaId));

        _formulas[formulaId] = formula ?? throw new ArgumentNullException(nameof(formula));
    }

    public static bool TryResolve(string formulaId, out EffectFormulaFunc formula)
    {
        return _formulas.TryGetValue(formulaId, out formula!);
    }

    /// <summary>
    /// 解析 EffectValueSpec。未配置 value 时使用 fallback；未知 formulaId 会显式报错，避免静默结算为 0。
    /// </summary>
    public static float Resolve(Entity caster, Entity ability, Entity target, Entity effectEntity,
        AbilityEffectContext effectContext, EffectValueSpec value, Func<float> fallback)
    {
        if (!value.hasValue)
            return fallback();

        var formulaId = value.formulaId;
        if (string.IsNullOrWhiteSpace(formulaId))
        {
            if (value.hasStatId)
                formulaId = EffectFormulaIds.StatFinal;
            else if (value.hasAmount)
                formulaId = EffectFormulaIds.Constant;
            else
                return fallback();
        }

        if (!TryResolve(formulaId, out var formula))
            throw new InvalidOperationException($"Unknown effect formula id '{formulaId}'.");

        var result = formula(new EffectFormulaContext
        {
            caster = caster,
            ability = ability,
            target = target,
            effectEntity = effectEntity,
            effectContext = effectContext,
            value = value
        });
        if (!float.IsFinite(result))
            throw new InvalidOperationException($"Effect formula '{formulaId}' produced a non-finite value.");

        return result;
    }

    public static float Resolve(Entity caster, Entity ability, Entity target, Entity effectEntity,
        AbilityEffectContext effectContext, EffectValueSpec value, float fallbackValue)
    {
        return Resolve(caster, ability, target, effectEntity, effectContext, value, () => fallbackValue);
    }

    /// <summary>
    /// 解析弹道数值：仅把“公式算出非有限值”回退为 fallback；
    /// 未知公式/缺少参数等配置或执行错误继续抛出，避免静默撤掉回收条件。
    /// </summary>
    public static float ResolveFiniteFallback(Entity caster, Entity ability, Entity target, Entity effectEntity,
        EffectValueSpec value, float fallbackValue)
        => ResolveFiniteFallback(caster, ability, target, effectEntity, value, fallbackValue, out _);

    /// <summary>同 <see cref="ResolveFiniteFallback(Entity,Entity,Entity,Entity,EffectValueSpec,float)"/>，并返回是否因非有限结果回退。</summary>
    public static float ResolveFiniteFallback(Entity caster, Entity ability, Entity target, Entity effectEntity,
        EffectValueSpec value, float fallbackValue, out bool nonFinite)
    {
        nonFinite = false;
        if (!value.hasValue)
            return fallbackValue;

        var formulaId = value.formulaId;
        if (string.IsNullOrWhiteSpace(formulaId))
        {
            if (value.hasStatId)
                formulaId = EffectFormulaIds.StatFinal;
            else if (value.hasAmount)
                formulaId = EffectFormulaIds.Constant;
            else
                return fallbackValue;
        }

        if (!TryResolve(formulaId, out var formula))
            throw new InvalidOperationException($"Unknown effect formula id '{formulaId}'.");

        var effectContext = effectEntity.TryGetComponent<AbilityEffectContext>(out var context)
            ? context
            : default;
        var result = formula(new EffectFormulaContext
        {
            caster = caster,
            ability = ability,
            target = target,
            effectEntity = effectEntity,
            effectContext = effectContext,
            value = value
        });
        if (float.IsFinite(result))
            return result;
        nonFinite = true;
        return fallbackValue;
    }

    public static float Resolve(Entity caster, Entity ability, Entity target, Entity effectEntity,
        EffectValueSpec value, Func<float> fallback)
    {
        var effectContext = effectEntity.TryGetComponent<AbilityEffectContext>(out var context)
            ? context
            : default;

        return Resolve(caster, ability, target, effectEntity, effectContext, value, fallback);
    }

    public static float Resolve(Entity caster, Entity ability, Entity target, Entity effectEntity,
        EffectValueSpec value, float fallbackValue)
    {
        return Resolve(caster, ability, target, effectEntity, value, () => fallbackValue);
    }

    private static float ResolveStatFinal(EffectFormulaContext context)
    {
        if (!context.value.hasStatId)
            throw new InvalidOperationException("Formula 'stat.final' requires a statId.");

        return AbilityHelper.GetFinalValue(context.ability, context.value.statId);
    }

    private static float ResolveConstant(EffectFormulaContext context)
    {
        if (context.value.hasAmount)
            return context.value.amount;

        if (context.value.parameters != null && context.value.parameters.TryGetValue("value", out var value))
            return value;

        throw new InvalidOperationException("Formula 'constant' requires an amount or a 'value' parameter.");
    }

    private static float ResolveLinear(EffectFormulaContext context)
    {
        var baseValue = context.value.hasAmount
            ? context.value.amount
            : context.GetParameter("base");
        var scale = context.GetParameter("scale", 1f);
        var bonus = context.GetParameter("bonus");
        var statValue = context.value.hasStatId
            ? AbilityHelper.GetFinalValue(context.ability, context.value.statId)
            : 0f;

        return baseValue + statValue * scale + bonus;
    }

    private static float ResolveOwnerAttrFinal(EffectFormulaContext context)
    {
        if (context.effectEntity.TryGetComponent<ItemEffectOrigin>(out var itemOrigin))
            return ResolveUnitAttr(context, itemOrigin.user);

        return ResolveUnitAttr(context, ResolveAbilityOwner(context.ability));
    }

    private static float ResolveCasterAttrFinal(EffectFormulaContext context)
    {
        return ResolveUnitAttr(context, context.caster);
    }

    private static float ResolveTargetAttrFinal(EffectFormulaContext context)
    {
        return ResolveUnitAttr(context, context.target);
    }

    /// <summary>按技能最终施法射程与弹速计算弹道飞行时限，保证射程/弹速成长后合法目标仍能到达。</summary>
    private static float ResolveAbilityProjectileLifetime(EffectFormulaContext context)
    {
        var min = context.GetParameter("min", 1f);
        if (!float.IsFinite(min) || min < 1f)
            min = 1f;
        var max = context.GetParameter("max", 600f);
        if (!float.IsFinite(max) || max < min)
            max = MathF.Max(600f, min);
        var range = AbilityHelper.GetFinalValue(context.ability, AbilityHelper.Range);
        var speed = AbilityHelper.GetFinalValue(context.ability, AbilityHelper.ProjectileSpeed);
        // 最终射程/弹速无效（如被等级或修改器压到 0）时仍给出有限兜底时限，避免弹道永久留在飞行查询。
        if (!float.IsFinite(range) || range <= 0f || !float.IsFinite(speed) || speed <= 0f)
            return min;
        var factor = context.GetParameter("factor", 4f);
        if (!float.IsFinite(factor) || factor <= 0f)
            factor = 4f;
        var lifetime = range / speed * factor;
        return float.IsFinite(lifetime) ? Math.Clamp(lifetime, min, max) : max;
    }

    private static float ResolveUnitAttr(EffectFormulaContext context, Entity unit)
    {
        if (!context.value.hasStatId)
            throw new InvalidOperationException("Unit attribute formula requires an attrId.");
        if (unit.IsNull)
            return context.GetParameter("bonus");

        var scale = context.GetParameter("scale", 1f);
        var bonus = context.GetParameter("bonus");
        return AttributeHelper.GetFinalValue(unit, context.value.statId) * scale + bonus;
    }

    private static Entity ResolveAbilityOwner(Entity ability)
    {
        if (ability.TryGetComponent<AbilityOwner>(out var owner))
            return owner.owner;

        return default;
    }
}
