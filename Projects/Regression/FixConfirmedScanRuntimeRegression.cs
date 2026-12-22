using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Src.Systems;
using War3Frame.Systems;
using War3Frame.Systems.Time;

namespace War3Frame.Regression;

/// <summary>fix-confirmed-scan-defects 批次 A 的运行时回归：Aura 关系/时长、KillUnit 亡语、事件跨 tick 与 Mana 夹紧。</summary>
internal static class FixConfirmedScanRuntimeRegression
{
    private const string Group = "correctness";

    /// <summary>注册批次 A 的运行时回归场景。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new(Group, "GROUND-enemy-alive-uses-caster-owner", GroundAreaEnemyAliveUsesCasterOwner));
        tests.Add(new(Group, "AURA-zero-duration-sustained-in-range", AuraZeroDurationSustainedInRange));
        tests.Add(new(Group, "AURA-duration-switch-refreshes-existing-buff", AuraDurationSwitch));
        tests.Add(new(Group, "AURA-exit-keeps-same-name-other-attribute", AuraKeepsOtherAttribute));
        tests.Add(new(Group, "ABILITY-killunit-triggers-ondeath-only", KillUnitTriggersOnDeathOnly));
        tests.Add(new(Group, "TRIGGER-processed-cross-tick-delivery", TriggerProcessedCrossTickDelivery));
        tests.Add(new(Group, "TRIGGER-cleanup-without-trigger-system", CleanupWithoutTrigger));
        tests.Add(new(Group, "MANA-negative-final-and-regen-clamp", ManaNegativeClamp));
    }

    /// <summary>GROUND：地面区域保持自身 Position 为中心，但用施法者做 EnemyAlive 关系筛选与成员事件 source。</summary>
    private static void GroundAreaEnemyAliveUsesCasterOwner()
    {
        var store = new EntityStore();
        var casterPlayer = Player(store, 0);
        var enemyPlayer = Player(store, 1);
        PlayerNative[] players = [casterPlayer, enemyPlayer];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(casterPlayer, enemyPlayer, false);
        var caster = Owned(store, casterPlayer, 0);
        var enemy = Owned(store, enemyPlayer, 300);
        var ally = Owned(store, casterPlayer, 300);

        var effect = store.CreateEntity(
            new GroundAreaCreateData
            {
                radius = 100f,
                duration = 5f,
                buff = new AuraPayload
                {
                    buffId = "ground:fix-enemy",
                    attrTypeId = AttributeHelper.Health,
                    modifyType = ModifyType.Flat,
                    value = EffectValueSpec.Constant(7f),
                    duration = EffectValueSpec.Constant(0f)
                }
            },
            new EffectSource { caster = caster },
            new EffectTargetInfo { targetX = 300f, targetY = 0f });
        effect.AddTag<EffectPendingTag>();

        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Add(new GroundAreaCreateSystem());
        root.Add(new GroundAreaBuffSystem());
        root.Update(new UpdateTick(.05f, .05f));

        var area = default(Entity);
        store.Query<GroundAreaData>().ForEachEntity((ref GroundAreaData _, Entity entity) => area = entity);
        Check.That(!area.IsNull, "ground area is created");
        Check.That(area.TryGetComponent<AuraAnchor>(out var anchor) && anchor.owner == caster && !anchor.followOwner,
            "ground area uses the caster as relation owner without following it");
        Check.Near(area.GetComponent<Position>().x, 300, "ground area center stays at the target point");
        Check.That(MemberCount(area) == 1, "an enemy inside the area becomes a member");
        Check.That(!BuffHelper.FindBuffByIdOnUnit(enemy, "ground:fix-enemy").IsNull,
            "the enemy receives the area buff");
        Check.That(BuffHelper.FindBuffByIdOnUnit(ally, "ground:fix-enemy").IsNull,
            "an ally does not receive the enemy-only area buff");

        var policy = area.GetComponent<AuraPolicy>();
        policy.emitMembershipEvents = true;
        area.AddComponent(policy);
        enemy.AddComponent(new Position(1000, 0, 0));
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(store.Query<AuraExitedEvent>().Count == 1, "leaving the area emits an exit event");
        var exitSource = default(Entity);
        store.Query<AuraExitedEvent>().ForEachEntity((ref AuraExitedEvent _, Entity entity) =>
            exitSource = entity.GetComponent<TriggerEventMarker>().source);
        Check.That(exitSource == caster, "ground area membership event source is the caster");
    }

    /// <summary>AURA：duration&lt;=0 在范围内按永久运行时处理，离开后删除，普通有时长 Buff 不受影响。</summary>
    private static void AuraZeroDurationSustainedInRange()
    {
        var store = new EntityStore();
        var unit = store.CreateEntity(new Position(10, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var other = store.CreateEntity(new Position(1000, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var emitter = AuraEmitter(store, 0, 0, 100, "aura:zero", 5f, duration: 0f);

        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Add(new DurationSystem());
        root.Add(new BuffDurationSystem());
        root.Add(new BuffExpireSystem());
        root.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);

        var buff = BuffHelper.FindBuffByIdOnUnit(unit, "aura:zero");
        Check.That(!buff.IsNull, "zero-duration aura applies its buff");
        Check.Near(buff.GetComponent<Duration>().remaining, -1, "zero-duration aura is normalized to permanent runtime");
        for (var i = 0; i < 4; i++) root.Update(new UpdateTick(.1f, .1f + i * .1f));
        Check.That(CountBuffs(store, "aura:zero") == 1 && MemberCount(emitter) == 1,
            $"zero-duration aura buff survives lifecycle systems while the target stays in range (buffs={CountBuffs(store, "aura:zero")}, members={MemberCount(emitter)})");

        unit.AddComponent(new Position(1000, 0, 0));
        root.Update(new UpdateTick(.05f, 1f));
        AuraBinder.Update(emitter);
        Check.That(MemberCount(emitter) == 0 && CountBuffs(store, "aura:zero") == 0,
            "leaving removes the zero-duration aura buff");

        other.AddComponent(new Position(10, 0, 0));
        root.Update(new UpdateTick(.05f, 1.05f));
        var negativeEmitter = AuraEmitter(store, 0, 0, 100, "aura:negative", 7f, duration: -4f);
        AuraBinder.Update(negativeEmitter);
        var negativeBuff = BuffHelper.FindBuffByIdOnUnit(other, "aura:negative");
        Check.That(!negativeBuff.IsNull, "negative-duration aura applies its buff");
        Check.Near(negativeBuff.GetComponent<Duration>().remaining, -1,
            "negative-duration aura is normalized to permanent runtime");

        var timedBuff = BuffHelper.AddTimedBuff(store, other, other, "ordinary:timed",
            AttributeHelper.Health, ModifyType.Flat, 2f, 5f);
        root.Update(new UpdateTick(.1f, 1.15f));
        Check.Near(timedBuff.GetComponent<Duration>().remaining, 4.9, "ordinary timed buffs keep their own duration", .01);
    }

    /// <summary>Aura 刷新和离开时均能按公式结果跨越时长零界。</summary>
    private static void AuraDurationSwitch()
    {
        var store = new EntityStore();
        var unit = Caster(store, 10);
        var emitter = AuraEmitter(store, 0, 0, 100, "aura:switch", 5f, duration: 2f);
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());
        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);
        var buff = BuffHelper.FindBuffByIdOnUnit(unit, "aura:switch");
        Check.Near(buff.GetComponent<Duration>().remaining, 2f, "initial aura is timed");

        emitter.GetComponent<AuraPayload>().duration = EffectValueSpec.Constant(0f);
        AuraBinder.Update(emitter);
        Check.Near(buff.GetComponent<Duration>().remaining, -1f, "an existing timed aura can become permanent");

        emitter.GetComponent<AuraPayload>().duration = EffectValueSpec.Constant(3f);
        AuraBinder.Update(emitter);
        Check.Near(buff.GetComponent<Duration>().remaining, 3f, "a permanent aura can become timed again");

        emitter.GetComponent<AuraPayload>().duration = EffectValueSpec.Constant(0f);
        AuraBinder.Update(emitter);
        emitter.GetComponent<AuraPayload>().duration = EffectValueSpec.Constant(2f);
        unit.AddComponent(new Position(200, 0, 0));
        grid.Update(new UpdateTick(.05f, .1f));
        AuraBinder.Update(emitter);
        Check.Near(buff.GetComponent<Duration>().remaining, 2f, "becoming timed on exit starts a finite countdown");

        unit.AddComponent(new Position(10, 0, 0));
        grid.Update(new UpdateTick(.05f, .15f));
        AuraBinder.Update(emitter);
        emitter.GetComponent<AuraPayload>().duration = EffectValueSpec.Constant(0f);
        unit.AddComponent(new Position(200, 0, 0));
        grid.Update(new UpdateTick(.05f, .2f));
        AuraBinder.Update(emitter);
        Check.That(buff.IsNull, "becoming non-positive on exit removes the matching timed instance");
    }

    /// <summary>不同属性上的同名 Buff 独立存活，不能互相挡住覆盖回收。</summary>
    private static void AuraKeepsOtherAttribute()
    {
        var store = new EntityStore();
        var unit = Caster(store, 10);
        const string buffId = "aura:same-name";
        var timed = BuffHelper.AddTimedBuff(store, unit, unit, buffId, AttributeHelper.Mana, ModifyType.Flat, 4f, 5f);
        var emitter = AuraEmitter(store, 0, 0, 100, buffId, 5f, duration: 0f);
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());
        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);
        var auraBuff = BuffHelper.FindBuffOnAttr(unit, buffId, emitter.GetComponent<AuraPayload>().attrTypeId);
        Check.That(!auraBuff.IsNull && auraBuff != timed, "different attributes have separate buff instances");
        unit.AddComponent(new Position(200, 0, 0));
        grid.Update(new UpdateTick(.05f, .1f));
        AuraBinder.Update(emitter);
        Check.That(auraBuff.IsNull && !timed.IsNull, "exit removes only the aura's matching attribute instance");
    }

    /// <summary>ABILITY：真实 KillUnit 触发 OnDeath；死亡 owner 仍不能触发 OnHit/OnOwnerDamaged/Periodic。</summary>
    private static void KillUnitTriggersOnDeathOnly()
    {
        var store = new EntityStore();
        var dying = Caster(store);
        var killer = Caster(store, 20);
        var deathAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("fix:killunit-death")
            .OnDeath(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(deathAbility, 1);
        deathAbility.AddComponent(new AbilityOwner(dying));

        var hitAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("fix:dead-hit")
            .OnHit(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(hitAbility, 1);
        hitAbility.AddComponent(new AbilityOwner(dying));

        var damagedAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("fix:dead-damaged")
            .OnOwnerDamaged(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(damagedAbility, 1);
        damagedAbility.AddComponent(new AbilityOwner(dying));

        var periodicAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("fix:dead-periodic")
            .Periodic(.01f, e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(periodicAbility, 1);
        periodicAbility.AddComponent(new AbilityOwner(dying));

        Check.That(UnitHelper.KillUnit(dying, killer), "fixture transitions alive to death");
        Check.That(IsDead(dying), "fixture is dead after KillUnit");
        var root = new SystemRoot(store);
        root.Add(new AbilityPassiveDeathSystem());
        root.Add(new AbilityPassiveTriggerSystem());
        root.Add(new AbilityPeriodicTriggerSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(store.Query<HealEffectData>().Count == 1, "OnDeath fires once for a real KillUnit death");
        var target = default(Entity);
        store.Query<EffectTargetInfo>().ForEachEntity((ref EffectTargetInfo info, Entity _) => target = info.targetUnit);
        Check.That(target == killer, "OnDeath targets the killer");

        var diedEvents = new List<Entity>();
        store.Query<UnitDiedEvent>().ForEachEntity((ref UnitDiedEvent _, Entity entity) => diedEvents.Add(entity));
        foreach (var entity in diedEvents) entity.DeleteEntity();
        var victim = Caster(store);
        store.CreateEntity(new DamageEvent
        {
            source = dying, target = victim,
            damage = new DamageBase { damage = 5f, damageSrc = DamageSrc.Melee, source = dying, target = victim }
        });
        store.CreateEntity(new DamageEvent
        {
            source = killer, target = dying,
            damage = new DamageBase { damage = 5f, damageSrc = DamageSrc.Melee, source = killer, target = dying }
        });
        root.Update(new UpdateTick(1f, 1.55f));
        Check.That(store.Query<HealEffectData>().Count == 1,
            "dead owners still cannot trigger OnHit, OnOwnerDamaged or Periodic");
    }

    /// <summary>TRIGGER：动作产生的死亡事件下一 tick 交付一次；processed 防止重复消费，链深保持。</summary>
    private static void TriggerProcessedCrossTickDelivery()
    {
        var store = new EntityStore();
        var killer = Caster(store, 10);
        var victim = Caster(store);
        victim.AddComponent(new UnitKillRewardData { expReward = LevelValue.Fixed(25f) });
        var deathAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("fix:tick-death")
            .OnDeath(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(deathAbility, 1);
        deathAbility.AddComponent(new AbilityOwner(victim));

        var deathTriggerHits = 0;
        var action = TriggerActionRegistry.Register((_, _) => deathTriggerHits++);
        var observedDepth = -1;
        var depthAction = TriggerActionRegistry.Register((ctx, _) =>
            observedDepth = ctx.EventEntity.GetComponent<TriggerEventMarker>().chainDepth);
        TriggerHelper.Register(store, b => b.OnEvent<DamageEvent>().Once().Then(TriggerActions.Kill()));
        TriggerHelper.Register(store, b => b.OnEvent<UnitDiedEvent>().Then(new TriggerAction { actionId = action }));
        TriggerHelper.Register(store, b => b.OnEvent<UnitDiedEvent>().Then(new TriggerAction { actionId = depthAction }));

        var root = new SystemRoot(store);
        root.Add(new KillRewardSystem());
        root.Add(new AbilityPassiveDeathSystem());
        root.Add(new TriggerSystem());
        root.Add(new EventCleanupSystem());
        store.CreateEntity(
            new DamageEvent
            {
                source = killer, target = victim,
                damage = new DamageBase { damage = 1f, damageSrc = DamageSrc.Skill, source = killer, target = victim }
            },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = killer,
                target = victim,
                chainDepth = 2
            });

        root.Update(new UpdateTick(.05f, .05f));
        Check.That(IsDead(victim), "trigger Kill moves the victim into death");
        Check.That(store.Query<DamageEvent>().Count == 0, "the source event is cleaned in the same tick");
        Check.That(store.Query<UnitDiedEvent>().Count == 1, "the death event created by the trigger survives tick one");
        Check.That(store.Query<ExperienceGainRequest>().Count == 0 && store.Query<HealEffectData>().Count == 0
            && deathTriggerHits == 0, "same-tick listeners do not observe the action event before cleanup");
        var diedEntity = default(Entity);
        store.Query<UnitDiedEvent>().ForEachEntity((ref UnitDiedEvent _, Entity entity) => diedEntity = entity);
        var diedMarker = diedEntity.GetComponent<TriggerEventMarker>();
        Check.That(!diedMarker.processed && diedMarker.chainDepth == 3,
            "the pending death event keeps chain depth and stays unprocessed");

        root.Update(new UpdateTick(.05f, .1f));
        Check.That(store.Query<ExperienceGainRequest>().Count == 1, "KillRewardSystem observes the death event next tick");
        Check.That(store.Query<HealEffectData>().Count == 1, "AbilityPassiveDeathSystem observes the death event next tick");
        Check.That(deathTriggerHits == 1 && observedDepth == 3,
            $"both death triggers fire once next tick (hits={deathTriggerHits}, depth={observedDepth})");
        Check.That(store.Query<UnitDiedEvent>().Count == 0, "the processed death event is cleaned next tick");

        root.Update(new UpdateTick(.05f, .15f));
        Check.That(store.Query<ExperienceGainRequest>().Count == 1 && store.Query<HealEffectData>().Count == 1
            && deathTriggerHits == 1 && observedDepth == 3, "the delivered death event is not consumed again");

        var noCleanup = new EntityStore();
        var hits = 0;
        var counterAction = TriggerActionRegistry.Register((_, _) => hits++);
        TriggerHelper.Register(noCleanup, b => b.OnEvent<DamageEvent>().Then(new TriggerAction { actionId = counterAction }));
        var onlyTrigger = new SystemRoot(noCleanup);
        onlyTrigger.Add(new TriggerSystem());
        noCleanup.CreateEntity(new DamageEvent(),
            new TriggerEventMarker { eventTypeId = EventTypeRegistry.Get<DamageEvent>() });
        onlyTrigger.Update(new UpdateTick(.05f, .2f));
        onlyTrigger.Update(new UpdateTick(.05f, .25f));
        Check.That(hits == 1, "a processed event is not consumed twice when cleanup is absent");
        Check.That(noCleanup.Query<DamageEvent>().Count == 1, "the cleanup-disabled fixture keeps the processed event");

        var capStore = new EntityStore();
        var capHits = 0;
        var capAction = TriggerActionRegistry.Register((_, _) => capHits++);
        TriggerHelper.Register(capStore, b => b.OnEvent<DamageEvent>().Then(new TriggerAction { actionId = capAction }));
        var capRoot = new SystemRoot(capStore);
        capRoot.Add(new TriggerSystem());
        capRoot.Add(new EventCleanupSystem());
        capStore.CreateEntity(new DamageEvent(), new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
            chainDepth = TriggerChainRules.MaxDepth + 1
        });
        capRoot.Update(new UpdateTick(.05f, .3f));
        Check.That(capHits == 0 && capStore.Query<DamageEvent>().Count == 0,
            "over-cap events are skipped and cleaned in the same tick");
    }

    /// <summary>手工系统树即使不装触发器，死亡事实也能正常回收并只派发一次奖励。</summary>
    private static void CleanupWithoutTrigger()
    {
        var store = new EntityStore();
        var killer = Caster(store);
        var target = Caster(store, 10);
        target.AddComponent(new UnitKillRewardData { expReward = LevelValue.Fixed(25f) });
        var root = new SystemRoot(store);
        root.Add(new KillRewardSystem());
        root.Add(new EventCleanupSystem());
        Check.That(UnitHelper.KillUnit(target, killer), "fixture publishes a real death event");
        root.Update(new UpdateTick(.05f, .05f));
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(store.Query<UnitDiedEvent>().Count == 0 && store.Query<ExperienceGainRequest>().Count == 1,
            "standalone cleanup removes the event without replaying kill rewards");
    }

    /// <summary>MANA：负回复与负 final 都把当前法力夹紧到 0。</summary>
    private static void ManaNegativeClamp()
    {
        var store = new EntityStore();
        var regenUnit = Caster(store);
        AttributeHelper.GetOrCreateAttr(regenUnit, AttributeHelper.Mana, 50);
        AttributeHelper.SetCurrent(regenUnit, AttributeHelper.Mana, 5);
        AttributeHelper.GetOrCreateAttr(regenUnit, AttributeHelper.ManaRegen, -20);

        var negativeMaxUnit = Caster(store);
        var manaAttr = AttributeHelper.GetOrCreateAttr(negativeMaxUnit, AttributeHelper.Mana, -10);
        var manaValue = manaAttr.GetComponent<AttrValue>();
        manaValue.current = 5f;
        manaValue.finalValue = -10f;
        manaAttr.AddComponent(manaValue);

        var root = new SystemRoot(store);
        root.Add(new ManaSystem());
        root.Update(new UpdateTick(1f, 1f));

        Check.Near(AttributeHelper.GetCurrent(regenUnit, AttributeHelper.Mana), 0f, "negative regen clamps mana to zero");
        Check.Near(AttributeHelper.GetCurrent(negativeMaxUnit, AttributeHelper.Mana), 0f,
            "negative final mana clamps current to zero");
    }

    /// <summary>创建普通光环/地面发射器夹具（不含 AuraAnchor，便于直接驱动 AuraBinder）。</summary>
    private static Entity AuraEmitter(EntityStore store, float x, float y, float radius, string buffId,
        float value, float duration = 0f)
    {
        return store.CreateEntity(
            new Position(x, y, 0),
            new AuraShape { radius = radius },
            new AuraFilter(),
            new AuraPayload
            {
                buffId = buffId,
                attrTypeId = AttributeHelper.Health,
                modifyType = ModifyType.Flat,
                value = EffectValueSpec.Constant(value),
                duration = EffectValueSpec.Constant(duration)
            });
    }

    /// <summary>统计发射器当前成员链数量。</summary>
    private static int MemberCount(Entity emitter)
    {
        var count = 0;
        foreach (var _ in emitter.GetIncomingLinks<AuraMemberLink>()) count++;
        return count;
    }

    /// <summary>统计 Store 中指定 buffId 的 Buff 实例数量。</summary>
    private static int CountBuffs(EntityStore store, string buffId)
    {
        var count = 0;
        store.Query<Buff>().ForEachEntity((ref Buff buff, Entity _) =>
        {
            if (buff.buffId == buffId) count++;
        });
        return count;
    }

    /// <summary>创建带生命周期的存活单位夹具。</summary>
    private static Entity Caster(EntityStore store, float x = 0, float y = 0)
        => store.CreateEntity(new Position(x, y, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });

    /// <summary>按生命周期判定死亡。</summary>
    private static bool IsDead(Entity unit)
        => unit.TryGetComponent<UnitLifeState>(out var state) && state.lifePhase == UnitLifecyclePhase.Death;

    /// <summary>创建带玩家索引的原生玩家镜像夹具。</summary>
    private static PlayerNative Player(EntityStore store, int index)
    {
        var entity = store.CreateEntity();
        var player = new PlayerNative { index = index, getentity = entity };
        entity.AddComponent(player);
        return player;
    }

    /// <summary>创建归属指定玩家的存活单位夹具，用于阵营关系解析。</summary>
    private static Entity Owned(EntityStore store, PlayerNative player, float x)
        => store.CreateEntity(new Position(x, 0, 0), new UnitOwner { player = player.getentity },
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
}
