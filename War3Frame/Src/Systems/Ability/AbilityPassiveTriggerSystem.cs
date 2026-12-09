using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Src.Components;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>
/// 被动技能触发系统：把伤害事实转换为拥有者的 OnOwnerDamaged / OnOwnerDealDamage 行为。
/// 只创建效果实体，结算仍由既有效果管线完成。
/// </summary>
[SystemRegister(SystemKind.Interval, 130)]
public class AbilityPassiveTriggerSystem : QuerySystem<DamageEvent>
{
    private readonly List<(Entity Source, Entity Target)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref DamageEvent damage, Entity entity) =>
        {
            _pending.Add((damage.source, damage.target));
        });

        foreach (var (source, target) in _pending)
        {
            if (!target.IsNull)
                Trigger(target, source, AbilityBehaviorTrigger.OnOwnerDamaged);

            if (!source.IsNull)
                Trigger(source, target, AbilityBehaviorTrigger.OnOwnerDealDamage);
        }
    }

    /// <summary>对拥有者的全部技能触发指定被动行为；死亡拥有者不再触发。</summary>
    private static void Trigger(Entity owner, Entity targetUnit, AbilityBehaviorTrigger trigger)
    {
        if (owner.IsNull || UnitHelper.IsDead(owner))
            return;

        foreach (var link in owner.GetIncomingLinks<AbilityOwner>())
        {
            var ability = link.Entity;
            if (ability.IsNull || !ability.HasComponent<AbilitySpecData>())
                continue;

            AbilityEffectHelper.TriggerBehaviorEffect(owner, ability, trigger, targetUnit);
        }
    }
}
