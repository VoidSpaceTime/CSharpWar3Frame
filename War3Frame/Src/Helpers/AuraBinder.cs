using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Src.Components;

namespace War3Frame.Helpers;

/// <summary>
/// 光环领域绑定器：把"发射器 + 范围 + 过滤 + 载荷"落到成员关系与 Buff 上。
/// 单位光环与地面区域共用这一份语义：
/// - 成员关系记在独立链实体上，一个单位可同时属于多个发射器；
/// - 每次刷新重新解析数值与时长，施法者升级/属性变化下一轮即生效；
/// - duration &gt; 0 时离开后按剩余时间到期，&lt;= 0 时离开即移除（先确认没有其他同 buffId 发射器覆盖）。
/// </summary>
public static class AuraBinder
{
    /// <summary>刷新一次发射器：新增/刷新范围内成员，清理离开的成员。</summary>
    public static void Update(Entity emitter)
    {
        GameContext.RequireSync();
        if (emitter.IsNull
            || !emitter.TryGetComponent<AuraShape>(out var shape)
            || !emitter.TryGetComponent<AuraFilter>(out var filter)
            || !emitter.TryGetComponent<AuraPayload>(out var payload))
            return;

        if (!TryGetCenter(emitter, out var center))
        {
            ClearMembers(emitter, payload);
            return;
        }

        var store = emitter.Store;
        var candidates = CollectCandidates(emitter, center, shape.radius, filter);
        var inRange = new HashSet<int>();

        var members = new Dictionary<int, (Entity Unit, Entity Link)>();
        foreach (var link in emitter.GetIncomingLinks<AuraMemberLink>())
        {
            var linkEntity = link.Entity;
            if (linkEntity.IsNull || !linkEntity.TryGetComponent<AuraMemberLink>(out var data))
                continue;

            if (data.unit.IsNull)
            {
                linkEntity.DeleteEntity();
                continue;
            }

            members[data.unit.Id] = (data.unit, linkEntity);
        }

        foreach (var unit in candidates)
        {
            if (unit.IsNull || UnitHelper.IsDead(unit) || !unit.HasComponent<UnitLifeState>())
                continue;

            inRange.Add(unit.Id);
            if (!members.ContainsKey(unit.Id))
            {
                store.CreateEntity(new AuraMemberLink { emitter = emitter, unit = unit });
                EmitEntered(emitter, unit);
            }

            ApplyOrRefresh(store, emitter, unit, payload);
        }

        foreach (var (unitId, member) in members)
        {
            if (inRange.Contains(unitId))
                continue;

            if (!member.Link.IsNull)
                member.Link.DeleteEntity();

            if (!member.Unit.IsNull)
            {
                EmitExited(emitter, member.Unit);
                RemoveIfUncovered(store, emitter, member.Unit, payload);
            }
        }
    }

    /// <summary>
    /// 发射器移除前调用：断开全部成员，并按 duration 语义回收或保留 Buff。
    /// chainDepth 用于外部触发（如区域反应）引起的移除，使离场与 Buff 移除事件继承该链深。
    /// </summary>
    public static void Release(Entity emitter, int chainDepth = -1)
    {
        GameContext.RequireSync();
        if (emitter.IsNull || !emitter.TryGetComponent<AuraPayload>(out var payload))
            return;

        ClearMembers(emitter, payload, chainDepth);
    }

    private static void ClearMembers(Entity emitter, in AuraPayload payload, int chainDepth = -1)
    {
        var effectiveDepth = ResolveDepth(emitter, chainDepth);
        var links = new List<Entity>();
        foreach (var link in emitter.GetIncomingLinks<AuraMemberLink>())
            links.Add(link.Entity);

        foreach (var linkEntity in links)
        {
            if (linkEntity.IsNull)
                continue;

            var unit = linkEntity.TryGetComponent<AuraMemberLink>(out var data) ? data.unit : default;
            linkEntity.DeleteEntity();

            if (!unit.IsNull)
            {
                EmitExited(emitter, unit, effectiveDepth);
                RemoveIfUncovered(emitter.Store, emitter, unit, payload, effectiveDepth);
            }
        }
    }

