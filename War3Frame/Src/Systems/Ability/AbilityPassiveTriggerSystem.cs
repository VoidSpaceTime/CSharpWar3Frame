using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Src.Components;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>技能被动行为的共享触发入口。</summary>
internal static class AbilityPassiveTriggers
{
    /// <summary>对拥有者的全部技能触发指定被动行为；死亡拥有者不再触发。</summary>
    public static void Trigger(Entity owner, Entity targetUnit, AbilityBehaviorTrigger trigger, int chainDepth = 0)
    {
        if (owner.IsNull || UnitHelper.IsDead(owner))
            return;

        TriggerBehaviors(owner, targetUnit, trigger, chainDepth);
    }

    /// <summary>死亡事实专用入口：允许死者触发 OnDeath；其它被动仍受死亡 owner 门禁限制。</summary>
    public static void TriggerOnDeath(Entity owner, Entity targetUnit, int chainDepth = 0)
    {
        if (owner.IsNull)
            return;

        TriggerBehaviors(owner, targetUnit, AbilityBehaviorTrigger.OnDeath, chainDepth);
    }

    /// <summary>遍历拥有者技能并把指定被动行为展开为效果实体。</summary>
    private static void TriggerBehaviors(Entity owner, Entity targetUnit, AbilityBehaviorTrigger trigger, int chainDepth)
    {
        foreach (var link in owner.GetIncomingLinks<AbilityOwner>())
        {
            var ability = link.Entity;
            if (ability.IsNull || !ability.HasComponent<AbilitySpecData>())
                continue;

            AbilityEffectHelper.TriggerBehaviorEffect(owner, ability, trigger, targetUnit, chainDepth: chainDepth);
        }
    }

    /// <summary>读取事件标记中的链深；无标记视为 0。</summary>
    public static int DepthOf(Entity eventEntity)
    {
        return eventEntity.TryGetComponent<TriggerEventMarker>(out var marker) ? marker.chainDepth : 0;
    }
}

/// <summary>伤害事实驱动的被动：OnOwnerDamaged / OnOwnerDealDamage / OnHit。</summary>
[SystemRegister(SystemKind.Interval, 130)]
[EventListenerSystem]
public class AbilityPassiveTriggerSystem : QuerySystem<DamageEvent>
{
    private readonly List<(Entity Source, Entity Target, DamageSrc SourceKind, int Depth)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref DamageEvent damage, Entity entity) =>
        {
            _pending.Add((damage.source, damage.target, damage.damage.damageSrc,
                AbilityPassiveTriggers.DepthOf(entity)));
        });

        foreach (var (source, target, sourceKind, depth) in _pending)
        {
            if (depth > TriggerChainRules.MaxDepth)
                continue;

            if (!target.IsNull)
                AbilityPassiveTriggers.Trigger(target, source, AbilityBehaviorTrigger.OnOwnerDamaged, depth + 1);

            if (!source.IsNull)
            {
                AbilityPassiveTriggers.Trigger(source, target, AbilityBehaviorTrigger.OnOwnerDealDamage, depth + 1);
                if (sourceKind is DamageSrc.Melee or DamageSrc.Ranged)
                    AbilityPassiveTriggers.Trigger(source, target, AbilityBehaviorTrigger.OnHit, depth + 1);
            }
        }
    }
}

/// <summary>死亡事实驱动的被动：拥有者死亡时触发 OnDeath，目标为击杀者（可能为空）。</summary>
[SystemRegister(SystemKind.Interval, 130)]
[EventListenerSystem]
public class AbilityPassiveDeathSystem : QuerySystem<UnitDiedEvent>
{
    private readonly List<(Entity Unit, Entity Source, int Depth)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref UnitDiedEvent died, Entity entity) =>
        {
            _pending.Add((died.unit, died.source, AbilityPassiveTriggers.DepthOf(entity)));
        });

        foreach (var (unit, source, depth) in _pending)
        {
            if (unit.IsNull || depth > TriggerChainRules.MaxDepth)
                continue;

            AbilityPassiveTriggers.TriggerOnDeath(unit, source, depth + 1);
        }
    }
}

/// <summary>周期被动：按技能上的 AbilityPeriodicState 间隔触发 Periodic 行为。</summary>
[SystemRegister(SystemKind.Interval, 130)]
public class AbilityPeriodicTriggerSystem : QuerySystem<AbilityPeriodicState, AbilityOwner, AbilitySpecData>
{
    private readonly List<(Entity Owner, Entity Ability)> _due = new();

    protected override void OnUpdate()
    {
        _due.Clear();
        Query.ForEachEntity((ref AbilityPeriodicState state, ref AbilityOwner ownerLink, ref AbilitySpecData spec, Entity ability) =>
        {
            var owner = ownerLink.owner;
            if (owner.IsNull || UnitHelper.IsDead(owner) || state.interval <= 0f)
                return;

            state.remaining -= Tick.deltaTime;
            var fired = false;
            var guard = 0;
            while (state.remaining <= 0f && guard++ < 8)
            {
                state.remaining += state.interval;
                fired = true;
            }

            if (fired)
                _due.Add((owner, ability));
        });

        foreach (var (owner, ability) in _due)
        {
            if (!owner.IsNull && !ability.IsNull)
                AbilityEffectHelper.TriggerBehaviorEffect(owner, ability, AbilityBehaviorTrigger.Periodic, owner);
        }
    }
}