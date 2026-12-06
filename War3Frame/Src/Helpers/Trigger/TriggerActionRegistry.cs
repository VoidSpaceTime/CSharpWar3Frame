using System.Collections.Generic;
using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Src.Components;

namespace War3Frame.Helpers;

/// <summary>触发器动作处理委托：只允许生成已有 Request，禁止调用 War3 原生 API。</summary>
public delegate void TriggerActionHandler(TriggerContext ctx, TriggerAction action);

/// <summary>
/// 触发器动作注册表（同 EffectFormulaRegistry 形态）。
/// 内置 id：1=Damage、2=Heal、3=BuffApply；自定义动作 Register 从 100 起分配。
/// 动作只创建/附加 Request 组件，由现有 Resolve 系统消费；禁止 War3 原生调用。
/// </summary>
public static class TriggerActionRegistry
{
    private static readonly SortedDictionary<int, TriggerActionHandler> _handlers = new();
    private static readonly SortedDictionary<int, string> _names = new();
    private static int _nextId = 100;

    static TriggerActionRegistry()
    {
        _handlers.Add(1, Damage);
        _names.Add(1, nameof(Damage));
        _handlers.Add(2, Heal);
        _names.Add(2, nameof(Heal));
        _handlers.Add(3, BuffApply);
        _names.Add(3, nameof(BuffApply));
        _handlers.Add(4, Move);
        _names.Add(4, nameof(Move));
        _handlers.Add(5, Cast);
        _names.Add(5, nameof(Cast));
    }

    /// <summary>注册自定义动作，返回分配的动作 id。</summary>
    public static int Register(TriggerActionHandler handler)
    {
        var id = _nextId++;
        _handlers.Add(id, handler);
        _names.Add(id, handler.Method.Name);
        return id;
    }

    /// <summary>按 id 获取动作处理。</summary>
    public static bool TryGet(int id, out TriggerActionHandler handler)
    {
        return _handlers.TryGetValue(id, out handler);
    }

    /// <summary>按 id 获取动作名（调试/日志可观测性；未注册返回 #id）。</summary>
    public static string GetName(int id)
    {
        return _names.TryGetValue(id, out var name) ? name : $"#{id}";
    }

    /// <summary>内置：追加伤害（paramF[0]=amount），创建 DamageRequest 独立实体。</summary>
    private static void Damage(TriggerContext ctx, TriggerAction a)
    {
        var source = TriggerConditionRegistry.GetEventSource(ctx);
        var target = TriggerConditionRegistry.GetEventTarget(ctx);
        if (target.IsNull)
            return;

        ctx.Store.CreateEntity(new DamageRequest
        {
            source = source,
            target = target,
            damage = new DamageBase
            {
                damage = GetF(a.paramF, 0),
                damageType = DamageType.Magical,
                damageSrc = DamageSrc.Skill,
                source = source,
                target = target,
            }
        }, new TriggerChain { depth = NextDepth(ctx) });
    }

    /// <summary>内置：治疗（paramF[0]=amount），创建 HealRequest 独立实体。</summary>
    private static void Heal(TriggerContext ctx, TriggerAction a)
    {
        var source = TriggerConditionRegistry.GetEventSource(ctx);
        var target = TriggerConditionRegistry.GetEventTarget(ctx);
        if (target.IsNull)
            return;

        ctx.Store.CreateEntity(new HealRequest
        {
            source = source,
            target = target,
            amount = GetF(a.paramF, 0)
        }, new TriggerChain { depth = NextDepth(ctx) });
    }

    /// <summary>
    /// 内置：施加 Buff（paramS[0]=buffId、paramF[0]=attrTypeId、paramF[1]=modifyType、
    /// paramF[2]=value、paramF[3]=duration），创建 BuffApplyRequest 独立实体。
    /// </summary>
    private static void BuffApply(TriggerContext ctx, TriggerAction a)
    {
        var source = TriggerConditionRegistry.GetEventSource(ctx);
        var target = TriggerConditionRegistry.GetEventTarget(ctx);
        if (target.IsNull || string.IsNullOrEmpty(GetS(a.paramS, 0)))
            return;

        ctx.Store.CreateEntity(new BuffApplyRequest
        {
            source = source,
            target = target,
            buffId = GetS(a.paramS, 0),
            attrTypeId = (int)GetF(a.paramF, 0),
            modifyType = (ModifyType)(int)GetF(a.paramF, 1),
            value = GetF(a.paramF, 2),
            duration = GetF(a.paramF, 3),
            refreshBehavior = default
        }, new TriggerChain { depth = NextDepth(ctx) });
    }

    /// <summary>
    /// 内置：让事件主体移动到指定点（paramF[0]=x、paramF[1]=y、paramF[2]=到达半径）。
    /// 只写 MoveCommand，原生命令由 Move/Native 层执行。
    /// </summary>
    private static void Move(TriggerContext ctx, TriggerAction a)
    {
        var mover = TriggerConditionRegistry.GetEventTarget(ctx);
        if (mover.IsNull)
            return;

        mover.AddComponent(new MoveCommand
        {
            targetX = GetF(a.paramF, 0),
            targetY = GetF(a.paramF, 1),
            arrivalDistance = GetF(a.paramF, 2),
            reason = MoveReason.PlayerCommand,
            orderType = MoveOrderType.Move,
            commandToken = War3Frame.Src.Systems.Unit.MoveSystem.NextCommandToken(),
            issued = false
        });
    }

    /// <summary>
    /// 内置：事件发起者施法（paramE[0]=技能实体，paramE[1]=目标单位可选；
    /// paramF[0]=目标 x、paramF[1]=目标 y）。只写 CastRequest，由施法系统消费。
    /// </summary>
    private static void Cast(TriggerContext ctx, TriggerAction a)
    {
        var caster = TriggerConditionRegistry.GetEventSource(ctx);
        var ability = GetE(a.paramE, 0);
        if (caster.IsNull || ability.IsNull)
            return;

        caster.AddComponent(new CastRequest
        {
            ability = ability,
            targetUnit = GetE(a.paramE, 1),
            targetX = GetF(a.paramF, 0),
            targetY = GetF(a.paramF, 1)
        });
    }

    /// <summary>下一跳链深 = 当前事件链深 + 1，供动作创建的请求实体携带。</summary>
    private static int NextDepth(TriggerContext ctx)
    {
        return ctx.EventEntity.GetComponent<TriggerEventMarker>().chainDepth + 1;
    }

    private static float GetF(float[]? arr, int idx) => arr != null && idx < arr.Length ? arr[idx] : 0f;
    private static string GetS(string[]? arr, int idx) => arr != null && idx < arr.Length ? arr[idx] ?? string.Empty : string.Empty;
    private static Entity GetE(Entity[]? arr, int idx) => arr != null && idx < arr.Length ? arr[idx] : default;
}