    /// <summary>合并显式链深与发射器自身链深；显式值为负时只取发射器链深。</summary>
    private static int ResolveDepth(Entity emitter, int chainDepth)
    {
        var emitterDepth = TriggerChainRules.DepthOf(emitter);
        return chainDepth < 0 ? emitterDepth : Math.Max(chainDepth, emitterDepth);
    }

    private static bool TryGetCenter(Entity emitter, out Position center)
    {
        center = default;
        if (emitter.TryGetComponent<AuraAnchor>(out var anchor) && anchor.followOwner)
        {
            if (anchor.owner.IsNull || !anchor.owner.TryGetComponent<Position>(out var ownerPosition))
                return false;

            center = ownerPosition;
            return true;
        }

        if (!emitter.TryGetComponent<Position>(out var ownPosition))
            return false;

        center = ownPosition;
        return true;
    }

    private static List<Entity> CollectCandidates(Entity emitter, in Position center, float radius, in AuraFilter filter)
    {
        // 关系 owner 与几何中心解耦：地面区域不跟随 owner，但仍用施法者判定阵营关系。
        var owner = emitter.TryGetComponent<AuraAnchor>(out var anchor) ? anchor.owner : default;

        if (!filter.useRelationFlags)
            return GroupHelper.FindInCircle(owner, center.x, center.y, radius, filter.filter, filter.customFilterId);

        var result = new List<Entity>();
        var radiusSq = radius * radius;
        var centerX = center.x;
        var centerY = center.y;
        var relationFilter = filter;
        emitter.Store.Query<Position>().ForEachEntity((ref Position position, Entity unit) =>
        {
            if (unit == emitter || !unit.HasComponent<UnitLifeState>())
                return;

            var dx = position.x - centerX;
            var dy = position.y - centerY;
            if (dx * dx + dy * dy > radiusSq)
                return;

            if (!PassesRelationFilter(owner, unit, relationFilter))
                return;

            result.Add(unit);
        });

        return result;
    }

    private static bool PassesRelationFilter(Entity owner, Entity unit, in AuraFilter filter)
    {
        if (UnitHelper.IsDead(unit))
            return false;

        if (owner.IsNull)
            return filter.affectEnemies;

        if (unit == owner)
            return filter.affectSelf;

        if (!UnitHelper.TryGetRelation(owner, unit, out var relation))
            return false;

        return relation switch
        {
            PlayerTeamState.Allie => filter.affectAllies,
            PlayerTeamState.Enemy => filter.affectEnemies,
            _ => false
        };
    }

    private static void ApplyOrRefresh(EntityStore store, Entity emitter, Entity unit, in AuraPayload payload)
    {
        var value = ResolveFloat(payload.value, payload.fallbackValue, emitter, unit, payload);
        var duration = ResolveFloat(payload.duration, payload.fallbackDuration, emitter, unit, payload);
        // 非正时长在覆盖期按永久处理；离开时重新解析时长以决定是否回收。
        var runtimeDuration = duration <= 0f ? -1f : duration;
        var source = payload.caster.IsNull ? emitter : payload.caster;
        var chainDepth = TriggerChainRules.DepthOf(emitter);

        var buff = BuffHelper.ApplyBuff(store, unit, source, new BuffSpec(
            buffId: payload.buffId,
            icon: null,
            attrTypeId: payload.attrTypeId,
            modifyType: payload.modifyType,
            value: value,
            duration: runtimeDuration,
            maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration,
            tickInterval: 0f,
            tickActionId: null,
            tags: BuffTag.None), chainDepth);

        // 通用永久 Buff 不刷新时长；Aura 公式从正值切为非正值时仍须更新既有实例。
        if (runtimeDuration < 0f && !buff.IsNull && buff.TryGetComponent<Duration>(out var applied) && applied.remaining >= 0f)
            BuffHelper.RefreshBuffLifetime(buff, runtimeDuration);
    }

