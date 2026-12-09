using System.Collections.Generic;
using Friflo.Engine.ECS;
using War3Frame.Src.Components;

namespace War3Frame.Helpers;

/// <summary>触发器条件处理委托：返回条件是否满足（禁止非确定性源）。</summary>
public delegate bool TriggerConditionHandler(TriggerContext ctx, TriggerCondition condition);

/// <summary>
/// 触发器条件注册表（同 EffectFormulaRegistry 形态）。
/// 内置 id：1=DamageGreater、2=TargetIs、3=SourceIs；自定义条件 Register 从 100 起分配。
/// 注册表内禁止使用 Random/DateTime 等非确定性源，保证锁步一致。
/// </summary>
public static class TriggerConditionRegistry
{
    private static readonly SortedDictionary<int, TriggerConditionHandler> _handlers = new();
    private static readonly SortedDictionary<int, string> _names = new();
    private static int _nextId = 100;

    static TriggerConditionRegistry()
    {
        _handlers.Add(1, DamageGreater);
        _names.Add(1, nameof(DamageGreater));
        _handlers.Add(2, TargetIs);
        _names.Add(2, nameof(TargetIs));
        _handlers.Add(3, SourceIs);
        _names.Add(3, nameof(SourceIs));
        _handlers.Add(4, HasBuff);
        _names.Add(4, nameof(HasBuff));
        _handlers.Add(5, HealthBelow);
        _names.Add(5, nameof(HealthBelow));
        _handlers.Add(6, HealthAbove);
        _names.Add(6, nameof(HealthAbove));
        _handlers.Add(7, TargetIsDead);
        _names.Add(7, nameof(TargetIsDead));
        _handlers.Add(8, TargetIsAlive);
        _names.Add(8, nameof(TargetIsAlive));
    }

    /// <summary>注册自定义条件，返回分配的条件 id。</summary>
    public static int Register(TriggerConditionHandler handler)
    {
        var id = _nextId++;
        _handlers.Add(id, handler);
        _names.Add(id, handler.Method.Name);
        return id;
    }

    /// <summary>按 id 获取条件处理（0 = 恒真，未注册返回 false）。</summary>
    public static bool TryGet(int id, out TriggerConditionHandler handler)
    {
        return _handlers.TryGetValue(id, out handler);
    }

    /// <summary>按 id 获取条件名（调试/日志可观测性；未注册返回 #id）。</summary>
    public static string GetName(int id)
    {
        return _names.TryGetValue(id, out var name) ? name : $"#{id}";
    }

    /// <summary>内置：事件为伤害事件且 finalDamage 大于阈值。</summary>
    private static bool DamageGreater(TriggerContext ctx, TriggerCondition c)
    {
        return ctx.EventEntity.TryGetComponent<DamageEvent>(out var evt)
               && evt.finalDamage > GetF(c.paramF, 0);
    }

    /// <summary>内置：事件目标等于指定单位。</summary>
    private static bool TargetIs(TriggerContext ctx, TriggerCondition c)
    {
        return GetE(c.paramE, 0) == GetEventTarget(ctx);
    }

    /// <summary>内置：事件来源等于指定单位。</summary>
    private static bool SourceIs(TriggerContext ctx, TriggerCondition c)
    {
        return GetE(c.paramE, 0) == GetEventSource(ctx);
    }

    /// <summary>内置：事件目标身上存在指定 buffId。</summary>
    private static bool HasBuff(TriggerContext ctx, TriggerCondition c)
    {
        var buffId = GetS(c.paramS, 0);
        var target = GetEventTarget(ctx);
        return !string.IsNullOrEmpty(buffId) && !target.IsNull && BuffHelper.HasBuff(target, buffId);
    }

    /// <summary>内置：事件目标生命百分比低于阈值（0..1）。</summary>
    private static bool HealthBelow(TriggerContext ctx, TriggerCondition c)
    {
        return TryGetHealthPercent(GetEventTarget(ctx), out var percent) && percent < GetF(c.paramF, 0);
    }

    /// <summary>内置：事件目标生命百分比高于阈值（0..1）。</summary>
    private static bool HealthAbove(TriggerContext ctx, TriggerCondition c)
    {
        return TryGetHealthPercent(GetEventTarget(ctx), out var percent) && percent > GetF(c.paramF, 0);
    }

    /// <summary>内置：事件目标已死亡。</summary>
    private static bool TargetIsDead(TriggerContext ctx, TriggerCondition c)
    {
        _ = c;
        return UnitHelper.IsDead(GetEventTarget(ctx));
    }

    /// <summary>内置：事件目标存活。</summary>
    private static bool TargetIsAlive(TriggerContext ctx, TriggerCondition c)
    {
        _ = c;
        var target = GetEventTarget(ctx);
        return !target.IsNull && UnitHelper.IsAlive(target);
    }

    private static bool TryGetHealthPercent(Entity unit, out float percent)
    {
        percent = 0f;
        if (unit.IsNull || !AttributeHelper.TryGetAttr(unit, AttributeHelper.Health, out var attr)
            || !attr.TryGetComponent<AttrValue>(out var value) || value.finalValue <= 0f)
            return false;

        percent = value.current / value.finalValue;
        return true;
    }

    /// <summary>从事件实体提取目标单位（按事件类型读取对应组件字段）。</summary>
    internal static Entity GetEventTarget(TriggerContext ctx)
    {
        return ctx.EventEntity.GetComponent<TriggerEventMarker>().target;
    }

    /// <summary>从事件实体提取来源单位（控制事件无来源，返回 default）。</summary>
    internal static Entity GetEventSource(TriggerContext ctx)
    {
        return ctx.EventEntity.GetComponent<TriggerEventMarker>().source;
    }

    private static float GetF(float[]? arr, int idx) => arr != null && idx < arr.Length ? arr[idx] : 0f;
    private static Entity GetE(Entity[]? arr, int idx) => arr != null && idx < arr.Length ? arr[idx] : default;
    private static string GetS(string[]? arr, int idx) => arr != null && idx < arr.Length ? arr[idx] ?? string.Empty : string.Empty;
}