using System;
using System.Collections.Generic;
using System.Linq;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame;
using War3Frame.Components;
using War3Frame.Components.AbilityEffectExtend;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Src.Systems;
using War3Frame.Systems;
using War3Frame.Systems.Time;

namespace War3Frame.Regression;

/// <summary>验证技能预设库与攻击预设生成的属性/效果步骤、参数校验与代表性端到端执行。</summary>
internal static class AbilityPresetRegression
{
    /// <summary>注册预设库回归场景。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("ability-preset", "PRESET-structure-and-validation", StructureAndValidation));
        tests.Add(new("ability-preset", "PRESET-damage-heal-execution", () => Isolated(DamageHealExecution)));
        tests.Add(new("ability-preset", "PRESET-control-dot-execution", () => Isolated(ControlDotExecution)));
        tests.Add(new("ability-preset", "PRESET-polymorph-chain-passive-execution", () => Isolated(PolymorphChainPassiveExecution)));
        tests.Add(new("ability-preset", "PRESET-attack-forms", () => Isolated(AttackForms)));
    }

    /// <summary>执行用例并在 finally 恢复玩家镜像、玩家联盟状态与空间网格等进程级缓存，避免污染后续用例。</summary>
    private static void Isolated(Action test)
    {
        var previousPlayers = PlayerHelper.Players.ToArray();
        var previousAlliances = new List<(Entity entity, PlayerAllianceState? state)>();
        foreach (var player in previousPlayers)
        {
            if (player.getentity.IsNull)
                continue;
            PlayerAllianceState? state = player.getentity.TryGetComponent<PlayerAllianceState>(out var existing)
                ? existing
                : null;
            previousAlliances.Add((player.getentity, state));
        }

        try
        {
            test();
        }
        finally
        {
            GroupHelper.Grid.Clear();
            PlayerHelper.InitializePlayers(ref previousPlayers);
            foreach (var (entity, state) in previousAlliances)
            {
                if (entity.IsNull)
                    continue;
                if (state.HasValue)
                    entity.AddComponent(state.Value);
                else
                    entity.RemoveComponent<PlayerAllianceState>();
            }
        }
    }

    private static void StructureAndValidation()
    {
        var store = new EntityStore();
        var single = Build(store, AbilityPreset.SingleTargetDamage("p-st", 50f, DamageType.Physical, 600f,
            5f, 20f, 0.2f, 0.3f));
        Check.That(single.GetComponent<AbilityBase>().targetType == AbilityTargetType.Unit,
            "single target damage is Unit targeted");
        Check.Near(AbilityHelper.GetBaseValue(single, AbilityHelper.DamageAmount), 50f, "damage stat is stored");
        Check.Near(AbilityHelper.GetBaseValue(single, AbilityHelper.Range), 600f, "range stat is stored");
        Check.Near(AbilityHelper.GetBaseValue(single, AbilityHelper.CooldownDuration), 5f, "cooldown stat is stored");
        Check.Near(AbilityHelper.GetBaseValue(single, AbilityHelper.ManaCost), 20f, "mana cost is stored");
        Check.Near(AbilityHelper.GetBaseValue(single, AbilityHelper.CastTime), 0.2f, "cast point is stored");
        Check.Near(AbilityHelper.GetBaseValue(single, AbilityHelper.BackswingDuration), 0.3f, "backswing is stored");
        var singleSteps = OnEffectSpec(single).steps;
        Check.That(singleSteps.Count == 1 && singleSteps[0].kind == EffectStepKind.Damage
                    && singleSteps[0].damage.damageType == DamageType.Physical
                    && singleSteps[0].damage.value.formulaId == EffectFormulaIds.Linear
                    && singleSteps[0].damage.value.statId == AbilityHelper.DamageAmount,
            "single target preset creates damage step scaling from DamageAmount");

        // Builder 可继续追加扩展：改名称、追加 OnFinished 行为
        var extended = Build(store, AbilityPreset.SingleTargetDamage("p-ext", 10f, DamageType.Magical, 100f)
            .Name("扩展技能")
            .OnFinished(e => e.Heal(AbilityValue.Constant(5f))));
        Check.That(extended.GetComponent<AbilityBase>().Name == "扩展技能"
                    && extended.GetComponent<AbilityBehaviorData>().behaviors.Any(b => b.trigger == AbilityBehaviorTrigger.OnFinished),
            "preset builder remains extendable");
        var merged = Build(store, AbilityPreset.SingleTargetDamage("p-merge", 10f, DamageType.Magical, 100f)
            .OnEffect(e => e.Heal(AbilityValue.Constant(5f))));
        Check.That(merged.GetComponent<AbilityBehaviorData>().behaviors.Count(b => b.trigger == AbilityBehaviorTrigger.OnEffect) == 1
                    && OnEffectSpec(merged).steps.Count == 2
                    && OnEffectSpec(merged).steps[0].kind == EffectStepKind.Damage
                    && OnEffectSpec(merged).steps[1].kind == EffectStepKind.Heal,
            "appending OnEffect merges steps into the preset effect chain");

        // 回调返回独立 Builder 时，其步骤也必须并入原效果链
        var returnedBuilder = Build(store, AbilitySpecBuilder.Create("p-return")
            .OnEffect(e => e.Damage(AbilityValue.Constant(5f), DamageType.Magical))
            .OnEffect(e => EffectChainBuilder.Chain().Heal(AbilityValue.Constant(3f))));
        Check.That(OnEffectSpec(returnedBuilder).steps.Count == 2
                    && OnEffectSpec(returnedBuilder).steps[0].kind == EffectStepKind.Damage
                    && OnEffectSpec(returnedBuilder).steps[1].kind == EffectStepKind.Heal,
            "returned independent builder steps merge into existing OnEffect chain");

        // 通过 Behavior 共享 EffectSpec 时，追加 OnEffect 不修改共享规格
        var sharedEffect = EffectChainBuilder.Chain()
            .Damage(AbilityValue.Constant(4f), DamageType.Magical)
            .Build();
        var sharedBehavior = new AbilityBehaviorSpec
        {
            trigger = AbilityBehaviorTrigger.OnEffect,
            effect = sharedEffect
        };
        var sharedA = Build(store, AbilitySpecBuilder.Create("p-shared-a")
            .Behavior(sharedBehavior)
            .OnEffect(e => e.Heal(AbilityValue.Constant(1f))));
        var sharedB = Build(store, AbilitySpecBuilder.Create("p-shared-b").Behavior(sharedBehavior));
        Check.That(OnEffectSpec(sharedA).steps.Count == 2
                    && OnEffectSpec(sharedB).steps.Count == 1
                    && sharedBehavior.effect!.steps.Count == 1,
            "OnEffect merge clones spec instead of mutating shared Behavior spec");

        // 同一 Builder 先后 BuildTo 两次：后续 OnEffect 追加不影响先构建技能
        var reuseBuilder = AbilityPreset.SingleTargetDamage("p-reuse", 10f, DamageType.Magical, 100f);
        var reuseFirst = store.CreateEntity();
        reuseBuilder.BuildTo(reuseFirst, 1);
        reuseBuilder.OnEffect(e => e.Heal(AbilityValue.Constant(7f)));
        var reuseSecond = store.CreateEntity();
        reuseBuilder.BuildTo(reuseSecond, 1);
        Check.That(OnEffectSpec(reuseFirst).steps.Count == 1
                    && reuseFirst.GetComponent<EffectSpecData>().spec.steps.Count == 1
                    && reuseFirst.GetComponent<AbilitySpecData>().spec.behaviors.Count == 1
                    && OnEffectSpec(reuseSecond).steps.Count == 2,
            "builder snapshot isolates previously built ability from later OnEffect append");

        // Isolated 包装恢复玩家镜像时必须保留原有非默认联盟状态
        Isolated(() =>
        {
            var fixtureStore = new EntityStore();
            var fp0 = Player(fixtureStore, 0);
            var fp1 = Player(fixtureStore, 1);
            PlayerNative[] fixturePlayers = [fp0, fp1];
            PlayerHelper.InitializePlayers(ref fixturePlayers);
            PlayerHelper.SetAlliance(fp0, fp1, true);
            var before = fp0.getentity.GetComponent<PlayerAllianceState>();

            Isolated(() =>
            {
                var otherStore = new EntityStore();
                var op0 = Player(otherStore, 0);
                var op1 = Player(otherStore, 1);
                PlayerNative[] otherPlayers = [op0, op1];
                PlayerHelper.InitializePlayers(ref otherPlayers);
                PlayerHelper.SetAlliance(op0, op1, false);
            });

            var after = fp0.getentity.GetComponent<PlayerAllianceState>();
            Check.That(after.bits.SequenceEqual(before.bits),
                "Isolated restores previous player alliance state exactly");
        });

        var area = Build(store, AbilityPreset.AreaDamage("p-area", 30f, DamageType.Magical, 150f, 500f));
        var areaSteps = OnEffectSpec(area).steps;
        Check.That(area.GetComponent<AbilityBase>().targetType == AbilityTargetType.Point
                    && areaSteps.Count == 2 && areaSteps[0].kind == EffectStepKind.AreaSearch
                    && areaSteps[0].areaSearch.filter == TargetFilter.EnemyAlive
                    && areaSteps[0].areaSearch.radius.statId == AbilityHelper.Radius
                    && areaSteps[1].kind == EffectStepKind.Damage,
            "area preset creates EnemyAlive area followed by damage");

        var projectileArea = Build(store, AbilityPreset.ProjectileDamage("p-proj-a", 25f, DamageType.Magical,
            80f, 900f, ProjectileTrajectoryType.Tracking, 600f));
        Check.That(projectileArea.GetComponent<AbilityBase>().targetType == AbilityTargetType.Point,
            "projectile preset with radius is Point targeted");
        var projStep = OnEffectSpec(projectileArea).steps.Single();
        Check.That(projStep.kind == EffectStepKind.Projectile && projStep.projectile.model == ""
                    && projStep.projectile.trajectoryType == ProjectileTrajectoryType.Tracking
                    && projStep.projectile.speed.formulaId == EffectFormulaIds.Linear
                    && projStep.projectile.speed.statId == AbilityHelper.ProjectileSpeed
                    && projStep.projectile.arrivalThreshold.statId == AbilityHelper.ArrivalThreshold
                    && projStep.projectile.arriveEffect is { steps.Count: 2 }
                    && projStep.projectile.arriveEffect.steps[0].kind == EffectStepKind.AreaSearch
                    && projStep.projectile.arriveEffect.steps[1].kind == EffectStepKind.Damage,
            "projectile preset with radius uses area arrival damage");
        var projectileSingle = Build(store, AbilityPreset.ProjectileDamage("p-proj-s", 25f, DamageType.Magical,
            0f, 900f, ProjectileTrajectoryType.Tracking, 600f));
        var singleArrive = OnEffectSpec(projectileSingle).steps.Single().projectile.arriveEffect!;
        Check.That(projectileSingle.GetComponent<AbilityBase>().targetType == AbilityTargetType.Unit
                    && singleArrive.steps.Count == 1 && singleArrive.steps[0].kind == EffectStepKind.Damage,
            "projectile preset with zero radius is Unit targeted with single damage arrival");

        var heal = Build(store, AbilityPreset.SingleTargetHeal("p-heal", 80f, 500f));
        Check.That(heal.GetComponent<AbilityBase>().targetType == AbilityTargetType.Unit
                    && OnEffectSpec(heal).steps.Single().kind == EffectStepKind.Heal
                    && OnEffectSpec(heal).steps[0].heal.value.statId == AbilityHelper.HealAmount,
            "heal preset creates single target heal step");

        foreach (var kv in new (ControlKind kind, int attr)[]
                 {
                     (ControlKind.Stun, AttributeHelper.Stun),
                     (ControlKind.Root, AttributeHelper.Root),
                     (ControlKind.Silence, AttributeHelper.Silence),
                     (ControlKind.Disarm, AttributeHelper.NoAttack)
                 })
        {
            var control = Build(store, AbilityPreset.UnitControl($"p-ctl-{kv.kind}", kv.kind, 2f, 500f));
            var buffStep = OnEffectSpec(control).steps.Single();
            Check.That(control.GetComponent<AbilityBase>().targetType == AbilityTargetType.Unit
                        && buffStep.kind == EffectStepKind.Buff
                        && buffStep.buff.attrTypeId == kv.attr
                        && buffStep.buff.buffId == $"p-ctl-{kv.kind}:{kv.kind.ToString().ToLowerInvariant()}"
                        && buffStep.buff.refreshBehavior == BuffRefreshBehavior.ReplaceIfLonger,
                $"control preset {kv.kind} maps to native attribute with prefixed buff id");
        }

        var areaControl = Build(store, AbilityPreset.AreaControl("p-actl", ControlKind.Root, 2f, 120f, 500f));
        var areaControlSteps = OnEffectSpec(areaControl).steps;
        Check.That(areaControlSteps.Count == 2 && areaControlSteps[0].kind == EffectStepKind.AreaSearch
                    && areaControlSteps[1].kind == EffectStepKind.Buff
                    && areaControlSteps[1].buff.attrTypeId == AttributeHelper.Root,
            "area control adds area search before control buff");

        var poly = Build(store, AbilityPreset.Polymorph("p-poly", "sheep.mdl", "base.mdl", 3f, 0.25f, 500f));
        var polySteps = OnEffectSpec(poly).steps;
        Check.That(polySteps.Count == 4
                    && polySteps[0].buff.attrTypeId == AttributeHelper.NoAttack
                    && polySteps[1].buff.attrTypeId == AttributeHelper.Silence
                    && polySteps[1].buff.buffId == "p-poly:form"
                    && polySteps[2].buff.attrTypeId == AttributeHelper.MoveSpeed
                    && polySteps[2].buff.modifyType == ModifyType.PercentAdd
                    && polySteps[2].buff.value.formulaId == EffectFormulaIds.Constant
                    && MathF.Abs(polySteps[2].buff.value.amount + 0.25f) < 0.001f
                    && polySteps[3].kind == EffectStepKind.UnitForm
                    && polySteps[3].unitForm.buffId == "p-poly:form"
                    && polySteps[3].unitForm.attrTypeId == AttributeHelper.Silence
                    && polySteps[3].unitForm.model == "sheep.mdl"
                    && polySteps[3].unitForm.restoreModel == "base.mdl",
            "polymorph composes disarm, silence, slow buffs and independent UnitForm step");

        var chain = Build(store, AbilityPreset.ChainLightning("p-chain", 70f, DamageType.Magical, 4, 0.7f,
            150f, 500f, lightningCode: "CLPB", lightningDuration: 0.4f,
            lightningRed: 1f, lightningGreen: 0.5f, lightningBlue: 0.25f, lightningAlpha: 0.8f));
        var chainStep = OnEffectSpec(chain).steps.Single();
        Check.That(chainStep.kind == EffectStepKind.ChainLightning && chainStep.chainLightning.maxJumps == 4
                    && MathF.Abs(chainStep.chainLightning.decay - 0.7f) < 0.001f
                    && chainStep.chainLightning.lightningCode == "CLPB"
                    && chainStep.chainLightning.lightningGreen == 0.5f
                    && chainStep.chainLightning.lightningAlpha == 0.8f
                    && chainStep.chainLightning.damage.statId == AbilityHelper.DamageAmount,
            "chain lightning preset writes chain step and color");

        var dot = Build(store, AbilityPreset.DamageOverTime("p-dot", 4f, 6f, 0.5f, 500f));
        var dotStep = OnEffectSpec(dot).steps.Single();
        Check.That(dotStep.kind == EffectStepKind.Buff && dotStep.buff.buffId == "p-dot:dot"
                    && dotStep.buff.tickActionId == "DealDamage"
                    && MathF.Abs(dotStep.buff.tickValue - 6f) < 0.001f
                    && MathF.Abs(dotStep.buff.tickInterval - 0.5f) < 0.001f,
            "dot preset creates DealDamage periodic buff with prefixed id");

        var self = Build(store, AbilityPreset.SelfBuff("p-self", "self-buff", 2f,
            AttributeHelper.AttackDamage, ModifyType.PercentAdd, 0.1f));
        var selfStep = OnEffectSpec(self).steps.Single();
        Check.That(self.GetComponent<AbilityBase>().targetType == AbilityTargetType.Self
                    && selfStep.buff.buffId == "self-buff"
                    && selfStep.buff.refreshBehavior == BuffRefreshBehavior.RefreshDuration,
            "self buff preset creates Self-target buff");

        var channelArea = Build(store, AbilityPreset.ChanneledDamage("p-chan-a", 2f, 0.2f, 40f,
            DamageType.Magical, 500f, radius: 100f));
        Check.That(channelArea.GetComponent<AbilityBase>().targetType == AbilityTargetType.Point
                    && MathF.Abs(AbilityHelper.GetBaseValue(channelArea, AbilityHelper.ChannelDuration) - 2f) < 0.001f
                    && MathF.Abs(AbilityHelper.GetBaseValue(channelArea, AbilityHelper.ChannelTickInterval) - 0.2f) < 0.001f
                    && ChannelTickSpec(channelArea).steps[0].kind == EffectStepKind.AreaSearch,
            "channeled preset sets channel values and area tick damage");
        var channelSingle = Build(store, AbilityPreset.ChanneledDamage("p-chan-s", 2f, 0.2f, 40f,
            DamageType.Magical, 500f));
        Check.That(channelSingle.GetComponent<AbilityBase>().targetType == AbilityTargetType.Unit
                    && ChannelTickSpec(channelSingle).steps.Single().kind == EffectStepKind.Damage,
            "channeled preset without radius is Unit targeted with single damage step");

        var passive = Build(store, AbilityPreset.PassiveAttribute("p-passive", AttributeHelper.AttackDamage, ModifyType.Flat, 12f));
        Check.That(passive.GetComponent<AbilityBase>().targetType == AbilityTargetType.None
                    && passive.TryGetComponent<AttributeContributionEntry>(out var contribution)
                    && contribution.attrTypeId == AttributeHelper.AttackDamage
                    && contribution.modifyType == ModifyType.Flat
                    && MathF.Abs(contribution.value - 12f) < 0.001f,
            "passive preset writes AttributeContributionEntry");

        // 非法参数：每个预设都必须在构建前拒绝
        var rejected = 0;
        void Reject(Action action)
        {
            try { action(); }
            catch (ArgumentException) { rejected++; }
        }
        Reject(() => AbilityPreset.SingleTargetDamage("", 10f, DamageType.Magical, 100f));
        Reject(() => AbilityPreset.SingleTargetDamage("x", 0f, DamageType.Magical, 100f));
        Reject(() => AbilityPreset.SingleTargetDamage("x", 10f, DamageType.Magical, 0f));
        Reject(() => AbilityPreset.AreaDamage("x", 10f, DamageType.Magical, 0f, 100f));
        Reject(() => AbilityPreset.ProjectileDamage("x", 10f, DamageType.Magical, 0f, 0f, ProjectileTrajectoryType.Tracking, 100f));
        Reject(() => AbilityPreset.ProjectileDamage("x", 10f, DamageType.Magical, 0f, 900f, ProjectileTrajectoryType.Linear, 100f));
        Reject(() => AbilityPreset.SingleTargetHeal("x", 0f, 100f));
        Reject(() => AbilityPreset.UnitControl("x", ControlKind.Stun, 0f, 100f));
        Reject(() => AbilityPreset.AreaControl("x", ControlKind.Root, 1f, 0f, 100f));
        Reject(() => AbilityPreset.Polymorph("x", "", "base.mdl", 1f, 0.2f, 100f));
        Reject(() => AbilityPreset.Polymorph("x", "sheep.mdl", "", 1f, 0.2f, 100f));
        Reject(() => AbilityPreset.Polymorph("x", "sheep.mdl", "base.mdl", 1f, 1f, 100f));
        Reject(() => AbilityPreset.ChainLightning("x", 10f, DamageType.Magical, 0, 0.8f, 100f, 100f));
        Reject(() => AbilityPreset.ChainLightning("x", 10f, DamageType.Magical, 2, 0f, 100f, 100f));
        Reject(() => AbilityPreset.ChainLightning("x", 10f, DamageType.Magical, 2, 0.8f, 100f, 100f, lightningRed: 2f));
        Reject(() => AbilityPreset.DamageOverTime("x", 0f, 5f, 1f, 100f));
        Reject(() => AbilityPreset.DamageOverTime("x", 2f, 0f, 1f, 100f));
        Reject(() => AbilityPreset.SelfBuff("x", "", 1f, AttributeHelper.AttackDamage, ModifyType.Flat, 1f));
        Reject(() => AbilityPreset.SelfBuff("x", "b", 0f, AttributeHelper.AttackDamage, ModifyType.Flat, 1f));
        Reject(() => AbilityPreset.ChanneledDamage("x", 1f, 0f, 10f, DamageType.Magical, 100f));
        Reject(() => AbilityPreset.PassiveAttribute("x", -1, ModifyType.Flat, 1f));
        Check.That(rejected == 21, $"all invalid preset arguments are rejected (rejected={rejected})");

        var attackRejected = 0;
        var probeStore = new EntityStore();
        var probeUnit = probeStore.CreateEntity();
        try { AttackPreset.ApplyMelee(probeUnit, 0f, 100f); } catch (ArgumentException) { attackRejected++; }
        try { AttackPreset.ApplyRanged(probeUnit, 10f, 0f); } catch (ArgumentException) { attackRejected++; }
        try { AttackPreset.ApplyChain(probeUnit, 10f, 100f, maxJumps: 0); } catch (ArgumentException) { attackRejected++; }
        try { AttackPreset.ApplyChain(probeUnit, 10f, 100f, decay: 0f); } catch (ArgumentException) { attackRejected++; }
        try { AttackPreset.ApplyChain(probeUnit, 10f, 100f, lightningCode: " "); } catch (ArgumentException) { attackRejected++; }
        Check.That(attackRejected == 5, $"invalid attack preset arguments are rejected (rejected={attackRejected})");
    }

    private static void DamageHealExecution()
    {
        // 单体伤害
        var store = new EntityStore();
        var (caster, enemyA, enemyB, _, _) = Battlefield(store, enemyAAt: 100f, enemyBAt: 160f);
        AttributeHelper.SetCurrent(enemyA, AttributeHelper.Health, 100f);
        AttributeHelper.SetCurrent(enemyB, AttributeHelper.Health, 100f);
        var singleAbility = Build(store, AbilityPreset.SingleTargetDamage("ex-st", 50f, DamageType.Physical, 500f));
        Trigger(store, singleAbility, caster, enemyA);
        var damageRoot = new SystemRoot(store);
        damageRoot.Add(new DamageEffectSystem());
        damageRoot.Add(new DamageResolveSystem());
        damageRoot.Update(new UpdateTick(.02f, .02f));
        Check.Near(AttributeHelper.GetCurrent(enemyA, AttributeHelper.Health), 50f, "single target preset deals damage");

        // 区域伤害
        var areaAbility = Build(store, AbilityPreset.AreaDamage("ex-area", 30f, DamageType.Magical, 120f, 500f));
        Trigger(store, areaAbility, caster, default, x: 130f, y: 0f);
        var areaRoot = new SystemRoot(store);
        areaRoot.Add(new SpatialGridSystem());
        areaRoot.Add(new AreaSearchSystem());
        areaRoot.Add(new DamageEffectSystem());
        areaRoot.Add(new DamageResolveSystem());
        areaRoot.Update(new UpdateTick(.02f, .04f));
        Check.Near(AttributeHelper.GetCurrent(enemyA, AttributeHelper.Health), 20f, "area preset damages enemy A");
        Check.Near(AttributeHelper.GetCurrent(enemyB, AttributeHelper.Health), 70f, "area preset damages enemy B");

        // 弹道区域伤害：追踪到达后按半径伤害
        var projStore = new EntityStore();
        var (projCaster, projA, _, _, _) = Battlefield(projStore, enemyAAt: 110f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(projA, AttributeHelper.Health, 100f);
        var projAbility = Build(projStore, AbilityPreset.ProjectileDamage("ex-proj", 25f, DamageType.Magical,
            80f, 1000f, ProjectileTrajectoryType.Tracking, 500f));
        Trigger(projStore, projAbility, projCaster, default, x: 100f, y: 0f);
        var projRoot = new SystemRoot(projStore);
        projRoot.Add(new SpatialGridSystem());
        projRoot.Add(new ProjectileSystem());
        projRoot.Add(new ProjectileLifecycleApplySystem());
        projRoot.Add(new AreaSearchSystem());
        projRoot.Add(new DamageEffectSystem());
        projRoot.Add(new DamageResolveSystem());
        for (var i = 0; i < 30 && AttributeHelper.GetCurrent(projA, AttributeHelper.Health) >= 100f; i++)
            projRoot.Update(new UpdateTick(.05f, .1f + i * .05f));
        Check.Near(AttributeHelper.GetCurrent(projA, AttributeHelper.Health), 75f,
            "projectile preset arrival applies radius damage");

        // 单体治疗
        var healStore = new EntityStore();
        var (healCaster, healTarget, _, _, _) = Battlefield(healStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(healTarget, AttributeHelper.Health, 40f);
        var healAbility = Build(healStore, AbilityPreset.SingleTargetHeal("ex-heal", 25f, 500f));
        Trigger(healStore, healAbility, healCaster, healTarget);
        var healRoot = new SystemRoot(healStore);
        healRoot.Add(new HealEffectSystem());
        healRoot.Add(new HealResolveSystem());
        healRoot.Update(new UpdateTick(.02f, .02f));
        Check.Near(AttributeHelper.GetCurrent(healTarget, AttributeHelper.Health), 65f, "heal preset restores health");

        // 弹道单体（radius=0）：Unit 目标到达后结算伤害
        var singleProjStore = new EntityStore();
        var (singleProjCaster, singleProjTarget, _, _, _) = Battlefield(singleProjStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(singleProjTarget, AttributeHelper.Health, 100f);
        var singleProjAbility = Build(singleProjStore, AbilityPreset.ProjectileDamage("ex-proj-single", 20f,
            DamageType.Magical, 0f, 1000f, ProjectileTrajectoryType.Tracking, 500f));
        Trigger(singleProjStore, singleProjAbility, singleProjCaster, singleProjTarget);
        var singleProjRoot = new SystemRoot(singleProjStore);
        singleProjRoot.Add(new ProjectileSystem());
        singleProjRoot.Add(new ProjectileLifecycleApplySystem());
        singleProjRoot.Add(new DamageEffectSystem());
        singleProjRoot.Add(new DamageResolveSystem());
        for (var i = 0; i < 30 && AttributeHelper.GetCurrent(singleProjTarget, AttributeHelper.Health) >= 100f; i++)
            singleProjRoot.Update(new UpdateTick(.05f, .1f + i * .05f));
        Check.Near(AttributeHelper.GetCurrent(singleProjTarget, AttributeHelper.Health), 80f,
            "projectile preset with zero radius deals single target damage on arrival");

        // 曲线弹道在合法射程边缘仍能到达（不再用直线射程当累计轨迹上限）
        var curveStore = new EntityStore();
        var (curveCaster, curveTarget, _, _, _) = Battlefield(curveStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(curveTarget, AttributeHelper.Health, 100f);
        var curveAbility = Build(curveStore, AbilityPreset.ProjectileDamage("ex-proj-curve", 15f,
            DamageType.Magical, 60f, 800f, ProjectileTrajectoryType.Bezier, 100f));
        Trigger(curveStore, curveAbility, curveCaster, default, x: 100f, y: 0f);
        var curveRoot = new SystemRoot(curveStore);
        curveRoot.Add(new SpatialGridSystem());
        curveRoot.Add(new ProjectileSystem());
        curveRoot.Add(new ProjectileLifecycleApplySystem());
        curveRoot.Add(new AreaSearchSystem());
        curveRoot.Add(new DamageEffectSystem());
        curveRoot.Add(new DamageResolveSystem());
        for (var i = 0; i < 30 && AttributeHelper.GetCurrent(curveTarget, AttributeHelper.Health) >= 100f; i++)
            curveRoot.Update(new UpdateTick(.05f, .1f + i * .05f));
        Check.Near(AttributeHelper.GetCurrent(curveTarget, AttributeHelper.Health), 85f,
            "bezier projectile preset arrives at max cast range");

        // 追踪弹道飞行时限：移动目标远不可达时按独立生命时限过期回收，不留在飞行查询且不产生伤害
        var lifeStore = new EntityStore();
        var (lifeCaster, lifeTarget, _, _, _) = Battlefield(lifeStore, enemyAAt: 5000f, enemyBAt: 6000f);
        AttributeHelper.SetCurrent(lifeTarget, AttributeHelper.Health, 100f);
        var lifeAbility = Build(lifeStore, AbilityPreset.ProjectileDamage("ex-proj-life", 10f,
            DamageType.Magical, 0f, 1000f, ProjectileTrajectoryType.Tracking, 500f));
        Trigger(lifeStore, lifeAbility, lifeCaster, lifeTarget);
        var lifeRoot = new SystemRoot(lifeStore);
        lifeRoot.Add(new ProjectileSystem());
        lifeRoot.Add(new ProjectileLifecycleApplySystem());
        lifeRoot.Add(new DamageEffectSystem());
        lifeRoot.Add(new DamageResolveSystem());
        lifeRoot.Add(new EffectLifecycleSystem());
        lifeRoot.Update(new UpdateTick(1.1f, 1.1f));
        lifeRoot.Update(new UpdateTick(1.1f, 2.2f));
        lifeRoot.Update(new UpdateTick(1.1f, 3.3f));
        Check.That(lifeStore.Query<ProjectileExpiredEvent>().Count == 1
                    && lifeStore.Query<ProjectileData>().Count == 0
                    && lifeStore.Query<DamageRequest>().Count == 0
                    && AttributeHelper.GetCurrent(lifeTarget, AttributeHelper.Health) >= 100f,
            "tracking projectile expires by lifetime, is cleaned up and never damages unreachable target");

        // 射程成长与弹速降低后：飞行时限按生效属性重算，合法距离目标仍能命中
        var grownStore = new EntityStore();
        var (grownCaster, grownTarget, _, _, _) = Battlefield(grownStore, enemyAAt: 1500f, enemyBAt: 4000f);
        AttributeHelper.SetCurrent(grownTarget, AttributeHelper.Health, 100f);
        var grownAbility = Build(grownStore, AbilityPreset.ProjectileDamage("ex-proj-grown", 12f,
                DamageType.Magical, 0f, 1000f, ProjectileTrajectoryType.Tracking, 500f)
            .BaseValue(AbilityHelper.Range, 3000f)
            .BaseValue(AbilityHelper.ProjectileSpeed, 500f));
        Trigger(grownStore, grownAbility, grownCaster, grownTarget);
        var grownRoot = new SystemRoot(grownStore);
        grownRoot.Add(new ProjectileSystem());
        grownRoot.Add(new ProjectileLifecycleApplySystem());
        grownRoot.Add(new DamageEffectSystem());
        grownRoot.Add(new DamageResolveSystem());
        grownRoot.Add(new EffectLifecycleSystem());
        for (var i = 0; i < 14 && AttributeHelper.GetCurrent(grownTarget, AttributeHelper.Health) >= 100f; i++)
            grownRoot.Update(new UpdateTick(.5f, .5f * (i + 1)));
        Check.Near(AttributeHelper.GetCurrent(grownTarget, AttributeHelper.Health), 88f,
            "projectile lifetime follows effective range and speed after builder overrides");

        // 最终弹速被覆盖为 0：仍赋予有限兜底时限，不出伤且不残留弹道
        var zeroSpeedStore = new EntityStore();
        var (zeroSpeedCaster, zeroSpeedTarget, _, _, _) = Battlefield(zeroSpeedStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(zeroSpeedTarget, AttributeHelper.Health, 100f);
        var zeroSpeedAbility = Build(zeroSpeedStore, AbilityPreset.ProjectileDamage("ex-proj-zero-speed", 12f,
                DamageType.Magical, 0f, 1000f, ProjectileTrajectoryType.Tracking, 500f)
            .BaseValue(AbilityHelper.ProjectileSpeed, 0f));
        Trigger(zeroSpeedStore, zeroSpeedAbility, zeroSpeedCaster, zeroSpeedTarget);
        var zeroSpeedRoot = new SystemRoot(zeroSpeedStore);
        zeroSpeedRoot.Add(new ProjectileSystem());
        zeroSpeedRoot.Add(new ProjectileLifecycleApplySystem());
        zeroSpeedRoot.Add(new DamageEffectSystem());
        zeroSpeedRoot.Add(new DamageResolveSystem());
        zeroSpeedRoot.Add(new EffectLifecycleSystem());
        for (var i = 0; i < 4; i++)
            zeroSpeedRoot.Update(new UpdateTick(.6f, .6f * (i + 1)));
        Check.That(zeroSpeedStore.Query<ProjectileExpiredEvent>().Count == 1
                    && zeroSpeedStore.Query<ProjectileData>().Count == 0
                    && zeroSpeedStore.Query<DamageRequest>().Count == 0
                    && AttributeHelper.GetCurrent(zeroSpeedTarget, AttributeHelper.Health) >= 100f,
            "zero final projectile speed uses finite fallback lifetime, expires cleanly without damage");

        // 非有限弹速（NaN / +Infinity）不得在飞行更新中抛异常，仍按兜底时限回收
        foreach (var badSpeed in new[] { float.NaN, float.PositiveInfinity })
        {
            var badStore = new EntityStore();
            var (badCaster, badTarget, _, _, _) = Battlefield(badStore, enemyAAt: 100f, enemyBAt: 400f);
            AttributeHelper.SetCurrent(badTarget, AttributeHelper.Health, 100f);
            var badAbility = Build(badStore, AbilityPreset.ProjectileDamage("ex-proj-bad-speed", 12f,
                    DamageType.Magical, 0f, 1000f, ProjectileTrajectoryType.Tracking, 500f)
                .BaseValue(AbilityHelper.ProjectileSpeed, badSpeed));
            Trigger(badStore, badAbility, badCaster, badTarget);
            var badRoot = new SystemRoot(badStore);
            badRoot.Add(new ProjectileSystem());
            badRoot.Add(new ProjectileLifecycleApplySystem());
            badRoot.Add(new DamageEffectSystem());
            badRoot.Add(new DamageResolveSystem());
            badRoot.Add(new EffectLifecycleSystem());
            for (var i = 0; i < 4; i++)
                badRoot.Update(new UpdateTick(.6f, .6f * (i + 1)));
            Check.That(badStore.Query<ProjectileExpiredEvent>().Count == 1
                        && badStore.Query<ProjectileData>().Count == 0
                        && badStore.Query<DamageRequest>().Count == 0
                        && AttributeHelper.GetCurrent(badTarget, AttributeHelper.Health) >= 100f,
                $"non-finite projectile speed ({badSpeed}) expires cleanly without throwing or damage");
        }

        // 极小弹速导致乘法溢出时，时限被钳制到有限上限 600 秒且不抛异常
        var tinyStore = new EntityStore();
        var (tinyCaster, tinyTarget, _, _, _) = Battlefield(tinyStore, enemyAAt: 100f, enemyBAt: 400f);
        var tinyAbility = Build(tinyStore, AbilityPreset.ProjectileDamage("ex-proj-tiny-speed", 12f,
                DamageType.Magical, 0f, 1000f, ProjectileTrajectoryType.Tracking, 500f)
            .BaseValue(AbilityHelper.ProjectileSpeed, 1e-38f));
        Trigger(tinyStore, tinyAbility, tinyCaster, tinyTarget);
        var tinyRoot = new SystemRoot(tinyStore);
        tinyRoot.Add(new ProjectileSystem());
        tinyRoot.Add(new ProjectileLifecycleApplySystem());
        tinyRoot.Update(new UpdateTick(.1f, .1f));
        var tinyLifetime = tinyStore.Query<ProjectileLifetime>().Entities.Single()
            .GetComponent<ProjectileLifetime>().maxLifetime;
        Check.Near(tinyLifetime, 600f, "overflowing lifetime clamps to finite max bound");
        Check.That(tinyStore.Query<ProjectileData>().Count == 1
                    && tinyStore.Query<ProjectileExpiredEvent>().Count == 0,
            "tiny projectile speed clamps lifetime to finite bound without creation throw");

        // 公式 min 参数低于 1 秒时仍保证至少 1 秒兜底
        var minSpec = EffectValueSpec.Formula(EffectFormulaIds.AbilityProjectileLifetime,
            parameters: new Dictionary<string, float> { ["min"] = 0.5f });
        var minLifetime = EffectFormulaRegistry.Resolve(
            zeroSpeedCaster, zeroSpeedAbility, zeroSpeedTarget, zeroSpeedStore.CreateEntity(), minSpec, 0f);
        Check.Near(minLifetime, 1f, "projectile lifetime min parameter cannot go below 1 second");

        // 未知公式配置错误继续抛出，不被当成 0 上限静默变成无限飞行
        var brokenStore = new EntityStore();
        var brokenCaster = brokenStore.CreateEntity();
        var brokenAbility = brokenStore.CreateEntity();
        var brokenEffect = brokenStore.CreateEntity(
            new EffectSource { caster = brokenCaster, ability = brokenAbility },
            new EffectTargetInfo { targetX = 1000f, targetY = 0f },
            new Position(0f, 0f, 0f),
            new ProjectileData
            {
                trajectoryType = ProjectileTrajectoryType.Linear,
                speed = 100f,
                speedValue = EffectValueSpec.Constant(100f),
                maxDistanceValue = EffectValueSpec.Formula("missing.projectile.formula")
            },
            new ProjectileRuntimeState { phase = ProjectileLifecyclePhase.PendingStart });
        brokenEffect.AddTag<EffectPendingTag>();
        var brokenRoot = new SystemRoot(brokenStore);
        brokenRoot.Add(new ProjectileSystem());
        var configThrew = false;
        try
        {
            brokenRoot.Update(new UpdateTick(.1f, .1f));
        }
        catch (InvalidOperationException)
        {
            configThrew = true;
        }
        Check.That(configThrew, "unknown projectile formula propagates instead of silently removing limits");

        // 无 ProjectileLifetime 的旧式 Linear：maxDistance 公式算出非有限值时直接过期回收，避免无限飞行
        var nanMaxStore = new EntityStore();
        var nanMaxCaster = nanMaxStore.CreateEntity();
        var nanMaxAbility = nanMaxStore.CreateEntity();
        AbilityHelper.SetBaseValue(nanMaxAbility, AbilityHelper.Width, float.NaN);
        var nanMaxEffect = nanMaxStore.CreateEntity(
            new EffectSource { caster = nanMaxCaster, ability = nanMaxAbility },
            new EffectTargetInfo { targetX = 1000f, targetY = 0f },
            new Position(0f, 0f, 0f),
            new ProjectileData
            {
                trajectoryType = ProjectileTrajectoryType.Linear,
                speed = 100f,
                speedValue = EffectValueSpec.Constant(100f),
                maxDistanceValue = EffectValueSpec.Stat(AbilityHelper.Width)
            },
            new ProjectileRuntimeState { phase = ProjectileLifecyclePhase.PendingStart });
        nanMaxEffect.AddTag<EffectPendingTag>();
        var nanMaxRoot = new SystemRoot(nanMaxStore);
        nanMaxRoot.Add(new ProjectileSystem());
        nanMaxRoot.Add(new ProjectileLifecycleApplySystem());
        nanMaxRoot.Add(new EffectLifecycleSystem());
        nanMaxRoot.Update(new UpdateTick(.1f, .1f));
        Check.That(nanMaxStore.Query<ProjectileExpiredEvent>().Count == 1
                    && nanMaxStore.Query<ProjectileData>().Count == 0,
            "non-finite maxDistance expires legacy linear projectile instead of unlimited flight");

        // 近距离追踪目标：非有限 maxDistance 仍优先过期，不得因同帧到达触发命中伤害
        var nearStore = new EntityStore();
        var nearCaster = nearStore.CreateEntity(new Position(0f, 0f, 0f));
        var nearTarget = nearStore.CreateEntity(new Position(20f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(nearTarget, AttributeHelper.Health, 100f);
        var nearAbility = nearStore.CreateEntity();
        AbilityHelper.SetBaseValue(nearAbility, AbilityHelper.Width, float.NaN);
        var nearArrive = EffectChainBuilder.Chain()
            .Damage(AbilityValue.Constant(50f), DamageType.Magical, DamageSrc.Skill)
            .Build();
        var nearEffect = nearStore.CreateEntity(
            new EffectSource { caster = nearCaster, ability = nearAbility },
            new EffectTargetInfo { targetUnit = nearTarget, targetX = 20f, targetY = 0f },
            new Position(0f, 0f, 0f),
            new ProjectileData
            {
                trajectoryType = ProjectileTrajectoryType.Tracking,
                speed = 100f,
                speedValue = EffectValueSpec.Constant(100f),
                arrivalThreshold = 30f,
                maxDistanceValue = EffectValueSpec.Stat(AbilityHelper.Width),
                arriveEffect = nearArrive
            },
            new ProjectileRuntimeState { phase = ProjectileLifecyclePhase.PendingStart });
        nearEffect.AddTag<EffectPendingTag>();
        var nearRoot = new SystemRoot(nearStore);
        nearRoot.Add(new ProjectileSystem());
        nearRoot.Add(new ProjectileLifecycleApplySystem());
        nearRoot.Add(new DamageEffectSystem());
        nearRoot.Add(new DamageResolveSystem());
        nearRoot.Add(new EffectLifecycleSystem());
        nearRoot.Update(new UpdateTick(.1f, .1f));
        Check.That(nearStore.Query<ProjectileExpiredEvent>().Count == 1
                    && nearStore.Query<DamageRequest>().Count == 0
                    && nearStore.Query<ProjectileData>().Count == 0
                    && AttributeHelper.GetCurrent(nearTarget, AttributeHelper.Health) >= 100f,
            "non-finite maxDistance expires tracking projectile before same-frame arrival damage");

        // 共享视觉模板：首帧过期不得销毁模板，后续合法弹道仍能克隆模板视觉
        var templateStore = new EntityStore();
        var template = templateStore.CreateEntity(new EffectBase
        {
            model = "template.mdl",
            sizeScale = 1f,
            speed = 1f,
            visible = true,
            alpha = 255,
            red = 255,
            green = 255,
            blue = 255,
            effectType = EffectType.Position
        });
        var templateCaster = templateStore.CreateEntity();
        var templateTarget = templateStore.CreateEntity(new Position(100f, 0f, 0f));
        var badTemplateAbility = templateStore.CreateEntity();
        AbilityHelper.SetBaseValue(badTemplateAbility, AbilityHelper.Width, float.NaN);
        var badTemplateEffect = templateStore.CreateEntity(
            new EffectSource { caster = templateCaster, ability = badTemplateAbility },
            new EffectTargetInfo { targetUnit = templateTarget, targetX = 100f, targetY = 0f },
            new Position(0f, 0f, 0f),
            new ProjectileData
            {
                trajectoryType = ProjectileTrajectoryType.Tracking,
                speed = 100f,
                speedValue = EffectValueSpec.Constant(100f),
                arrivalThreshold = 30f,
                maxDistanceValue = EffectValueSpec.Stat(AbilityHelper.Width),
                effectEntity = template
            },
            new ProjectileRuntimeState { phase = ProjectileLifecyclePhase.PendingStart });
        badTemplateEffect.AddTag<EffectPendingTag>();
        var templateRoot = new SystemRoot(templateStore);
        templateRoot.Add(new ProjectileSystem());
        templateRoot.Add(new ProjectileLifecycleApplySystem());
        templateRoot.Add(new EffectLifecycleSystem());
        templateRoot.Update(new UpdateTick(.1f, .1f));
        Check.That(!template.IsNull && !template.HasComponent<EffectDestroyRequest>()
                    && templateStore.Query<ProjectileExpiredEvent>().Count == 1,
            "first-frame expiry does not destroy shared projectile visual template");

        var goodAbility = templateStore.CreateEntity();
        AbilityHelper.SetBaseValue(goodAbility, AbilityHelper.Range, 500f);
        AbilityHelper.SetBaseValue(goodAbility, AbilityHelper.ProjectileSpeed, 100f);
        var goodEffect = templateStore.CreateEntity(
            new EffectSource { caster = templateCaster, ability = goodAbility },
            new EffectTargetInfo { targetUnit = templateTarget, targetX = 100f, targetY = 0f },
            new Position(0f, 0f, 0f),
            new ProjectileData
            {
                trajectoryType = ProjectileTrajectoryType.Tracking,
                speed = 100f,
                speedValue = EffectValueSpec.Constant(100f),
                arrivalThreshold = 30f,
                effectEntity = template
            },
            new ProjectileRuntimeState { phase = ProjectileLifecyclePhase.PendingStart });
        goodEffect.AddTag<EffectPendingTag>();
        templateRoot.Update(new UpdateTick(.05f, .2f));
        var goodVisual = goodEffect.GetComponent<ProjectileData>().effectEntity;
        Check.That(!goodVisual.IsNull && goodVisual != template
                    && goodVisual.TryGetComponent<ProjectileVisualOwner>(out var visualOwner)
                    && visualOwner.projectile == goodEffect
                    && goodVisual.GetComponent<EffectBase>().model == "template.mdl"
                    && !template.HasComponent<EffectDestroyRequest>(),
            "subsequent projectile still clones shared visual template after first-frame expiry");

        // 追加 OnEffect 合并在同一效果链内：原伤害与追加治疗都执行
        var mergeStore = new EntityStore();
        var (mergeCaster, mergeTarget, _, _, _) = Battlefield(mergeStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(mergeTarget, AttributeHelper.Health, 100f);
        var mergeAbility = Build(mergeStore, AbilityPreset.SingleTargetDamage("ex-merge-run", 10f,
                DamageType.Magical, 500f)
            .OnEffect(e => e.Heal(AbilityValue.Constant(5f))));
        Trigger(mergeStore, mergeAbility, mergeCaster, mergeTarget);
        var mergeRoot = new SystemRoot(mergeStore);
        mergeRoot.Add(new DamageEffectSystem());
        mergeRoot.Add(new DamageResolveSystem());
        mergeRoot.Add(new HealEffectSystem());
        mergeRoot.Add(new HealResolveSystem());
        mergeRoot.Update(new UpdateTick(.02f, .02f));
        Check.Near(AttributeHelper.GetCurrent(mergeTarget, AttributeHelper.Health), 95f,
            "merged OnEffect executes preset damage and appended heal");

        // 等级成长：覆盖 DamageAmount 的 LevelValue 后，结算按等级后的属性值计算伤害
        var scaleStore = new EntityStore();
        var (scaleCaster, scaleTarget, _, _, _) = Battlefield(scaleStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(scaleTarget, AttributeHelper.Health, 100f);
        var scaleAbility = Build(scaleStore, AbilityPreset.SingleTargetDamage("ex-scale", 10f,
                DamageType.Magical, 500f)
            .BaseValue(AbilityHelper.DamageAmount, LevelValue.PerLevel(10f, 5f)), level: 2);
        Trigger(scaleStore, scaleAbility, scaleCaster, scaleTarget);
        var scaleRoot = new SystemRoot(scaleStore);
        scaleRoot.Add(new DamageEffectSystem());
        scaleRoot.Add(new DamageResolveSystem());
        scaleRoot.Update(new UpdateTick(.02f, .02f));
        Check.Near(AttributeHelper.GetCurrent(scaleTarget, AttributeHelper.Health), 85f,
            "preset damage scales with overridden ability level value");

        // 旧直接挂 ApplyBuffData 的兼容路径：仅填 duration/value 时仍作为兜底生效
        var legacyStore = new EntityStore();
        var legacyTarget = Unit(legacyStore, 0f);
        AttributeHelper.GetOrCreateAttr(legacyTarget, AttributeHelper.Health, 100f);
        var legacyCaster = Unit(legacyStore, 0f);
        var legacyEffect = legacyStore.CreateEntity(
            new EffectSource { caster = legacyCaster },
            new EffectTargetInfo { targetUnit = legacyTarget },
            new ApplyBuffData
            {
                buffId = "legacy-buff",
                duration = 3f,
                attrTypeId = AttributeHelper.AttackDamage,
                modifyType = ModifyType.Flat,
                value = 12f,
                refreshBehavior = BuffRefreshBehavior.RefreshDuration
            });
        legacyEffect.AddTag<EffectPendingTag>();
        var legacyRoot = new SystemRoot(legacyStore);
        legacyRoot.Add(new BuffEffectSystem());
        legacyRoot.Add(new BuffApplyResolveSystem());
        legacyRoot.Add(new AttrCalculationSystem());
        legacyRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(BuffHelper.HasBuff(legacyTarget, "legacy-buff")
                    && BuffHelper.GetBuffRemainingTime(legacyTarget, "legacy-buff") > 2.9f
                    && MathF.Abs(AttributeHelper.GetFinalValue(legacyTarget, AttributeHelper.AttackDamage) - 12f) < 0.01f,
            "direct ApplyBuffData duration/value fallback remains effective");
    }

    private static void ControlDotExecution()
    {
        foreach (var kv in new (ControlKind kind, int attr)[]
                 {
                     (ControlKind.Stun, AttributeHelper.Stun),
                     (ControlKind.Root, AttributeHelper.Root),
                     (ControlKind.Silence, AttributeHelper.Silence),
                     (ControlKind.Disarm, AttributeHelper.NoAttack)
                 })
        {
            var store = new EntityStore();
            var (caster, target, _, _, _) = Battlefield(store, enemyAAt: 100f, enemyBAt: 400f);
            var ability = Build(store, AbilityPreset.UnitControl($"ex-{kv.kind}", kv.kind, 2f, 500f));
            var root = new SystemRoot(store);
            root.Add(new BuffEffectSystem());
            root.Add(new BuffApplyResolveSystem());
            root.Add(new AttrCalculationSystem());
            root.Add(new ControlStateTransitionSystem());
            Trigger(store, ability, caster, target);
            root.Update(new UpdateTick(.02f, .02f));
            root.Update(new UpdateTick(.02f, .04f));
            var buffId = $"ex-{kv.kind}:{kv.kind.ToString().ToLowerInvariant()}";
            Check.That(BuffHelper.HasBuff(target, buffId)
                        && ControlHelper.GetEffectiveValue(target, kv.attr) > 0f,
                $"control preset applies {kv.kind} buff and effective value");
            if (kv.kind == ControlKind.Stun)
            {
                var hasPause = false;
                store.Query<ControlStateNativeRequest>().ForEachEntity((ref ControlStateNativeRequest req, Entity _) =>
                {
                    if (req.controlType == ControlType.Pause && req.entered && req.unit == target)
                        hasPause = true;
                });
                Check.That(hasPause, "stun preset control reaches Pause native request");
            }
        }

        // DoT：周期 Buff 产出 DealDamage 伤害
        var dotStore = new EntityStore();
        var (dotCaster, dotTarget, _, _, _) = Battlefield(dotStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(dotTarget, AttributeHelper.Health, 100f);
        var dotAbility = Build(dotStore, AbilityPreset.DamageOverTime("ex-dot", 1f, 5f, 0.1f, 500f));
        var dotRoot = new SystemRoot(dotStore);
        dotRoot.Add(new BuffEffectSystem());
        dotRoot.Add(new BuffApplyResolveSystem());
        dotRoot.Add(new DurationSystem());
        dotRoot.Add(new BuffTickSystem());
        dotRoot.Add(new DamageResolveSystem());
        Trigger(dotStore, dotAbility, dotCaster, dotTarget);
        for (var i = 0; i < 6; i++)
            dotRoot.Update(new UpdateTick(.05f, .05f * (i + 1)));
        Check.That(AttributeHelper.GetCurrent(dotTarget, AttributeHelper.Health) < 100f
                    && BuffHelper.HasBuff(dotTarget, "ex-dot:dot"),
            $"dot preset ticks DealDamage (hp={AttributeHelper.GetCurrent(dotTarget, AttributeHelper.Health):F1})");

        // 引导伤害：OnChannelTick 区域伤害
        var chanStore = new EntityStore();
        var (chanCaster, chanTarget, _, _, _) = Battlefield(chanStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(chanTarget, AttributeHelper.Health, 100f);
        var chanAbility = Build(chanStore, AbilityPreset.ChanneledDamage("ex-chan", 1f, 0.2f, 40f,
            DamageType.Magical, 500f, radius: 100f));
        var chanRoot = new SystemRoot(chanStore);
        chanRoot.Add(new SpatialGridSystem());
        chanRoot.Add(new AreaSearchSystem());
        chanRoot.Add(new DamageEffectSystem());
        chanRoot.Add(new DamageResolveSystem());
        AbilityEffectHelper.TriggerBehaviorEffect(chanCaster, chanAbility,
            AbilityBehaviorTrigger.OnChannelTick, default, 100f, 0f);
        chanRoot.Update(new UpdateTick(.02f, .02f));
        Check.Near(AttributeHelper.GetCurrent(chanTarget, AttributeHelper.Health), 60f,
            "channeled preset tick applies area damage");

        // 引导单体（radius=0）：Unit 目标 OnChannelTick 伤害
        var chanSingleStore = new EntityStore();
        var (chanSingleCaster, chanSingleTarget, _, _, _) = Battlefield(chanSingleStore, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.SetCurrent(chanSingleTarget, AttributeHelper.Health, 100f);
        var chanSingleAbility = Build(chanSingleStore, AbilityPreset.ChanneledDamage("ex-chan-s", 1f, 0.2f, 40f,
            DamageType.Magical, 500f));
        var chanSingleRoot = new SystemRoot(chanSingleStore);
        chanSingleRoot.Add(new DamageEffectSystem());
        chanSingleRoot.Add(new DamageResolveSystem());
        AbilityEffectHelper.TriggerBehaviorEffect(chanSingleCaster, chanSingleAbility,
            AbilityBehaviorTrigger.OnChannelTick, chanSingleTarget);
        chanSingleRoot.Update(new UpdateTick(.02f, .02f));
        Check.Near(AttributeHelper.GetCurrent(chanSingleTarget, AttributeHelper.Health), 60f,
            "channeled preset without radius deals single target tick damage");

        // SelfBuff 通过正常 CastRequest（Self 目标）绑定施法者自身：显式传入其他单位也不受影响、不走位
        var selfStore = new EntityStore();
        var selfCaster = selfStore.CreateEntity(new Position(100f, 100f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(selfCaster, AttributeHelper.Health, 100f);
        AttributeHelper.GetOrCreateAttr(selfCaster, AttributeHelper.AttackDamage, 10f);
        var selfOther = selfStore.CreateEntity(new Position(1000f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(selfOther, AttributeHelper.Health, 100f);
        AttributeHelper.GetOrCreateAttr(selfOther, AttributeHelper.AttackDamage, 10f);
        var selfAbility = Build(selfStore, AbilityPreset.SelfBuff("ex-self-cast", "self-buff-cast", 1f,
            AttributeHelper.AttackDamage, ModifyType.Flat, 10f));
        var selfRoot = new SystemRoot(selfStore);
        selfRoot.Add(new CastRequestSystem());
        selfRoot.Add(new CastingSystem());
        selfRoot.Add(new BuffEffectSystem());
        selfRoot.Add(new BuffApplyResolveSystem());
        selfRoot.Add(new AttrCalculationSystem());
        selfCaster.AddComponent(new CastRequest
        {
            ability = selfAbility,
            targetUnit = selfOther,
            targetX = 1000f,
            targetY = 0f
        });
        for (var i = 0; i < 4; i++)
            selfRoot.Update(new UpdateTick(.02f, .02f * (i + 1)));
        var selfStarted = selfStore.Query<CastStartedEvent>().Entities.Single().GetComponent<CastStartedEvent>();
        Check.That(selfStarted.targetUnit == selfCaster
                    && !selfCaster.HasComponent<MoveCommand>()
                    && !selfCaster.HasComponent<MoveContinuation>()
                    && BuffHelper.HasBuff(selfCaster, "self-buff-cast")
                    && !BuffHelper.HasBuff(selfOther, "self-buff-cast")
                    && MathF.Abs(AttributeHelper.GetFinalValue(selfCaster, AttributeHelper.AttackDamage) - 20f) < 0.01f
                    && MathF.Abs(AttributeHelper.GetFinalValue(selfOther, AttributeHelper.AttackDamage) - 10f) < 0.01f,
            "SelfBuff ignores passed target unit, stays in place and buffs only caster");
    }

    private static void PolymorphChainPassiveExecution()
    {
        // 变形组合：缴械/沉默+变形/减速，到期自动清理 UnitFormState
        var store = new EntityStore();
        var (caster, target, _, _, _) = Battlefield(store, enemyAAt: 100f, enemyBAt: 400f);
        AttributeHelper.GetOrCreateAttr(target, AttributeHelper.MoveSpeed, 100f);
        var polyAbility = Build(store, AbilityPreset.Polymorph("ex-poly", "sheep.mdl", "base.mdl", 0.3f, 0.3f, 500f));
        var root = new SystemRoot(store);
        root.Add(new BuffEffectSystem());
        root.Add(new BuffApplyResolveSystem());
        root.Add(new UnitFormEffectSystem());
        root.Add(new AttrCalculationSystem());
        root.Add(new UnitFormLifecycleSystem());
        root.Add(new DurationSystem());
        root.Add(new BuffDurationSystem());
        root.Add(new BuffExpireSystem());
        Trigger(store, polyAbility, caster, target);
        root.Update(new UpdateTick(.02f, .02f));
        root.Update(new UpdateTick(.02f, .04f));
        Check.That(target.TryGetComponent<UnitFormState>(out var form)
                    && form.model == "sheep.mdl" && form.restoreModel == "base.mdl"
                    && form.tiedToSource && BuffHelper.HasBuff(target, "ex-poly:form"),
            "polymorph buff writes UnitFormState sourced from form buff");
        var hasDisarm = BuffHelper.HasBuff(target, "ex-poly:disarm");
        var hasSlow = BuffHelper.HasBuff(target, "ex-poly:slow");
        Check.That(hasDisarm && hasSlow
                    && ControlHelper.GetEffectiveValue(target, AttributeHelper.Silence) > 0f
                    && ControlHelper.GetEffectiveValue(target, AttributeHelper.NoAttack) > 0f,
            $"polymorph applies disarm, silence and slow buffs (disarm={hasDisarm} slow={hasSlow})");
        Check.Near(AttributeHelper.GetFinalValue(target, AttributeHelper.MoveSpeed), 70f,
            "polymorph slow buff reduces MoveSpeed");
        for (var i = 0; i < 10; i++)
            root.Update(new UpdateTick(.1f, .1f * (i + 1)));
        Check.That(!target.HasComponent<UnitFormState>()
                    && !BuffHelper.HasBuff(target, "ex-poly:form")
                    && !BuffHelper.HasBuff(target, "ex-poly:disarm")
                    && !BuffHelper.HasBuff(target, "ex-poly:slow"),
            "polymorph expiration removes form state and buffs");
        Check.Near(AttributeHelper.GetFinalValue(target, AttributeHelper.MoveSpeed), 100f,
            "polymorph expiration restores MoveSpeed");

        // ReplaceIfLonger 被更长变形拒绝时不得改写当前模型；确实替换时更新，驱散后恢复
        var polyLong = Build(store, AbilityPreset.Polymorph("ex-poly", "long.mdl", "base.mdl", 2f, 0.3f, 500f));
        var polyShort = Build(store, AbilityPreset.Polymorph("ex-poly", "short.mdl", "base.mdl", 0.5f, 0.3f, 500f));
        Trigger(store, polyLong, caster, target);
        root.Update(new UpdateTick(.02f, 2.02f));
        root.Update(new UpdateTick(.02f, 2.04f));
        Check.That(target.GetComponent<UnitFormState>().model == "long.mdl", "long polymorph applies its model");
        Trigger(store, polyShort, caster, target);
        root.Update(new UpdateTick(.02f, 2.06f));
        root.Update(new UpdateTick(.02f, 2.08f));
        Check.That(target.GetComponent<UnitFormState>().model == "long.mdl",
            "shorter polymorph rejected by ReplaceIfLonger keeps current model");
        BuffHelper.RemoveBuff(target, "ex-poly:form");
        root.Update(new UpdateTick(.02f, 2.10f));
        Check.That(!target.HasComponent<UnitFormState>(),
            "dispel form buff clears UnitFormState via lifecycle");
        BuffHelper.RemoveBuff(target, "ex-poly:disarm");
        BuffHelper.RemoveBuff(target, "ex-poly:slow");
        root.Update(new UpdateTick(.02f, 2.12f));
        Trigger(store, polyShort, caster, target);
        root.Update(new UpdateTick(.02f, 2.14f));
        root.Update(new UpdateTick(.02f, 2.16f));
        Check.That(target.GetComponent<UnitFormState>().model == "short.mdl", "short polymorph applies its model");
        Trigger(store, polyLong, caster, target);
        root.Update(new UpdateTick(.02f, 2.18f));
        root.Update(new UpdateTick(.02f, 2.20f));
        Check.That(target.GetComponent<UnitFormState>().model == "long.mdl",
            "longer polymorph replaces shorter form and updates model");
        BuffHelper.RemoveBuff(target, "ex-poly:form");
        BuffHelper.RemoveBuff(target, "ex-poly:disarm");
        BuffHelper.RemoveBuff(target, "ex-poly:slow");
        root.Update(new UpdateTick(.02f, 2.22f));
        Check.That(!target.HasComponent<UnitFormState>(), "replaced form cleans up after removal");

        // 同帧长短竞争（短后长与长后短）：只允许本次请求实际新建/替换的 Buff 绑定模型
        foreach (var shortFirst in new[] { true, false })
        {
            var raceStore = new EntityStore();
            var (raceCaster, raceTarget, _, _, _) = Battlefield(raceStore, enemyAAt: 100f, enemyBAt: 400f);
            var shortAbility = Build(raceStore, AbilityPreset.Polymorph("ex-race",
                "race-short.mdl", "base.mdl", 0.5f, 0.2f, 500f));
            var longAbility = Build(raceStore, AbilityPreset.Polymorph("ex-race",
                "race-long.mdl", "base.mdl", 2f, 0.2f, 500f));
            var raceRoot = PolymorphRoot(raceStore);
            Trigger(raceStore, shortFirst ? shortAbility : longAbility, raceCaster, raceTarget);
            Trigger(raceStore, shortFirst ? longAbility : shortAbility, raceCaster, raceTarget);
            raceRoot.Update(new UpdateTick(.02f, .02f));
            Check.That(raceTarget.GetComponent<UnitFormState>().model == "race-long.mdl",
                $"same-tick polymorph race keeps long model (shortFirst={shortFirst})");
        }

        // 跨帧：长变形 A 的 Buff 仍有效但模型被其他来源 B 覆盖，被 ReplaceIfLonger 拒绝的短 A 不得覆盖 B
        var crossStore = new EntityStore();
        var (crossCaster, crossTarget, _, _, _) = Battlefield(crossStore, enemyAAt: 100f, enemyBAt: 400f);
        var longA = Build(crossStore, AbilityPreset.Polymorph("ex-cross-a", "cross-a.mdl", "base.mdl", 2f, 0.2f, 500f));
        var shortA = Build(crossStore, AbilityPreset.Polymorph("ex-cross-a", "cross-a-short.mdl", "base.mdl", 0.5f, 0.2f, 500f));
        var otherB = Build(crossStore, AbilityPreset.Polymorph("ex-cross-b", "cross-b.mdl", "base.mdl", 2f, 0.2f, 500f));
        var crossRoot = PolymorphRoot(crossStore);
        Trigger(crossStore, longA, crossCaster, crossTarget);
        crossRoot.Update(new UpdateTick(.02f, .02f));
        Trigger(crossStore, otherB, crossCaster, crossTarget);
        crossRoot.Update(new UpdateTick(.02f, .04f));
        Check.That(crossTarget.GetComponent<UnitFormState>().model == "cross-b.mdl", "other source overrides model");
        Trigger(crossStore, shortA, crossCaster, crossTarget);
        crossRoot.Update(new UpdateTick(.02f, .06f));
        Check.That(crossTarget.GetComponent<UnitFormState>().model == "cross-b.mdl",
            "rejected short polymorph does not overwrite model from another source");

        // 同名不同属性的 Buff：形态只绑定 (buffId, attrTypeId) 对应且由本次效果产生的 Silence Buff
        var dupStore = new EntityStore();
        var (dupCaster, dupTarget, _, _, _) = Battlefield(dupStore, enemyAAt: 100f, enemyBAt: 400f);
        var moveBuff = BuffHelper.ApplyBuff(dupStore, dupTarget, dupTarget, new BuffSpec(
            buffId: "ex-dup:form", icon: null, attrTypeId: AttributeHelper.MoveSpeed,
            modifyType: ModifyType.Flat, value: 0f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff));
        var dupAbility = Build(dupStore, AbilityPreset.Polymorph("ex-dup", "dup-model.mdl", "base.mdl", 1f, 0.2f, 500f));
        var dupRoot = PolymorphRoot(dupStore);
        Trigger(dupStore, dupAbility, dupCaster, dupTarget);
        dupRoot.Update(new UpdateTick(.02f, .02f));
        var silenceBuff = BuffHelper.FindBuffOnAttr(dupTarget, "ex-dup:form", AttributeHelper.Silence);
        Check.That(!silenceBuff.IsNull && silenceBuff != moveBuff
                    && dupTarget.GetComponent<UnitFormState>().source == silenceBuff,
            "unit form binds to (buffId, attrTypeId) silence buff, not same-name move buff");
        silenceBuff.DeleteEntity();
        dupRoot.Update(new UpdateTick(.02f, .04f));
        Check.That(!dupTarget.HasComponent<UnitFormState>()
                    && !moveBuff.IsNull && BuffHelper.HasBuff(dupTarget, "ex-dup:form"),
            "removing silence buff clears form while unrelated same-name buff remains");

        // 闪电链预设：跳数/衰减/颜色与连线请求
        var chainStore = new EntityStore();
        var p0 = Player(chainStore, 0);
        var p1 = Player(chainStore, 1);
        PlayerNative[] players = [p0, p1];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(p0, p1, false);
        var chainCaster = Owned(chainStore, p0, 0f);
        var chainT1 = Owned(chainStore, p1, 20f);
        var chainT2 = Owned(chainStore, p1, 30f);
        var chainT3 = Owned(chainStore, p1, 40f);
        var chainAbility = Build(chainStore, AbilityPreset.ChainLightning("ex-chain", 100f, DamageType.Magical,
            3, 0.5f, 100f, 500f, lightningCode: "CLPB", lightningDuration: 0.3f,
            lightningRed: 1f, lightningGreen: 0.25f, lightningBlue: 0.5f, lightningAlpha: 0.75f));
        Trigger(chainStore, chainAbility, chainCaster, chainT1);
        var chainRoot = new SystemRoot(chainStore);
        chainRoot.Add(new SpatialGridSystem());
        chainRoot.Add(new ChainLightningEffectSystem());
        chainRoot.Update(new UpdateTick(.02f, .02f));
        var chainDamages = chainStore.Query<DamageRequest>().Entities
            .Select(e => e.GetComponent<DamageRequest>())
            .ToDictionary(r => r.target.GetComponent<Position>().x, r => r.damage.damage);
        Check.That(chainDamages.Count == 3
                    && MathF.Abs(chainDamages[20f] - 100f) < 0.01f
                    && MathF.Abs(chainDamages[30f] - 50f) < 0.01f
                    && MathF.Abs(chainDamages[40f] - 25f) < 0.01f,
            "chain preset applies decayed jump damage");
        var visuals = chainStore.Query<LightningVisualRequest>().Entities
            .Select(e => e.GetComponent<LightningVisualRequest>()).ToList();
        Check.That(visuals.Count == 3 && visuals.All(v => v.codeName == "CLPB"
                        && MathF.Abs(v.green - 0.25f) < 0.001f
                        && MathF.Abs(v.blue - 0.5f) < 0.001f
                        && MathF.Abs(v.alpha - 0.75f) < 0.001f),
            "chain preset forwards lightning color to visual requests");

        // 手工构造未填颜色字段的旧闪电链数据：保持默认白色而非透明
        var manualChainStore = new EntityStore();
        var mp0 = Player(manualChainStore, 0);
        var mp1 = Player(manualChainStore, 1);
        PlayerNative[] manualPlayers = [mp0, mp1];
        PlayerHelper.InitializePlayers(ref manualPlayers);
        PlayerHelper.SetAlliance(mp0, mp1, false);
        var manualCaster = Owned(manualChainStore, mp0, 0f);
        var manualTarget = Owned(manualChainStore, mp1, 20f);
        var manualEffect = manualChainStore.CreateEntity(
            new EffectSource { caster = manualCaster },
            new EffectTargetInfo { targetUnit = manualTarget },
            new ChainLightningEffectData
            {
                damageValue = EffectValueSpec.Constant(10f),
                fallbackDamage = 10f,
                maxJumps = 1,
                decay = 0.5f,
                fallbackRadius = 100f,
                lightningCode = "CLPB",
                lightningDuration = 0.2f
            });
        manualEffect.AddTag<EffectPendingTag>();
        var manualChainRoot = new SystemRoot(manualChainStore);
        manualChainRoot.Add(new ChainLightningEffectSystem());
        manualChainRoot.Update(new UpdateTick(.02f, .02f));
        var manualVisual = manualChainStore.Query<LightningVisualRequest>().Entities.Single()
            .GetComponent<LightningVisualRequest>();
        Check.That(MathF.Abs(manualVisual.red - 1f) < 0.001f
                    && MathF.Abs(manualVisual.green - 1f) < 0.001f
                    && MathF.Abs(manualVisual.blue - 1f) < 0.001f
                    && MathF.Abs(manualVisual.alpha - 1f) < 0.001f,
            "manual chain data without color falls back to white");

        // 被动属性：挂载技能槽后按属性贡献层生效
        var passiveStore = new EntityStore();
        var passiveUnit = passiveStore.CreateEntity(new AbilitySlotContainer { maxSlots = 1 });
        AttributeHelper.GetOrCreateAttr(passiveUnit, AttributeHelper.AttackDamage, 10f);
        var passiveAbility = passiveStore.CreateEntity();
        AbilityPreset.PassiveAttribute("ex-passive", AttributeHelper.AttackDamage, ModifyType.Flat, 15f)
            .BuildTo(passiveAbility, 1);
        AbilitySlotHelper.AttachAbilityToSlot(passiveUnit, passiveAbility, 0);
        var passiveRoot = new SystemRoot(passiveStore);
        passiveRoot.Add(new AbilityAttributeApplySystem());
        passiveRoot.Add(new AttrCalculationSystem());
        passiveRoot.Update(new UpdateTick(.02f, .02f));
        Check.Near(AttributeHelper.GetFinalValue(passiveUnit, AttributeHelper.AttackDamage), 25f,
            "passive attribute preset applies contribution once attached to slot");
    }

    private static void AttackForms()
    {
        // 近战：直接产生 DamageRequest
        var store = new EntityStore();
        var meleeAttacker = Unit(store, 0f);
        var meleeTarget = Unit(store, 10f);
        AttackPreset.ApplyMelee(meleeAttacker, 40f, 100f);
        Check.That(AttackHelper.GetAttackType(meleeAttacker) == AttackType.Melee
                    && !meleeAttacker.HasComponent<AttackChainConfig>(), "melee preset writes melee state");
        Check.Near(AttributeHelper.GetFinalValue(meleeAttacker, AttributeHelper.AttackDamage), 40f,
            "melee preset updates final attack damage immediately when unmodified");
        Check.Near(AttributeHelper.GetFinalValue(meleeAttacker, AttributeHelper.AttackRange), 100f,
            "melee preset updates final attack range immediately when unmodified");

        // 已有修改器时切换形态，首击也按新基础值+修改器立即结算
        var modStore = new EntityStore();
        var modAttacker = Unit(modStore, 0f);
        var modTarget = Unit(modStore, 10f);
        var modSource = modStore.CreateEntity();
        AttributeHelper.GetOrCreateAttr(modAttacker, AttributeHelper.AttackDamage, 10f);
        ModifyHelper.AddModifierToUnit(modAttacker, AttributeHelper.AttackDamage, modSource, ModifyType.Flat, 15f);
        var modCalcRoot = new SystemRoot(modStore);
        modCalcRoot.Add(new AttrCalculationSystem());
        modCalcRoot.Update(new UpdateTick(.01f, .01f));
        Check.Near(AttributeHelper.GetFinalValue(modAttacker, AttributeHelper.AttackDamage), 25f,
            "fixture modifier applied before attack preset switch");
        AttackPreset.ApplyMelee(modAttacker, 40f, 100f, attackInterval: 0.5f);
        Check.Near(AttributeHelper.GetFinalValue(modAttacker, AttributeHelper.AttackDamage), 55f,
            "attack preset includes existing modifiers in immediate final value");
        Check.Near(AttributeHelper.GetFinalValue(modAttacker, AttributeHelper.AttackInterval), 0.5f,
            "attack preset writes attack interval attribute");
        modStore.CreateEntity(new UnitAttackedRequest { attacker = modAttacker, target = modTarget });
        var modAttackRoot = new SystemRoot(modStore);
        modAttackRoot.Add(new AttackSimulationSystem());
        modAttackRoot.Update(new UpdateTick(.01f, .02f));
        var modDamage = modStore.Query<DamageRequest>().Entities.Single().GetComponent<DamageRequest>();
        Check.Near(modDamage.damage.damage, 55f,
            "first hit after attack preset switch uses updated damage with modifiers");
        store.CreateEntity(new UnitAttackedRequest { attacker = meleeAttacker, target = meleeTarget });
        var meleeRoot = new SystemRoot(store);
        meleeRoot.Add(new AttackSimulationSystem());
        meleeRoot.Update(new UpdateTick(.01f, .01f));
        var meleeDamage = store.Query<DamageRequest>().Entities.Single().GetComponent<DamageRequest>();
        Check.That(meleeDamage.target == meleeTarget && MathF.Abs(meleeDamage.damage.damage - 40f) < 0.01f
                    && meleeDamage.damage.damageSrc == DamageSrc.Melee, "melee preset produces melee damage");

        // 远程：产生弹道并在到达后出伤
        var rangedStore = new EntityStore();
        var rangedAttacker = Unit(rangedStore, 0f);
        var rangedTarget = Unit(rangedStore, 100f);
        AttackPreset.ApplyRanged(rangedAttacker, 30f, 500f);
        rangedStore.CreateEntity(new UnitAttackedRequest { attacker = rangedAttacker, target = rangedTarget });
        var attackRoot = new SystemRoot(rangedStore);
        attackRoot.Add(new AttackSimulationSystem());
        attackRoot.Update(new UpdateTick(.01f, .01f));
        var projectileEntity = rangedStore.Query<AttackProjectileImpact>().Entities.Single();
        Check.Near(projectileEntity.GetComponent<AttackProjectileImpact>().damage, 30f, "ranged preset creates projectile");
        var flight = new SystemRoot(rangedStore);
        flight.Add(new ProjectileSystem());
        flight.Add(new ProjectileLifecycleApplySystem());
        flight.Add(new AttackProjectileImpactSystem());
        for (var i = 0; i < 20 && rangedStore.Query<DamageRequest>().Count == 0; i++)
            flight.Update(new UpdateTick(.02f, .05f + i * .02f));
        var rangedDamage = rangedStore.Query<DamageRequest>().Entities.Single().GetComponent<DamageRequest>();
        Check.That(rangedDamage.target == rangedTarget
                    && MathF.Abs(rangedDamage.damage.damage - 30f) < 0.01f
                    && rangedDamage.damage.damageSrc == DamageSrc.Ranged,
            "ranged preset projectile lands with ranged damage");

        // 闪电链：衰减连锁 + 重复应用幂等覆盖 + 切回近战移除连锁配置
        var chainStore = new EntityStore();
        var p0 = Player(chainStore, 0);
        var p1 = Player(chainStore, 1);
        PlayerNative[] players = [p0, p1];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(p0, p1, false);
        var chainAttacker = Owned(chainStore, p0, 0f);
        var chainFirst = Owned(chainStore, p1, 10f);
        var chainSecond = Owned(chainStore, p1, 40f);
        AttackPreset.ApplyChain(chainAttacker, 100f, 200f, maxJumps: 3, decay: 0.5f,
            lightningCode: "CLPB", lightningDuration: 0.4f);
        AttackPreset.ApplyChain(chainAttacker, 100f, 200f, maxJumps: 2, decay: 0.5f,
            lightningCode: "CLPB", lightningDuration: 0.4f);
        Check.That(chainStore.Query<AttackChainConfig>().Count == 1
                    && chainAttacker.GetComponent<AttackChainConfig>().maxJumps == 2,
            "repeated chain preset overwrites config idempotently");
        chainStore.CreateEntity(new UnitAttackedRequest { attacker = chainAttacker, target = chainFirst });
        var chainRoot = new SystemRoot(chainStore);
        chainRoot.Add(new SpatialGridSystem());
        chainRoot.Add(new AttackSimulationSystem());
        chainRoot.Update(new UpdateTick(.01f, .01f));
        var chainDamages = chainStore.Query<DamageRequest>().Entities
            .Select(e => e.GetComponent<DamageRequest>())
            .ToDictionary(r => r.target, r => r.damage.damage);
        Check.That(chainDamages.Count == 2
                    && MathF.Abs(chainDamages[chainFirst] - 100f) < 0.01f
                    && MathF.Abs(chainDamages[chainSecond] - 50f) < 0.01f,
            "chain attack preset produces decayed chain damage");
        AttackPreset.ApplyMelee(chainAttacker, 50f, 100f);
        Check.That(AttackHelper.GetAttackType(chainAttacker) == AttackType.Melee
                    && !chainAttacker.HasComponent<AttackChainConfig>(),
            "applying melee clears previous chain config");
    }

    /// <summary>构建 Polymorph 回归所需的技能/效果/Buff/形态清理系统链。</summary>
    private static SystemRoot PolymorphRoot(EntityStore store)
    {
        var root = new SystemRoot(store);
        root.Add(new BuffEffectSystem());
        root.Add(new BuffApplyResolveSystem());
        root.Add(new UnitFormEffectSystem());
        root.Add(new AttrCalculationSystem());
        root.Add(new UnitFormLifecycleSystem());
        root.Add(new DurationSystem());
        root.Add(new BuffDurationSystem());
        root.Add(new BuffExpireSystem());
        return root;
    }

    private static Entity Build(EntityStore store, AbilitySpecBuilder builder, int level = 1)
    {
        var ability = store.CreateEntity();
        builder.BuildTo(ability, level);
        return ability;
    }

    private static EffectSpec OnEffectSpec(Entity ability)
        => ability.GetComponent<AbilityBehaviorData>().behaviors
            .First(b => b.trigger == AbilityBehaviorTrigger.OnEffect && b.effect != null).effect!;

    private static EffectSpec ChannelTickSpec(Entity ability)
        => ability.GetComponent<AbilityBehaviorData>().behaviors
            .First(b => b.trigger == AbilityBehaviorTrigger.OnChannelTick && b.effect != null).effect!;

    private static void Trigger(EntityStore store, Entity ability, Entity caster, Entity target,
        float x = 0f, float y = 0f)
    {
        Check.That(AbilityEffectHelper.TriggerBehaviorEffect(caster, ability,
            AbilityBehaviorTrigger.OnEffect, target, x, y), "preset effect triggers through ability pipeline");
    }

    private static (Entity caster, Entity enemyA, Entity enemyB, PlayerNative p0, PlayerNative p1)
        Battlefield(EntityStore store, float enemyAAt, float enemyBAt)
    {
        var p0 = Player(store, 0);
        var p1 = Player(store, 1);
        PlayerNative[] players = [p0, p1];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(p0, p1, false);
        var caster = store.CreateEntity(new Position(0f, 0f, 0f),
            new UnitOwner { player = p0.getentity },
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(caster, AttributeHelper.Health, 100f);
        var enemyA = OwnedWithHealth(store, p1, enemyAAt);
        var enemyB = OwnedWithHealth(store, p1, enemyBAt);
        return (caster, enemyA, enemyB, p0, p1);
    }

    private static Entity OwnedWithHealth(EntityStore store, PlayerNative player, float x)
    {
        var unit = Owned(store, player, x);
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Health, 100f);
        return unit;
    }

    private static PlayerNative Player(EntityStore store, int index)
    {
        var entity = store.CreateEntity();
        var player = new PlayerNative { index = index, getentity = entity };
        entity.AddComponent(player);
        return player;
    }

    private static Entity Owned(EntityStore store, PlayerNative player, float x)
        => store.CreateEntity(new Position(x, 0f, 0f),
            new UnitOwner { player = player.getentity },
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });

    private static Entity Unit(EntityStore store, float x)
        => store.CreateEntity(new Position(x, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
}