    private static float ResolveFloat(EffectValueSpec spec, float fallback, Entity emitter, Entity unit, in AuraPayload payload)
    {
        if (!spec.hasValue)
            return fallback;

        return EffectFormulaRegistry.Resolve(
            payload.caster, payload.ability, unit, emitter, spec, fallback);
    }

    private static void RemoveIfUncovered(EntityStore store, Entity emitter, Entity unit, in AuraPayload payload, int chainDepth = -1)
    {
        var buff = BuffHelper.FindBuffOnAttr(unit, payload.buffId, payload.attrTypeId);
        if (buff.IsNull)
            return;

        if (HasOtherCoverage(store, emitter, unit, payload.buffId, payload.attrTypeId))
            return;

        var duration = ResolveFloat(payload.duration, payload.fallbackDuration, emitter, unit, payload);
        if (duration > 0f)
        {
            // 保留的限时 Buff 继承本次移除链深，使后续自然到期事件不超过 MaxDepth。
            BuffHelper.ApplyChainDepth(buff, ResolveDepth(emitter, chainDepth));
            // 已限时的实例保留剩余时间；若公式在离开时才转正，为原永久实例启动倒计时。
            if (buff.TryGetComponent<Duration>(out var active) && active.remaining < 0f)
                BuffHelper.RefreshBuffLifetime(buff, duration);
            return;
        }

        if (buff.TryGetComponent<ModifyTarget>(out var target) && !target.target.IsNull)
            target.target.AddTag<AttrDirty>();

        BuffHelper.EmitRemoved(buff, BuffRemoveReason.Removed, unit, ResolveDepth(emitter, chainDepth));
        buff.DeleteEntity();
    }

    /// <summary>判断同一单位、Buff 名和目标属性是否仍被另一个发射器覆盖。</summary>
    private static bool HasOtherCoverage(EntityStore store, Entity emitter, Entity unit, string buffId, int attrTypeId)
    {
        foreach (var other in store.Query<AuraPayload>().Entities)
        {
            if (other == emitter)
                continue;

            if (!other.TryGetComponent<AuraPayload>(out var otherPayload)
                || otherPayload.buffId != buffId || otherPayload.attrTypeId != attrTypeId)
                continue;

            foreach (var link in other.GetIncomingLinks<AuraMemberLink>())
            {
                if (link.Entity.TryGetComponent<AuraMemberLink>(out var member) && member.unit == unit)
                    return true;
            }
        }

        return false;
    }

    private static void EmitEntered(Entity emitter, Entity unit)
    {
        if (!ShouldEmitMembership(emitter))
            return;

        emitter.Store.CreateEntity(
            new AuraEnteredEvent { aura = emitter, unit = unit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<AuraEnteredEvent>(),
                source = ResolveOwner(emitter),
                target = unit,
                chainDepth = TriggerChainRules.DepthOf(emitter)
            });
    }

    private static void EmitExited(Entity emitter, Entity unit, int chainDepth = -1)
    {
        if (!ShouldEmitMembership(emitter))
            return;

        emitter.Store.CreateEntity(
            new AuraExitedEvent { aura = emitter, unit = unit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<AuraExitedEvent>(),
                source = ResolveOwner(emitter),
                target = unit,
                chainDepth = ResolveDepth(emitter, chainDepth)
            });
    }

    private static bool ShouldEmitMembership(Entity emitter)
    {
        return emitter.TryGetComponent<AuraPolicy>(out var policy) && policy.emitMembershipEvents;
    }

    /// <summary>事件来源：取发射器锚点的关系 owner；无锚点时为 default。</summary>
    private static Entity ResolveOwner(Entity emitter)
    {
        return emitter.TryGetComponent<AuraAnchor>(out var anchor)
            ? anchor.owner
            : default;
    }
}
