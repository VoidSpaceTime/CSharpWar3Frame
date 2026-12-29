using System.Reflection;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Src.Systems;
using War3Frame.Systems;
using War3Frame.Systems.Native;

namespace War3Frame.Regression;

/// <summary>验证原生战斗投影：眩晕视觉、Root 移速、闪电链 ECS/连线、变形模型与缴械映射。</summary>
internal static class NativeCombatProjectionRegression
{
    private const string Group = "native-combat";

    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new(Group, "STUN-visual-lifecycle", StunVisualLifecycle));
        tests.Add(new(Group, "STUN-native-attachment", StunNativeAttachment));
        tests.Add(new(Group, "ROOT-movespeed-projection", RootMoveSpeedProjection));
        tests.Add(new(Group, "CHAIN-lightning-ecs", ChainLightningEcs));
        tests.Add(new(Group, "CHAIN-attack-visual", ChainAttackVisual));
        tests.Add(new(Group, "LIGHTNING-native-lifecycle", LightningNativeLifecycle));
        tests.Add(new(Group, "POLYMORPH-form-projection", PolymorphFormProjection));
        tests.Add(new(Group, "DISARM-native-mapping", DisarmNativeMapping));
        tests.Add(new(Group, "ABILITY-native-projections", AbilityNativeProjections));
    }

    private static void StunVisualLifecycle()
    {
        var store = new EntityStore();
        ControlPresentationRegistry.Reset();
        ControlPresentationRegistry.Configure(ControlType.Stun, "stun.mdl", EffectAttachType.Head);
        var unit = store.CreateEntity();
        var source1 = store.CreateEntity();
        var source2 = store.CreateEntity();
        var root = new SystemRoot(store);
        root.Add(new AttrCalculationSystem());
        root.Add(new ControlStateTransitionSystem());

        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.Stun, source1, ModifyType.Flat, 1f);
        root.Update(new UpdateTick(.02f, .02f));
        Check.That(unit.TryGetComponent<ControlVisualAttachment>(out var attachment)
            && !attachment.effect.IsNull, "stun entry creates control visual attachment");
        var effect = attachment.effect;
        Check.That(effect.GetComponent<EffectBase>().model == "stun.mdl"
            && effect.GetComponent<EffectAttachment>().target == unit
            && effect.GetComponent<EffectAttachment>().attachType == EffectAttachType.Head,
            "stun visual uses configured model and target attachment");
        Check.That(!effect.HasComponent<EffectDestroyRequest>(), "stun visual remains while stun active");

        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.Stun, source2, ModifyType.Flat, 1f);
        root.Update(new UpdateTick(.02f, .04f));
        Check.That(store.Query<EffectBase>().Count == 1, "additional stun source does not duplicate visual");

        ModifyHelper.RemoveModifiersFromSource(source1);
        root.Update(new UpdateTick(.02f, .06f));
        Check.That(unit.HasComponent<ControlVisualAttachment>()
            && store.Query<EffectBase>().Count == 1, "visual remains while another stun source active");

        ModifyHelper.RemoveModifiersFromSource(source2);
        root.Update(new UpdateTick(.02f, .08f));
        Check.That(!unit.HasComponent<ControlVisualAttachment>()
            && effect.HasComponent<EffectDestroyRequest>()
            && store.Query<EffectBase>().Count == 1, "last stun source release requests visual destroy once");

        ControlPresentationRegistry.Reset();
        var missingStore = new EntityStore();
        var missingUnit = missingStore.CreateEntity();
        var missingSource = missingStore.CreateEntity();
        var missingRoot = new SystemRoot(missingStore);
        missingRoot.Add(new AttrCalculationSystem());
        missingRoot.Add(new ControlStateTransitionSystem());
        ModifyHelper.AddModifierToUnit(missingUnit, AttributeHelper.Stun, missingSource, ModifyType.Flat, 1f);
        missingRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(!missingUnit.HasComponent<ControlVisualAttachment>()
            && missingStore.Query<EffectBase>().Count == 0, "unconfigured stun visual creates no effect");

        // 单位销毁清理：附着特效实体收到销毁请求并移除状态。
        ControlPresentationRegistry.Configure(ControlType.Stun, "stun.mdl");
        var disposeStore = new EntityStore();
        var disposeUnit = disposeStore.CreateEntity(new UnitLifeState
        {
            isAlive = false,
            lifePhase = UnitLifecyclePhase.Disposing
        });
        var disposeSource = disposeStore.CreateEntity();
        var disposeRoot = new SystemRoot(disposeStore);
        disposeRoot.Add(new AttrCalculationSystem());
        disposeRoot.Add(new ControlStateTransitionSystem());
        ModifyHelper.AddModifierToUnit(disposeUnit, AttributeHelper.Stun, disposeSource, ModifyType.Flat, 1f);
        disposeRoot.Update(new UpdateTick(.02f, .02f));
        var disposeEffect = disposeUnit.GetComponent<ControlVisualAttachment>().effect;
        UnitHelper.CleanupFinalizeEntityDispose(disposeUnit);
        Check.That(disposeEffect.HasComponent<EffectDestroyRequest>(),
            "unit dispose destroys active stun visual");
        ControlPresentationRegistry.Reset();
    }

    private static void StunNativeAttachment()
    {
        var assembly = CompileNative(new[]
        {
            CompilationTest.Read("War3Frame/Src/Systems/Native/EffectNativeSystem.cs")
        }, EffectStubs);
        var nativeType = assembly.GetType("War3Frame.EffectNativeSystem")!;
        var recording = assembly.GetType("War3Frame.NativeRecording")!;
        var calls = (List<string>)recording.GetField("Calls")!.GetValue(null)!;
        calls.Clear();
        ControlPresentationRegistry.Reset();
        ControlPresentationRegistry.Configure(ControlType.Stun, "stun.mdl", EffectAttachType.Head);

        // 纯 ECS 单位：不调用任何原生特效 API，也不回退成原点特效。
        var store = new EntityStore();
        var unit = store.CreateEntity();
        var source = store.CreateEntity();
        var root = new SystemRoot(store);
        root.Add(new AttrCalculationSystem());
        root.Add(new ControlStateTransitionSystem());
        root.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.Stun, source, ModifyType.Flat, 1f);
        root.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.Count == 0 && store.Query<EffectBase>().Count == 0,
            $"stun visual without UnitNative skips native and discards effect: {string.Join(",", calls)}");

        // 零句柄 UnitNative：同样跳过附加，不创建原点特效。
        calls.Clear();
        var zeroStore = new EntityStore();
        var zeroUnit = zeroStore.CreateEntity(new UnitNative { unit = new JUnit(0), player = new JPlayer(0) });
        var zeroSource = zeroStore.CreateEntity();
        var zeroRoot = new SystemRoot(zeroStore);
        zeroRoot.Add(new AttrCalculationSystem());
        zeroRoot.Add(new ControlStateTransitionSystem());
        zeroRoot.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        ModifyHelper.AddModifierToUnit(zeroUnit, AttributeHelper.Stun, zeroSource, ModifyType.Flat, 1f);
        zeroRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.Count == 0 && zeroStore.Query<EffectBase>().Count == 0,
            "stun visual with zero handle skips native attachment");

        // 首次 native 同步前已挂销毁请求：不创建句柄，直接回收。
        calls.Clear();
        var destroyStore = new EntityStore();
        var destroyUnit = destroyStore.CreateEntity(new UnitNative { unit = new JUnit(3), player = new JPlayer(0) });
        var destroyed = destroyStore.CreateEntity(
            new EffectBase { model = "stun.mdl", effectType = EffectType.Attach, visible = true },
            new EffectAttachment { target = destroyUnit, attachType = EffectAttachType.Head },
            new EffectDestroyRequest());
        destroyed.AddTag<RequireUnitAttachmentTag>();
        var destroyRoot = new SystemRoot(destroyStore);
        destroyRoot.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        destroyRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.Count == 0 && destroyed.IsNull,
            "pending destroy request prevents native creation");

        // 有效 UnitNative + 句柄：正常附加并登记，退出眩晕后注销销毁。
        calls.Clear();
        var validStore = new EntityStore();
        var validUnit = validStore.CreateEntity(new UnitNative { unit = new JUnit(4), player = new JPlayer(0) });
        var validSource = validStore.CreateEntity();
        var validRoot = new SystemRoot(validStore);
        validRoot.Add(new AttrCalculationSystem());
        validRoot.Add(new ControlStateTransitionSystem());
        validRoot.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        ModifyHelper.AddModifierToUnit(validUnit, AttributeHelper.Stun, validSource, ModifyType.Flat, 1f);
        validRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.Contains("create:attach") && calls.Contains("add:1")
            && validStore.Query<EffectBase>().Count == 1,
            $"valid stun visual attaches and registers handle: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(validSource);
        validRoot.Update(new UpdateTick(.02f, .04f));
        Check.That(calls.Contains("remove:1") && calls.Contains("destroy:1")
            && validStore.Query<EffectBase>().Count == 0,
            $"stun visual release unregisters then destroys handle: {string.Join(",", calls)}");
        ControlPresentationRegistry.Reset();
    }

    private static void RootMoveSpeedProjection()
    {
        var assembly = CompileNative(new[]
        {
            CompilationTest.Read("War3Frame/Src/Systems/Native/UnitNativeSystem.cs"),
            CompilationTest.Read("War3Frame/Src/Systems/Native/UnitMoveSpeedNativeSystem.cs")
        }, NativeUnitStubs);
        var unitNativeType = assembly.GetType("War3Frame.Src.Systems.UnitNativeSystem")!;
        var moveType = assembly.GetType("War3Frame.Systems.Native.UnitMoveSpeedNativeSystem")!;
        var recording = assembly.GetType("War3Frame.NativeRecording")!;
        var calls = (List<string>)recording.GetField("Calls")!.GetValue(null)!;
        calls.Clear();

        (TimedSystemRoot root, Action tick) RootFor(EntityStore store, ref float time)
        {
            var root = new TimedSystemRoot(store);
            root.Add((BaseSystem)Activator.CreateInstance(unitNativeType)!);
            root.Add(new AttrCalculationSystem());
            root.Add(new ControlStateTransitionSystem());
            root.Add((BaseSystem)Activator.CreateInstance(moveType)!);
            var localTime = 0f;
            void Tick()
            {
                localTime += .01f;
                root.Update(new UpdateTick(.01f, localTime));
            }
            return (root, Tick);
        }

        var store = new EntityStore();
        var unit = store.CreateEntity(new UnitNative { unit = new JUnit(5), player = new JPlayer(0) });
        unit.AddTag<UnitNativeScaleTag>();
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.MoveSpeed, 100f);
        var rootSource = store.CreateEntity();
        var (root, tick) = RootFor(store, ref UnsafeTime());
        for (var i = 0; i < 5; i++) tick();
        Check.That(calls.SequenceEqual(new[] { "speed:100" }), $"initial MoveSpeed projection: {string.Join(",", calls)}");
        calls.Clear();
        for (var i = 0; i < 5; i++) tick();
        Check.That(calls.Count == 0, "steady MoveSpeed projection does not repeat setter");

        // 控制属性生效当轮（AttrCalculation→ControlTransition→MoveSpeed 同轮）就完成移速投影。
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.Root, rootSource, ModifyType.Flat, 1f);
        calls.Clear();
        var rootActivated = false;
        for (var i = 0; i < 8; i++)
        {
            tick();
            if (AttributeHelper.GetFinalValue(unit, AttributeHelper.Root) > 0f)
            {
                rootActivated = true;
                break;
            }
        }
        Check.That(rootActivated && calls.SequenceEqual(new[] { "speed:0" }),
            $"root projects speed zero in the control activation tick: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(rootSource);
        calls.Clear();
        var rootReleased = false;
        for (var i = 0; i < 8; i++)
        {
            tick();
            if (AttributeHelper.GetFinalValue(unit, AttributeHelper.Root) <= 0f)
            {
                rootReleased = true;
                break;
            }
        }
        Check.That(rootReleased && calls.SequenceEqual(new[] { "speed:100" }),
            $"root release restores ECS speed in the release tick: {string.Join(",", calls)}");

        // 无 ECS MoveSpeed 时捕获默认基线；百分比减速要基于基线而非 0，移除后恢复基线。
        var baselineStore = new EntityStore();
        var baselineUnit = baselineStore.CreateEntity(new UnitNative { unit = new JUnit(6), player = new JPlayer(0) });
        baselineUnit.AddTag<UnitNativeScaleTag>();
        var (baselineRoot, baselineTick) = RootFor(baselineStore, ref UnsafeTime());
        calls.Clear();
        for (var i = 0; i < 5; i++) baselineTick();
        Check.That(calls.SequenceEqual(new[] { "defspeed", "speed:250" }),
            $"missing MoveSpeed captures default baseline: {string.Join(",", calls)}");
        calls.Clear();

        var slowSource = baselineStore.CreateEntity();
        BuffHelper.ApplyBuff(baselineStore, baselineUnit, slowSource, new BuffSpec(
            buffId: "root-test-slow", icon: null, attrTypeId: AttributeHelper.MoveSpeed,
            modifyType: ModifyType.PercentAdd, value: -0.5f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff));
        for (var i = 0; i < 10; i++) baselineTick();
        Check.That(calls.Contains("speed:125") && !calls.Contains("speed:0"),
            $"percent slow starts from captured baseline: {string.Join(",", calls)}");
        calls.Clear();
        BuffHelper.RemoveBuff(baselineUnit, "root-test-slow");
        for (var i = 0; i < 10; i++) baselineTick();
        Check.That(calls.Contains("speed:250") && !calls.Contains("speed:0"),
            $"baseline restored after slow removal: {string.Join(",", calls)}");
        Check.That(AttributeHelper.GetFinalValue(baselineUnit, AttributeHelper.MoveSpeed) == 250f,
            "auto-created MoveSpeed attribute keeps baseline as base after slow removal");

        // 首次同步前已定身：仍必须捕获默认基线，解除后恢复 250。
        var rootedStore = new EntityStore();
        var rootedUnit = rootedStore.CreateEntity(new UnitNative { unit = new JUnit(7), player = new JPlayer(0) });
        rootedUnit.AddTag<UnitNativeScaleTag>();
        var rootedSource = rootedStore.CreateEntity();
        ModifyHelper.AddModifierToUnit(rootedUnit, AttributeHelper.Root, rootedSource, ModifyType.Flat, 1f);
        var (rootedRoot, rootedTick) = RootFor(rootedStore, ref UnsafeTime());
        calls.Clear();
        for (var i = 0; i < 8; i++) rootedTick();
        Check.That(AttributeHelper.GetFinalValue(rootedUnit, AttributeHelper.Root) > 0f
            && calls.Contains("defspeed") && calls.Contains("speed:0"),
            $"rooted first sync captures baseline and projects zero: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(rootedSource);
        for (var i = 0; i < 10; i++) rootedTick();
        Check.That(calls.SequenceEqual(new[] { "speed:250" }),
            $"rooted baseline restored after release: {string.Join(",", calls)}");

        // 其他首次贡献入口（ModifyHelper/物品）经由 GetOrCreateAttr 同样获得默认基线回填。
        var modStore = new EntityStore();
        var modUnit = modStore.CreateEntity(new UnitNative { unit = new JUnit(8), player = new JPlayer(0) });
        modUnit.AddTag<UnitNativeScaleTag>();
        var modSource = modStore.CreateEntity();
        var (modRoot, modTick) = RootFor(modStore, ref UnsafeTime());
        calls.Clear();
        ModifyHelper.AddModifierToUnit(modUnit, AttributeHelper.MoveSpeed, modSource, ModifyType.Flat, 30f);
        for (var i = 0; i < 10; i++) modTick();
        Check.That(calls.Contains("defspeed") && calls.Contains("speed:280") && !calls.Contains("speed:30"),
            $"non-buff first MoveSpeed contribution starts from baseline: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(modSource);
        for (var i = 0; i < 10; i++) modTick();
        Check.That(calls.Contains("speed:250") && !calls.Contains("speed:0"),
            $"non-buff baseline restored after modifier removal: {string.Join(",", calls)}");

        // 模板显式 MoveSpeed=0 必须保持 0，不能被识别为缺失基线。
        calls.Clear();
        var explicitZeroStore = new EntityStore();
        var explicitZeroUnit = explicitZeroStore.CreateEntity(new UnitNative { unit = new JUnit(9), player = new JPlayer(0) });
        explicitZeroUnit.AddTag<UnitNativeScaleTag>();
        AttributeHelper.GetOrCreateAttr(explicitZeroUnit, AttributeHelper.MoveSpeed, 0f);
        var (explicitZeroRoot, explicitZeroTick) = RootFor(explicitZeroStore, ref UnsafeTime());
        for (var i = 0; i < 5; i++) explicitZeroTick();
        Check.That(calls.SequenceEqual(new[] { "speed:0" }) && !calls.Contains("defspeed"),
            $"explicit MoveSpeed=0 stays zero: {string.Join(",", calls)}");

        // Root 与首个移速贡献同轮生效：基线回填分支不能拖延归零。
        calls.Clear();
        var comboStore = new EntityStore();
        var comboUnit = comboStore.CreateEntity(new UnitNative { unit = new JUnit(10), player = new JPlayer(0) });
        comboUnit.AddTag<UnitNativeScaleTag>();
        var comboRootSource = comboStore.CreateEntity();
        var comboSlowSource = comboStore.CreateEntity();
        ModifyHelper.AddModifierToUnit(comboUnit, AttributeHelper.Root, comboRootSource, ModifyType.Flat, 1f);
        BuffHelper.ApplyBuff(comboStore, comboUnit, comboSlowSource, new BuffSpec(
            buffId: "combo-slow", icon: null, attrTypeId: AttributeHelper.MoveSpeed,
            modifyType: ModifyType.PercentAdd, value: -0.5f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff));
        var (comboRoot, comboTick) = RootFor(comboStore, ref UnsafeTime());
        for (var i = 0; i < 8; i++)
        {
            comboTick();
            if (AttributeHelper.GetFinalValue(comboUnit, AttributeHelper.Root) > 0f)
                break;
        }
        Check.That(calls.Contains("defspeed") && calls.Contains("speed:0") && !calls.Contains("speed:125"),
            $"root and first MoveSpeed contribution project zero in same tick: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(comboRootSource);
        for (var i = 0; i < 12; i++) comboTick();
        Check.That(calls.Contains("speed:125"),
            $"after root release slowed baseline projects: {string.Join(",", calls)}");

        // 零句柄与默认 UnitNative：所有原生系统安全跳过，不抛空引用。
        calls.Clear();
        var zeroStore = new EntityStore();
        var zeroUnits = new[]
        {
            zeroStore.CreateEntity(new UnitNative { unit = new JUnit(0), player = new JPlayer(0) }),
            zeroStore.CreateEntity(new UnitNative())
        };
        foreach (var zeroUnit in zeroUnits)
        {
            AttributeHelper.GetOrCreateAttr(zeroUnit, AttributeHelper.MoveSpeed, 50f);
            AttributeHelper.GetOrCreateAttr(zeroUnit, AttributeHelper.Root, 1f);
        }
        var zeroRoot = new SystemRoot(zeroStore);
        zeroRoot.Add((BaseSystem)Activator.CreateInstance(unitNativeType)!);
        zeroRoot.Add((BaseSystem)Activator.CreateInstance(moveType)!);
        zeroRoot.Update(new UpdateTick(.04f, .04f));
        Check.That(calls.Count == 0, $"zero/default UnitNative produces no native calls: {string.Join(",", calls)}");
    }

    private static ref float UnsafeTime() => ref _unusedTime;
    private static float _unusedTime;

    private static void ChainLightningEcs()
    {
        var store = new EntityStore();
        var casterPlayer = Player(store, 0);
        var enemyPlayer = Player(store, 1);
        PlayerNative[] players = [casterPlayer, enemyPlayer];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(casterPlayer, enemyPlayer, false);
        var caster = Owned(store, casterPlayer, 0f);
        var target1 = Owned(store, enemyPlayer, 20f);
        var target2 = Owned(store, enemyPlayer, 30f);
        var target3 = Owned(store, enemyPlayer, 40f);
        var ability = store.CreateEntity();
        AbilitySpecBuilder.Create("chain-test")
            .TargetType(AbilityTargetType.Unit)
            .OnEffect(e => e.ChainLightning(
                AbilityValue.Constant(100f), DamageType.Magical, DamageSrc.Skill,
                maxJumps: 3, decay: 0.5f, radius: AbilityValue.Constant(100f),
                lightningCode: "CLPB", lightningDuration: 0.2f))
            .BuildTo(ability, 1);
        Check.That(AbilityEffectHelper.TriggerBehaviorEffect(caster, ability, AbilityBehaviorTrigger.OnEffect, target1),
            "builder chain effect is instantiated through ability pipeline");
        var effect = store.Query<EffectSource>().Entities.First();
        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Add(new ChainLightningEffectSystem());
        root.Update(new UpdateTick(.02f, .02f));

        var damagesByX = new Dictionary<float, float>();
        store.Query<DamageRequest>().ForEachEntity((ref DamageRequest req, Entity _) =>
            damagesByX[req.target.GetComponent<Position>().x] = req.damage.damage);
        Check.That(damagesByX.Count == 3
            && MathF.Abs(damagesByX[20f] - 100f) < .01f
            && MathF.Abs(damagesByX[30f] - 50f) < .01f
            && MathF.Abs(damagesByX[40f] - 25f) < .01f,
            $"chain hits each target once with per-jump decay: {string.Join(",", damagesByX.Select(p => $"{p.Key}={p.Value}"))}");
        var visuals = store.Query<LightningVisualRequest>().Entities.ToList();
        Check.That(visuals.Count == 3 && visuals.All(e => e.GetComponent<LightningVisualRequest>().codeName == "CLPB"),
            "chain effect emits one lightning visual request per jump");
        var links = visuals.Select(e =>
        {
            var req = e.GetComponent<LightningVisualRequest>();
            return (fromX: req.from.GetComponent<Position>().x, toX: req.to.GetComponent<Position>().x);
        }).OrderBy(link => link.toX).ToList();
        Check.That(links.SequenceEqual(new[] { (0f, 20f), (20f, 30f), (30f, 40f) }),
            $"chain visuals link consecutive targets: {string.Join(",", links)}");
        Check.That(effect.Tags.Has<EffectCompleted>() && !effect.HasComponent<ChainLightningEffectData>(),
            "chain effect completes after settlement");
        Check.That(ChainLightningHelper.CollectTargets(caster, target1, 0, 100f).Count == 1,
            "maxJumps=0 still resolves main target");
        Check.That(ChainLightningHelper.NormalizeDecay(-0.5f) == 0f
            && ChainLightningHelper.NormalizeDecay(float.NaN) == 0f
            && ChainLightningHelper.NormalizeDecay(float.PositiveInfinity) == 0f
            && MathF.Abs(ChainLightningHelper.NormalizeDuration(float.PositiveInfinity) - 0.2f) < .001f,
            "chain boundary normalization rejects negative/non-finite decay and duration");

        var nanAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("chain-nan")
            .TargetType(AbilityTargetType.Unit)
            .OnEffect(e => e.ChainLightning(
                AbilityValue.Constant(100f), DamageType.Magical, DamageSrc.Skill,
                maxJumps: 3, decay: float.NaN, radius: AbilityValue.Constant(100f),
                lightningCode: "CLPB", lightningDuration: 0.2f))
            .BuildTo(nanAbility, 1);
        AbilityEffectHelper.TriggerBehaviorEffect(caster, nanAbility, AbilityBehaviorTrigger.OnEffect, target1);
        root.Update(new UpdateTick(.02f, .04f));
        var allFinite = true;
        var damageCount = 0;
        store.Query<DamageRequest>().ForEachEntity((ref DamageRequest req, Entity _) =>
        {
            damageCount++;
            allFinite &= float.IsFinite(req.damage.damage);
        });
        Check.That(damageCount == 4 && allFinite,
            $"NaN decay chain only produces finite jump-zero damage (count={damageCount})");
    }

    private static void ChainAttackVisual()
    {
        var store = new EntityStore();
        var attackerPlayer = Player(store, 0);
        var enemyPlayer = Player(store, 1);
        PlayerNative[] players = [attackerPlayer, enemyPlayer];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(attackerPlayer, enemyPlayer, false);
        var attacker = Owned(store, attackerPlayer, 0f);
        AttributeHelper.GetOrCreateAttr(attacker, AttributeHelper.AttackDamage, 100f);
        AttributeHelper.GetOrCreateAttr(attacker, AttributeHelper.AttackRange, 100f);
        attacker.AddComponent(new AttackTypeState { value = AttackType.Chain });
        attacker.AddComponent(new AttackChainConfig { maxJumps = 2, decay = 0.5f, lightningCode = "CLPB", lightningDuration = 0.2f });
        var target1 = Owned(store, enemyPlayer, 20f);
        var target2 = Owned(store, enemyPlayer, 30f);
        store.CreateEntity(new UnitAttackedRequest { attacker = attacker, target = target1 });

        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Add(new AttackSimulationSystem());
        root.Update(new UpdateTick(.02f, .02f));
        var damagesByX = new Dictionary<float, float>();
        store.Query<DamageRequest>().ForEachEntity((ref DamageRequest req, Entity _) =>
            damagesByX[req.target.GetComponent<Position>().x] = req.damage.damage);
        Check.That(damagesByX.Count == 2
            && MathF.Abs(damagesByX[20f] - 100f) < .01f
            && MathF.Abs(damagesByX[30f] - 50f) < .01f,
            $"attack chain resolves configured jumps: {string.Join(",", damagesByX.Select(p => $"{p.Key}={p.Value}"))}");
        var visuals = store.Query<LightningVisualRequest>().Entities.ToList();
        var links = visuals.Select(e =>
        {
            var req = e.GetComponent<LightningVisualRequest>();
            return (fromX: req.from.GetComponent<Position>().x, toX: req.to.GetComponent<Position>().x);
        }).OrderBy(link => link.toX).ToList();
        Check.That(links.SequenceEqual(new[] { (0f, 20f), (20f, 30f) }),
            $"attack chain emits linked lightning requests: {string.Join(",", links)}");

        // NaN 衰减：攻击链同样只保留有限伤害，不生成 NaN 请求。
        attacker.AddComponent(new AttackChainConfig
        {
            maxJumps = 2, decay = float.NaN, lightningCode = "CLPB", lightningDuration = 0.2f
        });
        store.CreateEntity(new UnitAttackedRequest { attacker = attacker, target = target1 });
        root.Update(new UpdateTick(.02f, .04f));
        var allFinite = true;
        var damageCount = 0;
        store.Query<DamageRequest>().ForEachEntity((ref DamageRequest req, Entity _) =>
        {
            damageCount++;
            allFinite &= float.IsFinite(req.damage.damage);
        });
        Check.That(damageCount == 3 && allFinite,
            $"NaN decay attack chain only creates finite damage (count={damageCount})");
    }

    private static void LightningNativeLifecycle()
    {
        var assembly = CompileNative(new[]
        {
            CompilationTest.Read("War3Frame/Src/Systems/Native/LightningNativeSystem.cs")
        }, LightningStubs);
        var nativeType = assembly.GetType("War3Frame.Systems.Native.LightningNativeSystem")!;
        var recording = assembly.GetType("War3Frame.NativeRecording")!;
        var calls = (List<string>)recording.GetField("Calls")!.GetValue(null)!;
        calls.Clear();

        var store = new EntityStore();
        var from = store.CreateEntity(new UnitNative { unit = new JUnit(1), player = new JPlayer(0) });
        var to = store.CreateEntity(new UnitNative { unit = new JUnit(2), player = new JPlayer(0) });
        var visual = store.CreateEntity(new LightningVisualRequest
        {
            from = from,
            to = to,
            codeName = "CLPB",
            duration = 0.05f,
            remaining = 0.05f,
            fromX = 0f,
            fromY = 0f,
            toX = 100f,
            toY = 0f,
            red = 1f,
            green = 1f,
            blue = 1f,
            alpha = 1f
        });
        var root = new SystemRoot(store);
        root.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        root.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.SequenceEqual(new[] { "create:100", "add:100", "color:100" }),
            $"lightning creation immediately registers handle: {string.Join(",", calls)}");
        Check.That(visual.GetComponent<LightningVisualRequest>().created, "lightning state records creation");
        calls.Clear();
        root.Update(new UpdateTick(.02f, .04f));
        root.Update(new UpdateTick(.02f, .06f));
        root.Update(new UpdateTick(.02f, .08f));
        Check.That(visual.IsNull && calls.SequenceEqual(new[] { "remove:100", "destroy:100" }),
            $"lightning expiry unregisters then destroys: {string.Join(",", calls)}");

        // 无 UnitNative / 零句柄 / 空代码：不调用原生并回收请求。
        calls.Clear();
        var invalid = store.CreateEntity(new LightningVisualRequest { codeName = "CLPB", from = from });
        var naked = store.CreateEntity();
        var defaultNative = store.CreateEntity(new UnitNative());
        var zeroHandle = store.CreateEntity(new UnitNative { unit = new JUnit(0), player = new JPlayer(0) });
        var noNativeRequest = store.CreateEntity(new LightningVisualRequest
        {
            from = from, to = naked, codeName = "CLPB", duration = 1f, remaining = 1f
        });
        var defaultNativeRequest = store.CreateEntity(new LightningVisualRequest
        {
            from = from, to = defaultNative, codeName = "CLPB", duration = 1f, remaining = 1f
        });
        var zeroHandleRequest = store.CreateEntity(new LightningVisualRequest
        {
            from = from, to = zeroHandle, codeName = "CLPB", duration = 1f, remaining = 1f
        });
        var emptyCode = store.CreateEntity(new LightningVisualRequest { codeName = "", from = from, to = to });
        root.Update(new UpdateTick(.02f, .10f));
        Check.That(calls.Count == 0 && invalid.IsNull && noNativeRequest.IsNull
            && defaultNativeRequest.IsNull && zeroHandleRequest.IsNull && emptyCode.IsNull,
            "invalid lightning endpoints are discarded without native calls");

        // 颜色设置异常：不中断系统，句柄已先登记并写回 ECS，最终仍只创建一次且注销/销毁。
        calls.Clear();
        var colorThrow = store.CreateEntity(new LightningVisualRequest
        {
            from = from, to = to, codeName = "CLPB", duration = 0.05f, remaining = 0.05f
        });
        recording.GetField("ThrowColor")!.SetValue(null, true);
        root.Update(new UpdateTick(.02f, .12f));
        recording.GetField("ThrowColor")!.SetValue(null, false);
        Check.That(colorThrow.GetComponent<LightningVisualRequest>().created
            && calls.SequenceEqual(new[] { "create:101", "add:101" }),
            $"color failure is swallowed and handle remains tracked: {string.Join(",", calls)}");
        calls.Clear();
        for (var i = 0; i < 6; i++)
            root.Update(new UpdateTick(.02f, .14f + i * .02f));
        Check.That(colorThrow.IsNull && calls.SequenceEqual(new[] { "remove:101", "destroy:101" }),
            $"color-failed lightning is still destroyed once on expiry: {string.Join(",", calls)}");

        // 销毁失败：先失败后成功，注销只一次；持续失败有重试上限并终止。
        calls.Clear();
        var retry = store.CreateEntity(new LightningVisualRequest
        {
            from = from, to = to, codeName = "CLPB", duration = 0.01f, remaining = 0.01f
        });
        root.Update(new UpdateTick(.02f, .22f));
        Check.That(calls.Contains("create:102"), "retry fixture created");
        calls.Clear();
        recording.GetField("DestroyFailuresRemaining")!.SetValue(null, 1);
        root.Update(new UpdateTick(.02f, .24f));
        Check.That(!retry.IsNull && calls.SequenceEqual(new[] { "remove:102", "destroyfail:102" }),
            $"first destroy failure keeps entity for retry: {string.Join(",", calls)}");
        calls.Clear();
        root.Update(new UpdateTick(.6f, .84f));
        Check.That(retry.IsNull && calls.SequenceEqual(new[] { "destroy:102" }),
            $"destroy retry succeeds without duplicate unregister: {string.Join(",", calls)}");

        calls.Clear();
        var persistent = store.CreateEntity(new LightningVisualRequest
        {
            from = from, to = to, codeName = "CLPB", duration = 0.01f, remaining = 0.01f
        });
        root.Update(new UpdateTick(.02f, .28f));
        calls.Clear();
        recording.GetField("DestroyFailuresRemaining")!.SetValue(null, 10);
        root.Update(new UpdateTick(.02f, .30f));   // attempt 1 fail, cooldown 0.5
        root.Update(new UpdateTick(.6f, .90f));    // attempt 2 fail, cooldown 1.0
        root.Update(new UpdateTick(1.1f, 2.00f));  // attempt 3 fail, cooldown 2.0
        root.Update(new UpdateTick(.5f, 2.50f));   // still cooling down
        Check.That(!persistent.IsNull
            && persistent.GetComponent<LightningVisualRequest>().destroyAttempts == 3
            && calls.Count(c => c == "remove:103") == 1
            && calls.Count(c => c == "destroyfail:103") == 3,
            $"persistent destroy failure retains record with bounded backoff: {string.Join(",", calls)}");
        recording.GetField("DestroyFailuresRemaining")!.SetValue(null, 0);
        root.Update(new UpdateTick(2.1f, 4.60f));   // retry succeeds, record removed
        Check.That(persistent.IsNull && calls.Count(c => c == "destroy:103") == 1,
            $"retained destroy record recovers when native succeeds: {string.Join(",", calls)}");

        // 非有限持续时间被归一，避免永生句柄。
        calls.Clear();
        var infinite = store.CreateEntity(new LightningVisualRequest
        {
            from = from, to = to, codeName = "CLPB", duration = float.PositiveInfinity, remaining = float.PositiveInfinity
        });
        for (var i = 0; i < 20; i++)
            root.Update(new UpdateTick(.02f, .40f + i * .02f));
        Check.That(infinite.IsNull && calls.Contains("remove:104") && calls.Contains("destroy:104"),
            "non-finite lightning duration is normalized and released");
    }

    private static void PolymorphFormProjection()
    {
        var store = new EntityStore();
        var unit = store.CreateEntity(new UnitNative { unit = new JUnit(9), player = new JPlayer(0) });
        var source = store.CreateEntity();
        UnitFormHelper.Apply(unit, "tiger.mdl", "sheep.mdl", source, priority: 1);
        Check.That(unit.TryGetComponent<UnitFormState>(out var state)
            && state.model == "tiger.mdl" && state.restoreModel == "sheep.mdl" && state.source == source,
            "form helper writes ECS truth without native calls");
        var other = store.CreateEntity();
        Check.That(!UnitFormHelper.Remove(unit, other), "remove from unrelated source is rejected");
        UnitFormHelper.Clear(unit);
        Check.That(!unit.HasComponent<UnitFormState>(), "clear removes active form");
        UnitFormHelper.Apply(unit, "tiger.mdl", "sheep.mdl", source, priority: 1);

        var assembly = CompileNative(new[]
        {
            CompilationTest.Read("War3Frame/Src/Systems/Native/UnitFormNativeSystem.cs")
        }, FormStubs);
        var nativeType = assembly.GetType("War3Frame.Systems.Native.UnitFormNativeSystem")!;
        var recording = assembly.GetType("War3Frame.NativeRecording")!;
        var calls = (List<string>)recording.GetField("Calls")!.GetValue(null)!;
        calls.Clear();
        var root = new SystemRoot(store);
        root.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        root.Add(new UnitFormLifecycleSystem());
        root.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.SequenceEqual(new[] { "model:tiger.mdl" }),
            $"form projects model through native layer: {string.Join(",", calls)}");
        Check.That(unit.HasComponent<UnitFormNativeState>(), "native form state records applied model");
        calls.Clear();
        root.Update(new UpdateTick(.02f, .04f));
        Check.That(calls.Count == 0, "unchanged form does not repeat model setter");

        Check.That(UnitFormHelper.Remove(unit, source), "form remove with owner source succeeds");
        root.Update(new UpdateTick(.02f, .06f));
        Check.That(calls.SequenceEqual(new[] { "model:sheep.mdl" }) && !unit.HasComponent<UnitFormNativeState>(),
            $"form release restores explicit restore model: {string.Join(",", calls)}");

        // 来源实体到期/删除：无需显式 Remove，自动恢复模型并清两种状态。
        calls.Clear();
        var timedSource = store.CreateEntity();
        UnitFormHelper.Apply(unit, "bear.mdl", "wolf.mdl", timedSource, priority: 2);
        root.Update(new UpdateTick(.02f, .08f));
        Check.That(calls.SequenceEqual(new[] { "model:bear.mdl" }), "timed form applies model");
        calls.Clear();
        timedSource.DeleteEntity();
        root.Update(new UpdateTick(.02f, .10f));
        Check.That(calls.SequenceEqual(new[] { "model:wolf.mdl" })
            && !unit.HasComponent<UnitFormState>() && !unit.HasComponent<UnitFormNativeState>(),
            $"deleted form source restores model: {string.Join(",", calls)}");

        // 优先级与旧失效来源：高优先级无来源状态不被低优先级覆盖；旧来源不能删除新来源状态。
        var noSourceHigh = store.CreateEntity();
        UnitFormHelper.Clear(unit);
        UnitFormHelper.Apply(unit, "high.mdl", "base.mdl", default, priority: 5);
        UnitFormHelper.Apply(unit, "low.mdl", "base.mdl", noSourceHigh, priority: 1);
        Check.That(unit.GetComponent<UnitFormState>().model == "high.mdl",
            "lower priority cannot override higher priority form even without source");
        var sourceA = store.CreateEntity();
        var sourceB = store.CreateEntity();
        UnitFormHelper.Clear(unit);
        UnitFormHelper.Apply(unit, "a.mdl", "base.mdl", sourceA, priority: 3);
        UnitFormHelper.Apply(unit, "b.mdl", "base.mdl", sourceB, priority: 4);
        sourceA.DeleteEntity();
        Check.That(!UnitFormHelper.Remove(unit, sourceA) && unit.GetComponent<UnitFormState>().model == "b.mdl",
            "stale old source cannot remove current higher-priority form");
        UnitFormHelper.Clear(unit);

        // 来源失效后未推进系统前，低优先级新形态仍可覆盖失效状态。
        var raceSource = store.CreateEntity();
        UnitFormHelper.Apply(unit, "race-a.mdl", "base.mdl", raceSource, priority: 5);
        raceSource.DeleteEntity();
        UnitFormHelper.Apply(unit, "race-b.mdl", "base.mdl", sourceB, priority: 1);
        Check.That(unit.GetComponent<UnitFormState>().model == "race-b.mdl",
            "expired source does not block lower priority apply before system tick");
        UnitFormHelper.Clear(unit);

        // 覆盖契约：已有活动形态（含失效来源尚未被 Native 收尾的窗口）时，恢复模型沿用最初基线。
        var baselineStore = new EntityStore();
        var baseUnit = baselineStore.CreateEntity(new UnitNative { unit = new JUnit(12), player = new JPlayer(0) });
        var baseSourceA = baselineStore.CreateEntity();
        var baseSourceB = baselineStore.CreateEntity();
        UnitFormHelper.Apply(baseUnit, "form-a.mdl", "base-a.mdl", baseSourceA, priority: 1);
        UnitFormHelper.Apply(baseUnit, "form-b.mdl", "base-b.mdl", baseSourceB, priority: 2);
        Check.That(baseUnit.GetComponent<UnitFormState>().restoreModel == "base-a.mdl",
            "override keeps initial restore baseline");
        baseSourceA.DeleteEntity();
        UnitFormHelper.Apply(baseUnit, "form-c.mdl", "base-c.mdl", baseSourceB, priority: 1);
        Check.That(baseUnit.GetComponent<UnitFormState>().model == "form-c.mdl"
                    && baseUnit.GetComponent<UnitFormState>().restoreModel == "base-a.mdl",
            "stale source override inherits initial restore baseline");

        var commitStore = new EntityStore();
        var commitUnit = commitStore.CreateEntity(new UnitNative { unit = new JUnit(13), player = new JPlayer(0) });
        var commitSourceA = commitStore.CreateEntity();
        var commitSourceB = commitStore.CreateEntity();
        var commitRoot = new SystemRoot(commitStore);
        commitRoot.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        commitRoot.Add(new UnitFormLifecycleSystem());
        UnitFormHelper.Apply(commitUnit, "one.mdl", "restore-one.mdl", commitSourceA, priority: 1);
        calls.Clear();
        commitRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.SequenceEqual(new[] { "model:one.mdl" }), "baseline form applies one");
        commitSourceA.DeleteEntity();
        UnitFormHelper.Apply(commitUnit, "two.mdl", "restore-two.mdl", commitSourceB, priority: 1);
        Check.That(commitUnit.GetComponent<UnitFormState>().restoreModel == "restore-one.mdl",
            "stale-window override keeps projected baseline");
        calls.Clear();
        commitRoot.Update(new UpdateTick(.02f, .04f));
        Check.That(calls.SequenceEqual(new[] { "model:two.mdl" }),
            $"stale-window override applies new model over baseline: {string.Join(",", calls)}");
        commitSourceB.DeleteEntity();
        calls.Clear();
        commitRoot.Update(new UpdateTick(.02f, .06f));
        Check.That(calls.SequenceEqual(new[] { "model:restore-one.mdl" }),
            $"continuous overwrite restores initial baseline: {string.Join(",", calls)}");
        Check.That(!commitUnit.HasComponent<UnitFormState>() && !commitUnit.HasComponent<UnitFormNativeState>(),
            "continuous overwrite restoration clears form states");

        // Clear 后、Native 收尾前施加新形态，同样沿用已投影基线。
        var commitSourceC = commitStore.CreateEntity();
        UnitFormHelper.Apply(commitUnit, "three.mdl", "restore-three.mdl", commitSourceC, priority: 1);
        calls.Clear();
        commitRoot.Update(new UpdateTick(.02f, .08f));
        Check.That(calls.SequenceEqual(new[] { "model:three.mdl" }), "clear-window form applies three");
        UnitFormHelper.Clear(commitUnit);
        UnitFormHelper.Apply(commitUnit, "four.mdl", "restore-four.mdl", commitSourceC, priority: 1);
        Check.That(commitUnit.GetComponent<UnitFormState>().restoreModel == "restore-three.mdl",
            "clear-window override keeps projected baseline");
        calls.Clear();
        commitRoot.Update(new UpdateTick(.02f, .10f));
        Check.That(calls.SequenceEqual(new[] { "model:four.mdl" }),
            $"clear-window override applies new model: {string.Join(",", calls)}");
        UnitFormHelper.Clear(commitUnit);
        calls.Clear();
        commitRoot.Update(new UpdateTick(.02f, .12f));
        Check.That(calls.SequenceEqual(new[] { "model:restore-three.mdl" }),
            $"clear after override restores projected baseline: {string.Join(",", calls)}");
        calls.Clear();

        var naked = store.CreateEntity();
        UnitFormHelper.Apply(naked, "tiger.mdl", "sheep.mdl", source);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .12f));
        Check.That(calls.Count == 0 && naked.HasComponent<UnitFormState>(),
            "form without UnitNative safely skips native projection");

        // 无 UnitNative 的来源删除也必须收敛：生命周期系统移除旧状态，低优先级新形态可生效。
        var pureSource = store.CreateEntity();
        UnitFormHelper.Apply(naked, "pure.mdl", "sheep.mdl", pureSource, priority: 5);
        root.Update(new UpdateTick(.02f, .14f));
        pureSource.DeleteEntity();
        root.Update(new UpdateTick(.02f, .16f));
        Check.That(!naked.HasComponent<UnitFormState>(),
            "source deletion clears form state without UnitNative");
        var pureNext = store.CreateEntity();
        UnitFormHelper.Apply(naked, "next.mdl", "sheep.mdl", pureNext, priority: 1);
        Check.That(naked.GetComponent<UnitFormState>().model == "next.mdl",
            "lower priority form applies after stale pure-ECS state cleared");
        UnitFormHelper.Clear(naked);

        // 零句柄 UnitNative 同样由生命周期系统清理失效来源。
        var zeroStore = new EntityStore();
        var zeroUnit = zeroStore.CreateEntity(new UnitNative { unit = new JUnit(0), player = new JPlayer(0) });
        var zeroSource = zeroStore.CreateEntity();
        UnitFormHelper.Apply(zeroUnit, "zero.mdl", "sheep.mdl", zeroSource, priority: 4);
        var zeroRoot = new SystemRoot(zeroStore);
        zeroRoot.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        zeroRoot.Add(new UnitFormLifecycleSystem());
        zeroSource.DeleteEntity();
        zeroRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(!zeroUnit.HasComponent<UnitFormState>() && calls.Count == 0,
            "zero-handle unit clears stale form state without native projection");

        // 已删除来源不能被当作永久形态，也不能覆盖当前有效形态。
        var deadSource = store.CreateEntity();
        deadSource.DeleteEntity();
        UnitFormHelper.Apply(unit, "dead.mdl", "base.mdl", deadSource, priority: 1);
        root.Update(new UpdateTick(.02f, .18f));
        Check.That(!unit.HasComponent<UnitFormState>(),
            "already-deleted source does not leave permanent form");
        UnitFormHelper.Apply(unit, "live.mdl", "base.mdl", source, priority: 1);
        UnitFormHelper.Apply(unit, "dead-hijack.mdl", "base.mdl", deadSource, priority: 9);
        root.Update(new UpdateTick(.02f, .20f));
        Check.That(unit.GetComponent<UnitFormState>().model == "live.mdl",
            "dead source with higher priority cannot cancel active form");
        UnitFormHelper.Clear(unit);

        var rejected = false;
        try { UnitFormHelper.Apply(unit, "tiger.mdl", ""); }
        catch (ArgumentException) { rejected = true; }
        Check.That(rejected, "blank restore model is rejected before native projection");

        // Sync/Async 守卫：公开写入口在 Async 作用域拒绝且状态不变。
        UnitFormHelper.Apply(unit, "guard.mdl", "base.mdl", source, priority: 6);
        var asyncRejected = 0;
        using (GameContext.EnterAsync())
        {
            try { UnitFormHelper.Remove(unit, source); } catch (InvalidOperationException) { asyncRejected++; }
            try { UnitFormHelper.Clear(unit); } catch (InvalidOperationException) { asyncRejected++; }
            try { UnitFormHelper.Apply(unit, "x.mdl", "y.mdl", source, 9); } catch (InvalidOperationException) { asyncRejected++; }
            try { ControlPresentationRegistry.Configure(ControlType.Stun, "x.mdl"); } catch (InvalidOperationException) { asyncRejected++; }
            try { ControlPresentationRegistry.Reset(); } catch (InvalidOperationException) { asyncRejected++; }
            try { ControlPresentationRegistry.ReleaseVisual(unit); } catch (InvalidOperationException) { asyncRejected++; }
        }
        Check.That(asyncRejected == 6 && unit.GetComponent<UnitFormState>().model == "guard.mdl",
            "Async calls to new public state helpers are rejected without mutation");
        UnitFormHelper.Clear(unit);

        // 原生 Remove 销毁前恢复模型并清理形态状态。
        var removeAssembly = CompileNative(new[]
        {
            CompilationTest.Read("War3Frame/Src/Systems/Native/NativeEntityIndex.cs"),
            CompilationTest.Read("War3Frame/Src/Systems/Native/UnitRemoveNativeSystem.cs")
        }, RemovalStubs);
        var removeType = removeAssembly.GetType("War3Frame.Systems.Native.UnitRemoveNativeSystem")!;
        var removeRecording = removeAssembly.GetType("War3Frame.NativeRecording")!;
        var removeCalls = (List<string>)removeRecording.GetField("Calls")!.GetValue(null)!;
        removeCalls.Clear();
        var removeStore = new EntityStore();
        var removeUnit = removeStore.CreateEntity(
            new UnitNative { unit = new JUnit(21), player = new JPlayer(0) },
            new UnitLifeState { isAlive = false, lifePhase = UnitLifecyclePhase.Remove },
            new UnitFormNativeState { restoreModel = "sheep.mdl", lastAppliedModel = "tiger.mdl", applied = true });
        UnitFormHelper.Apply(removeUnit, "tiger.mdl", "sheep.mdl", source, priority: 3);
        var removeRoot = new SystemRoot(removeStore);
        removeRoot.Add((BaseSystem)Activator.CreateInstance(removeType)!);
        removeRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(removeCalls.SequenceEqual(new[] { "model:sheep.mdl", "remove", "removeunit" })
            && removeUnit.HasComponent<UnitLifeState>()
            && removeUnit.GetComponent<UnitLifeState>().lifePhase == UnitLifecyclePhase.Disposing
            && !removeUnit.HasComponent<UnitFormState>() && !removeUnit.HasComponent<UnitFormNativeState>(),
            $"native remove restores form model before unit removal: {string.Join(",", removeCalls)}");

        // 无 UnitNative 销毁：不访问原生，保留 ECS 形态状态等待上层处理。
        removeCalls.Clear();
        var keepStore = new EntityStore();
        var keepUnit = keepStore.CreateEntity(
            new UnitLifeState { isAlive = false, lifePhase = UnitLifecyclePhase.Remove });
        var keepSource = keepStore.CreateEntity();
        UnitFormHelper.Apply(keepUnit, "tiger.mdl", "sheep.mdl", keepSource, priority: 1);
        var keepRoot = new SystemRoot(keepStore);
        keepRoot.Add((BaseSystem)Activator.CreateInstance(removeType)!);
        keepRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(removeCalls.Count == 0
            && keepUnit.GetComponent<UnitLifeState>().lifePhase == UnitLifecyclePhase.Disposing
            && keepUnit.HasComponent<UnitFormState>(),
            "remove without UnitNative keeps form state without native calls");
    }

    private static void DisarmNativeMapping()
    {
        var store = new EntityStore();
        var unit = store.CreateEntity();
        var source = store.CreateEntity();
        var root = new SystemRoot(store);
        root.Add(new AttrCalculationSystem());
        root.Add(new ControlStateTransitionSystem());
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.NoAttack, source, ModifyType.Flat, 1f);
        root.Update(new UpdateTick(.02f, .02f));
        Check.That(HasNativeRequest(store, ControlType.NoAttack, true), "disarm emits NoAttack native request");
        ModifyHelper.RemoveModifiersFromSource(source);
        root.Update(new UpdateTick(.02f, .04f));
        Check.That(HasNativeRequest(store, ControlType.NoAttack, false), "disarm release emits NoAttack native restore");

        var assembly = CompileNative(new[]
        {
            CompilationTest.Read("War3Frame/Src/Systems/Native/UnitNativeRequestSystems.cs")
        }, NativeControlStubs);
        var controlType = assembly.GetType("War3Frame.Systems.Native.UnitControlNativeSystem")!;
        var recording = assembly.GetType("War3Frame.NativeRecording")!;
        var calls = (List<string>)recording.GetField("Calls")!.GetValue(null)!;
        calls.Clear();
        var nativeStore = new EntityStore();
        var nativeUnit = nativeStore.CreateEntity(new UnitNative { unit = new JUnit(11), player = new JPlayer(0) });
        var nativeRoot = new SystemRoot(nativeStore);
        nativeRoot.Add((BaseSystem)Activator.CreateInstance(controlType)!);
        var enter = nativeStore.CreateEntity(new ControlStateNativeRequest
        {
            unit = nativeUnit,
            controlType = ControlType.NoAttack,
            entered = true
        });
        nativeRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.SequenceEqual(new[] { "disableattack:True" }) && enter.IsNull,
            $"disarm native mapping disables attack: {string.Join(",", calls)}");
        calls.Clear();
        var exit = nativeStore.CreateEntity(new ControlStateNativeRequest
        {
            unit = nativeUnit,
            controlType = ControlType.NoAttack,
            entered = false
        });
        nativeRoot.Update(new UpdateTick(.02f, .04f));
        Check.That(calls.SequenceEqual(new[] { "disableattack:False" }) && exit.IsNull,
            $"disarm native mapping restores attack: {string.Join(",", calls)}");

        calls.Clear();
        var rootEnter = nativeStore.CreateEntity(new ControlStateNativeRequest
        {
            unit = nativeUnit,
            controlType = ControlType.Root,
            entered = true
        });
        nativeRoot.Update(new UpdateTick(.02f, .06f));
        Check.That(calls.SequenceEqual(new[] { "path:False" }) && rootEnter.IsNull,
            $"root disables pathing on enter: {string.Join(",", calls)}");
        calls.Clear();
        var rootExit = nativeStore.CreateEntity(new ControlStateNativeRequest
        {
            unit = nativeUnit,
            controlType = ControlType.Root,
            entered = false
        });
        nativeRoot.Update(new UpdateTick(.02f, .08f));
        Check.That(calls.SequenceEqual(new[] { "path:True" }) && rootExit.IsNull,
            $"root restores pathing on exit: {string.Join(",", calls)}");
        calls.Clear();
        var rootReenter = nativeStore.CreateEntity(new ControlStateNativeRequest
        {
            unit = nativeUnit,
            controlType = ControlType.Root,
            entered = true
        });
        nativeRoot.Update(new UpdateTick(.02f, .10f));
        Check.That(calls.SequenceEqual(new[] { "path:False" }) && rootReenter.IsNull,
            $"root re-enter disables pathing again: {string.Join(",", calls)}");

        // 无 UnitNative / 默认 UnitNative / 零句柄请求：UnitControlNativeSystem 安全跳过并清理。
        calls.Clear();
        var invalidUnits = new[]
        {
            nativeStore.CreateEntity(),
            nativeStore.CreateEntity(new UnitNative()),
            nativeStore.CreateEntity(new UnitNative { unit = new JUnit(0), player = new JPlayer(0) })
        };
        var invalidRequests = new List<Entity>();
        foreach (var invalidUnit in invalidUnits)
        {
            invalidRequests.Add(nativeStore.CreateEntity(new ControlStateNativeRequest
            {
                unit = invalidUnit,
                controlType = ControlType.NoAttack,
                entered = true
            }));
        }
        nativeRoot.Update(new UpdateTick(.02f, .12f));
        Check.That(calls.Count == 0 && invalidRequests.All(e => e.IsNull),
            $"zero/default/naked unit control requests skip native and clear: {string.Join(",", calls)}");

        // 单 Store 串联：属性重算 → 控制跳变 → Native 消费；多来源合并/免疫压制/解除。
        calls.Clear();
        var integrationStore = new EntityStore();
        var integrationUnit = integrationStore.CreateEntity(
            new UnitNative { unit = new JUnit(12), player = new JPlayer(0) });
        var integrationRoot = new SystemRoot(integrationStore);
        integrationRoot.Add(new AttrCalculationSystem());
        integrationRoot.Add(new ControlStateTransitionSystem());
        integrationRoot.Add((BaseSystem)Activator.CreateInstance(controlType)!);
        var disarm1 = integrationStore.CreateEntity();
        var disarm2 = integrationStore.CreateEntity();
        ModifyHelper.AddModifierToUnit(integrationUnit, AttributeHelper.NoAttack, disarm1, ModifyType.Flat, 1f);
        ModifyHelper.AddModifierToUnit(integrationUnit, AttributeHelper.NoAttack, disarm2, ModifyType.Flat, 1f);
        integrationRoot.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.SequenceEqual(new[] { "disableattack:True" })
            && !HasNativeRequest(integrationStore, ControlType.NoAttack, true),
            $"multi-source disarm enters native once and consumes request: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(disarm1);
        integrationRoot.Update(new UpdateTick(.02f, .04f));
        Check.That(calls.Count == 0, "removing second-to-last disarm source keeps native disabled");
        ModifyHelper.AddModifierToUnit(integrationUnit, AttributeHelper.NoAttackImmunity, disarm1, ModifyType.Flat, 1f);
        integrationRoot.Update(new UpdateTick(.02f, .06f));
        Check.That(calls.SequenceEqual(new[] { "disableattack:False" }),
            $"disarm immunity suppresses and restores attack: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(disarm1);
        integrationRoot.Update(new UpdateTick(.02f, .08f));
        Check.That(calls.SequenceEqual(new[] { "disableattack:True" }),
            $"disarm immunity removal re-enables disable: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(disarm2);
        integrationRoot.Update(new UpdateTick(.02f, .10f));
        Check.That(calls.SequenceEqual(new[] { "disableattack:False" }),
            $"last disarm source release restores attack: {string.Join(",", calls)}");
    }

    private static void AbilityNativeProjections()
    {
        // 能力对象数据一致性：投影引用的 61 个自定义 rawcode 段、父对象与字段取值必须与代码一致。
        int[] sightValues = [1, 2, 3, 4, 5, 10, 20, 30, 40, 50, 100, 200, 300, 400, 500, 1000, 2000, 3000, 4000, 5000];
        foreach (var project in new[] { "demo", "test" })
        {
            var ini = CompilationTest.Read($"Projects/{project}/w3x/table/ability.ini");
            var invisible = IniBlockLines(ini, "W3FI");
            Check.That(invisible.Contains("_parent=\"Apiv\"") && invisible.Contains("DataA={0}")
                        && invisible.Contains("Dur={0}") && invisible.Contains("HeroDur={0}"),
                $"{project} W3FI uses Apiv fields");
            for (var i = 0; i < sightValues.Length; i++)
            {
                var suffix = "0123456789ABCDEFGHIJ"[i];
                var add = IniBlockLines(ini, $"W3A{suffix}");
                var sub = IniBlockLines(ini, $"W3B{suffix}");
                var detect = IniBlockLines(ini, $"W3C{suffix}");
                var range = (i + 1) * 100;
                Check.That(add.Contains("_parent=\"AIsi\"") && add.Contains("levels=1") && add.Contains($"DataA={{{sightValues[i]}}}"),
                    $"{project} W3A{suffix} sight add fields");
                Check.That(sub.Contains("_parent=\"AIsi\"") && sub.Contains("levels=1") && sub.Contains($"DataA={{-{sightValues[i]}}}"),
                    $"{project} W3B{suffix} sight sub fields");
                Check.That(detect.Contains("_parent=\"Adts\"") && detect.Contains($"Rng={range}")
                            && !detect.Any(l => l.StartsWith("Rng={", StringComparison.Ordinal)),
                    $"{project} W3C{suffix} detect fields use scalar Rng");
            }
            Check.That(!ini.Contains("W3FJ"), $"{project} ability.ini does not define unused invulnerable ability");
        }

        var assembly = CompileNative(new[]
        {
            CompilationTest.Read("War3Frame/Src/Systems/Native/UnitAbilityProjectionNativeSystem.cs")
        }, AbilityProjectionStubs);
        var nativeType = assembly.GetType("War3Frame.Systems.Native.UnitAbilityProjectionNativeSystem")!;
        var recording = assembly.GetType("War3Frame.NativeRecording")!;
        var calls = (List<string>)recording.GetField("Calls")!.GetValue(null)!;
        calls.Clear();

        var store = new EntityStore();
        var unit = store.CreateEntity(new UnitNative { unit = new JUnit(20), player = new JPlayer(0) });
        var root = new SystemRoot(store);
        root.Add(new AttrCalculationSystem());
        root.Add(new ControlStateTransitionSystem());
        root.Add((BaseSystem)Activator.CreateInstance(nativeType)!);
        root.Update(new UpdateTick(.02f, .02f));
        Check.That(calls.Count == 0, "no projection attributes means no native ability calls");

        // 隐身：进入/离开
        var invisibleSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.Invisible, invisibleSource, ModifyType.Flat, 1f);
        root.Update(new UpdateTick(.02f, .04f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3FI")}" }),
            $"invisibility adds native ability once: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(invisibleSource);
        root.Update(new UpdateTick(.02f, .06f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3FI")}" }),
            $"invisibility leaves once: {string.Join(",", calls)}");

        // 无敌：进入/离开（ECS 无敌与原生标准 Avul 投影并存）
        var invulnSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.Invulnerable, invulnSource, ModifyType.Flat, 1f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .08f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("Avul")}" }),
            $"invulnerable adds native ability once: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(invulnSource);
        root.Update(new UpdateTick(.02f, .10f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("Avul")}" }),
            $"invulnerable leaves once: {string.Join(",", calls)}");

        // 无敌：单位模板自带 Avul 时解除投影不得移除原作者能力
        var preexisting = new JUnit(21);
        recording.GetMethod("SetLevel")!.Invoke(null, new object[] { preexisting, FourCc.ToId("Avul"), 1 });
        var unit2 = store.CreateEntity(new UnitNative { unit = preexisting, player = new JPlayer(0) });
        var invulnSource2 = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(unit2, AttributeHelper.Invulnerable, invulnSource2, ModifyType.Flat, 1f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .12f));
        Check.That(calls.Count == 0, $"pre-existing Avul is not re-added: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(invulnSource2);
        root.Update(new UpdateTick(.02f, .13f));
        Check.That(calls.Count == 0, $"pre-existing Avul is preserved on release: {string.Join(",", calls)}");

        // 显隐侦测半径：650 取整到 700，移除恢复
        var detectSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.DetectRange, detectSource, ModifyType.Flat, 650f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .12f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3C6")}" }),
            $"detect range rounds to 700 ability: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(detectSource);
        root.Update(new UpdateTick(.02f, .14f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3C6")}" }),
            $"detect range removal drops ability: {string.Join(",", calls)}");

        // 视野加成：+350 分解为 300+50；负值走 SUB 能力
        var sightSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.SightBonus, sightSource, ModifyType.Flat, 350f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .16f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[] { $"add:{FourCc.ToId("W3A9")}", $"add:{FourCc.ToId("W3AC")}" }.OrderBy(c => c)),
            $"sight bonus decomposes into gradient abilities: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(sightSource);
        root.Update(new UpdateTick(.02f, .18f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[] { $"remove:{FourCc.ToId("W3A9")}", $"remove:{FourCc.ToId("W3AC")}" }.OrderBy(c => c)),
            $"sight bonus removal removes gradient abilities: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.SightBonus, sightSource, ModifyType.Flat, -350f);
        root.Update(new UpdateTick(.02f, .20f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[] { $"add:{FourCc.ToId("W3B9")}", $"add:{FourCc.ToId("W3BC")}" }.OrderBy(c => c)),
            $"negative sight bonus uses subtract abilities: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(sightSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .22f));

        // 视野加成：+10000 分解为 5000+4000+1000，每档能力只用一次
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.SightBonus, sightSource, ModifyType.Flat, 10000f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .23f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[]
            {
                $"add:{FourCc.ToId("W3AJ")}", $"add:{FourCc.ToId("W3AI")}", $"add:{FourCc.ToId("W3AF")}"
            }.OrderBy(c => c)),
            $"large sight bonus uses distinct gradient abilities: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(sightSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .24f));
        Check.That(calls.Count == 3 && calls.All(c => c.StartsWith("remove:")),
            $"large sight bonus removal clears all gradient abilities: {string.Join(",", calls)}");
        calls.Clear();

        // 冻结：时间缩放 0 + 可选顶点色，解除恢复
        var freezeSource = store.CreateEntity();
        unit.AddComponent(new UnitFreezeTint { red = 10, green = 20, blue = 30, alpha = 200 });
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.Freeze, freezeSource, ModifyType.Flat, 1f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .24f));
        Check.That(calls.SequenceEqual(new[] { "ts:0", "color:10,20,30,200" }),
            $"freeze projects time scale zero and tint: {string.Join(",", calls)}");
        Check.That(HasNativeRequest(store, ControlType.Pause, true),
            "freeze composes Pause native request like stun");
        calls.Clear();
        ModifyHelper.RemoveModifiersFromSource(freezeSource);
        root.Update(new UpdateTick(.02f, .26f));
        Check.That(calls.SequenceEqual(new[] { "ts:1", "color:255,255,255,255" }),
            $"freeze release restores time scale and white color: {string.Join(",", calls)}");
        Check.That(HasNativeRequest(store, ControlType.Pause, false),
            "freeze release composes Pause native request false");

        // 视野直接换符号（不经过 0）：先移除旧符号梯度，再添加新符号梯度。
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.SightBonus, sightSource, ModifyType.Flat, 350f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .28f));
        ModifyHelper.RemoveModifiersFromSource(sightSource);
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.SightBonus, sightSource, ModifyType.Flat, -350f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .30f));
        var signSwitch = new[] { $"remove:{FourCc.ToId("W3A9")}", $"remove:{FourCc.ToId("W3AC")}", $"add:{FourCc.ToId("W3B9")}", $"add:{FourCc.ToId("W3BC")}" };
        Check.That(calls.OrderBy(c => c).SequenceEqual(signSwitch.OrderBy(c => c)),
            $"sight sign switches directly without zero step: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(sightSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .32f));

        // 视野取整规则：0.5 远离零取整到 +1；2.5 到 +3。
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.SightBonus, sightSource, ModifyType.Flat, 0.5f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .34f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3A0")}" }),
            $"half bonus rounds away from zero: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(sightSource);
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.SightBonus, sightSource, ModifyType.Flat, 2.5f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .36f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[] { $"remove:{FourCc.ToId("W3A0")}", $"add:{FourCc.ToId("W3A2")}" }.OrderBy(c => c)),
            $"half bonus switches to rounded value: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(sightSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .38f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3A2")}" }),
            $"rounded half bonus removal clears ability: {string.Join(",", calls)}");

        // 显隐侦测：1..49 视为无侦测；50 取整到 100。非零档位直接换档先移旧档再添新档；移除失败保留旧档重试。
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.DetectRange, detectSource, ModifyType.Flat, 49f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .40f));
        Check.That(calls.Count == 0, $"detect below 50 rounds to none: {string.Join(",", calls)}");
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.DetectRange, detectSource, ModifyType.Flat, 1f);
        root.Update(new UpdateTick(.02f, .42f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3C0")}" }),
            $"detect 50 rounds to 100 ability: {string.Join(",", calls)}");
        calls.Clear();
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.DetectRange, detectSource, ModifyType.Flat, 700f);
        root.Update(new UpdateTick(.02f, .44f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[] { $"remove:{FourCc.ToId("W3C0")}", $"add:{FourCc.ToId("W3C7")}" }.OrderBy(c => c)),
            $"detect switches from 100 to 800: {string.Join(",", calls)}");
        recording.GetField("FailRemoveCount")!.SetValue(null, 1);
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.DetectRange, detectSource, ModifyType.Flat, 100f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .46f));
        Check.That(calls.SequenceEqual(new[] { $"removefail:{FourCc.ToId("W3C7")}" }),
            $"failed detect removal keeps old ability: {string.Join(",", calls)}");
        Check.That(recording.GetMethod("GetLevel")!.Invoke(null, new object[] { unit.GetComponent<UnitNative>().unit, FourCc.ToId("W3C7") }) is int oldLevel && oldLevel == 1,
            "old detect ability remains present after failed removal");
        calls.Clear();
        root.Update(new UpdateTick(.02f, .48f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3C7")}", $"add:{FourCc.ToId("W3C8")}" }),
            $"detect removal retries before adding new tier: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(detectSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .50f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3C8")}" }),
            $"detect cleanup removes current tier: {string.Join(",", calls)}");

        // 多来源叠加：仅在最终值 0↔正跳变时切换一次。
        var multiUnit = store.CreateEntity(new UnitNative { unit = new JUnit(30), player = new JPlayer(0) });
        var invA = store.CreateEntity();
        var invB = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(multiUnit, AttributeHelper.Invisible, invA, ModifyType.Flat, 1f);
        ModifyHelper.AddModifierToUnit(multiUnit, AttributeHelper.Invisible, invB, ModifyType.Flat, 1f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .52f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3FI")}" }),
            $"multi-source invisibility adds once: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(invA);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .54f));
        Check.That(calls.Count == 0, $"remaining invisibility source keeps ability: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(invB);
        root.Update(new UpdateTick(.02f, .56f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3FI")}" }),
            $"last invisibility source removes ability once: {string.Join(",", calls)}");

        // 无 UnitNative / 零句柄：不调用原生也不写投影状态。
        var zeroUnit = store.CreateEntity(new UnitNative { unit = new JUnit(0), player = new JPlayer(0) });
        var zeroSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(zeroUnit, AttributeHelper.Invisible, zeroSource, ModifyType.Flat, 1f);
        var noNative = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(noNative, AttributeHelper.Invisible, zeroSource, ModifyType.Flat, 1f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .58f));
        Check.That(calls.Count == 0 && !zeroUnit.HasComponent<UnitNativeAbilityProjectionState>(),
            $"zero handle and missing UnitNative skip projection: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(zeroSource);

        // 原生增删失败：不记为成功，下一帧重试；Avul 只有在投影真正添加成功后才取得所有权。
        var retryUnit = store.CreateEntity(new UnitNative { unit = new JUnit(31), player = new JPlayer(0) });
        var retrySource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(retryUnit, AttributeHelper.Invisible, retrySource, ModifyType.Flat, 1f);
        recording.GetField("FailAddCount")!.SetValue(null, 1);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .60f));
        Check.That(calls.SequenceEqual(new[] { $"addfail:{FourCc.ToId("W3FI")}" })
                    && !retryUnit.HasComponent<UnitNativeAbilityProjectionState>(),
            $"failed invisible add is not recorded as applied: {string.Join(",", calls)}");
        calls.Clear();
        root.Update(new UpdateTick(.02f, .62f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3FI")}" })
                    && retryUnit.GetComponent<UnitNativeAbilityProjectionState>().invisibleApplied,
            $"failed invisible add retries next tick: {string.Join(",", calls)}");

        var retryInvulnSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(retryUnit, AttributeHelper.Invulnerable, retryInvulnSource, ModifyType.Flat, 1f);
        recording.GetField("FailAddCount")!.SetValue(null, 1);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .64f));
        Check.That(calls.SequenceEqual(new[] { $"addfail:{FourCc.ToId("Avul")}" })
                    && !retryUnit.GetComponent<UnitNativeAbilityProjectionState>().invulnerableAddedByProjection,
            $"failed Avul add does not claim ownership: {string.Join(",", calls)}");
        calls.Clear();
        root.Update(new UpdateTick(.02f, .66f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("Avul")}" })
                    && retryUnit.GetComponent<UnitNativeAbilityProjectionState>().invulnerableAddedByProjection,
            $"failed Avul add retries and claims ownership: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(retryInvulnSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .68f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("Avul")}" }),
            $"owned Avul is removed on release: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(retrySource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .70f));

        // 原生重置导致已应用能力丢失 & 换绑句柄：周期核对/句柄变更后重新投影。
        var driftUnit = store.CreateEntity(new UnitNative { unit = new JUnit(33), player = new JPlayer(0) });
        var driftSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(driftUnit, AttributeHelper.Invisible, driftSource, ModifyType.Flat, 1f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, .72f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3FI")}" }),
            $"drift probe invisible applied: {string.Join(",", calls)}");
        recording.GetMethod("SetLevel")!.Invoke(null, new object[] { driftUnit.GetComponent<UnitNative>().unit, FourCc.ToId("W3FI"), 0 });
        calls.Clear();
        root.Update(new UpdateTick(2f, 2.72f));
        Check.That(calls.Contains($"add:{FourCc.ToId("W3FI")}"),
            $"periodic verify re-adds lost native ability: {string.Join(",", calls)}");
        calls.Clear();
        driftUnit.AddComponent(new UnitNative { unit = new JUnit(34), player = new JPlayer(0) });
        root.Update(new UpdateTick(.02f, 2.74f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3FI")}" }),
            $"handle rebind resets projection state and re-applies: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(driftSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 2.76f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3FI")}" }),
            $"handle rebind release removes ability from new handle: {string.Join(",", calls)}");

        // 视野梯度部分添加失败：成功档位记入位图，立即归零时只移除已应用档位，不残留也不再移除失败档位。
        var partialUnit = store.CreateEntity(new UnitNative { unit = new JUnit(35), player = new JPlayer(0) });
        var partialSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(partialUnit, AttributeHelper.SightBonus, partialSource, ModifyType.Flat, 350f);
        recording.GetField("FailAddCount")!.SetValue(null, 1);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 2.78f));
        Check.That(calls.SequenceEqual(new[] { $"addfail:{FourCc.ToId("W3A9")}", $"add:{FourCc.ToId("W3AC")}" })
                    && partialUnit.GetComponent<UnitNativeAbilityProjectionState>().sightMask == 1UL << 12,
            $"partial sight add records only applied tier: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(partialSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 2.80f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3AC")}" })
                    && partialUnit.GetComponent<UnitNativeAbilityProjectionState>().sightMask == 0,
            $"partial sight release removes only applied tier: {string.Join(",", calls)}");

        // 核对轮与解除同帧且旧档移除失败：不得补回本轮已移除的档位。
        var verifyUnit = store.CreateEntity(new UnitNative { unit = new JUnit(36), player = new JPlayer(0) });
        var verifySource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(verifyUnit, AttributeHelper.SightBonus, verifySource, ModifyType.Flat, 350f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 2.82f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3A9")}", $"add:{FourCc.ToId("W3AC")}" }),
            $"verify probe sight applies both tiers: {string.Join(",", calls)}");
        recording.GetField("FailRemoveCount")!.SetValue(null, 1);
        ModifyHelper.RemoveModifiersFromSource(verifySource);
        calls.Clear();
        root.Update(new UpdateTick(2f, 4.82f));
        Check.That(calls.SequenceEqual(new[] { $"removefail:{FourCc.ToId("W3A9")}", $"remove:{FourCc.ToId("W3AC")}" })
                    && verifyUnit.GetComponent<UnitNativeAbilityProjectionState>().sightMask == 1UL << 9,
            $"verify tick does not re-add tier removed during release: {string.Join(",", calls)}");
        calls.Clear();
        root.Update(new UpdateTick(.02f, 4.84f));
        Check.That(calls.SequenceEqual(new[] { $"remove:{FourCc.ToId("W3A9")}" })
                    && verifyUnit.GetComponent<UnitNativeAbilityProjectionState>().sightMask == 0,
            $"failed removal retries on next tick: {string.Join(",", calls)}");

        // 核对补回失败后立即解除：状态已清空，解除不产生残留调用。
        var verifyFailUnit = store.CreateEntity(new UnitNative { unit = new JUnit(37), player = new JPlayer(0) });
        var verifyFailSource = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(verifyFailUnit, AttributeHelper.SightBonus, verifyFailSource, ModifyType.Flat, 350f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 4.86f));
        Check.That(calls.SequenceEqual(new[] { $"add:{FourCc.ToId("W3A9")}", $"add:{FourCc.ToId("W3AC")}" }),
            $"verify failure probe sight applies both tiers: {string.Join(",", calls)}");
        var verifyFailNative = verifyFailUnit.GetComponent<UnitNative>().unit;
        recording.GetMethod("SetLevel")!.Invoke(null, new object[] { verifyFailNative, FourCc.ToId("W3A9"), 0 });
        recording.GetMethod("SetLevel")!.Invoke(null, new object[] { verifyFailNative, FourCc.ToId("W3AC"), 0 });
        recording.GetField("FailAddCount")!.SetValue(null, 2);
        calls.Clear();
        root.Update(new UpdateTick(2f, 6.86f));
        Check.That(calls.SequenceEqual(new[] { $"addfail:{FourCc.ToId("W3A9")}", $"addfail:{FourCc.ToId("W3AC")}" })
                    && verifyFailUnit.GetComponent<UnitNativeAbilityProjectionState>().sightMask == 0,
            $"failed verify re-add clears applied tiers: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(verifyFailSource);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 6.88f));
        Check.That(calls.Count == 0 && verifyFailUnit.GetComponent<UnitNativeAbilityProjectionState>().sightMask == 0,
            $"release after failed verify re-add produces no residual native calls: {string.Join(",", calls)}");

        // 核对轮中同单位另一项投影发生变更，仍必须补回目标仍生效但已丢失的能力。
        var shadowUnit = store.CreateEntity(new UnitNative { unit = new JUnit(38), player = new JPlayer(0) });
        var shadowSource = store.CreateEntity();
        var shadowPlus = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(shadowUnit, AttributeHelper.Invisible, shadowSource, ModifyType.Flat, 1f);
        ModifyHelper.AddModifierToUnit(shadowUnit, AttributeHelper.DetectRange, shadowSource, ModifyType.Flat, 700f);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 6.90f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[] { $"add:{FourCc.ToId("W3FI")}", $"add:{FourCc.ToId("W3C6")}" }.OrderBy(c => c)),
            $"verify-shadow probe applies invisible and detect: {string.Join(",", calls)}");
        recording.GetMethod("SetLevel")!.Invoke(null, new object[] { shadowUnit.GetComponent<UnitNative>().unit, FourCc.ToId("W3FI"), 0 });
        ModifyHelper.AddModifierToUnit(shadowUnit, AttributeHelper.DetectRange, shadowPlus, ModifyType.Flat, 100f);
        calls.Clear();
        root.Update(new UpdateTick(2f, 8.90f));
        var shadowExpected = new[] { $"remove:{FourCc.ToId("W3C6")}", $"add:{FourCc.ToId("W3C7")}", $"add:{FourCc.ToId("W3FI")}" };
        Check.That(calls.OrderBy(c => c).SequenceEqual(shadowExpected.OrderBy(c => c)),
            $"verify tick still restores lost invisible when another projection changes: {string.Join(",", calls)}");
        ModifyHelper.RemoveModifiersFromSource(shadowSource);
        ModifyHelper.RemoveModifiersFromSource(shadowPlus);
        calls.Clear();
        root.Update(new UpdateTick(.02f, 8.92f));
        Check.That(calls.OrderBy(c => c).SequenceEqual(new[] { $"remove:{FourCc.ToId("W3FI")}", $"remove:{FourCc.ToId("W3C7")}" }.OrderBy(c => c)),
            $"verify-shadow cleanup removes projected abilities: {string.Join(",", calls)}");
    }

    /// <summary>取 w3x2lni table ini 中某个 [code] 段的去空行列表；找不到返回空数组。</summary>
    private static string[] IniBlockLines(string ini, string code)
    {
        var lines = ini.Replace("\r\n", "\n").Split('\n');
        var start = Array.FindIndex(lines, l => l.Trim() == $"[{code}]");
        if (start < 0)
            return Array.Empty<string>();
        var block = new List<string>();
        for (var i = start + 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith('['))
                break;
            if (line.Length > 0)
                block.Add(line);
        }
        return block.ToArray();
    }

    private static bool HasNativeRequest(EntityStore store, ControlType type, bool entered)
    {
        var found = false;
        store.Query<ControlStateNativeRequest>().ForEachEntity((ref ControlStateNativeRequest req, Entity _) =>
        {
            if (req.controlType == type && req.entered == entered)
                found = true;
        });
        return found;
    }

    private static PlayerNative Player(EntityStore store, int index)
    {
        var entity = store.CreateEntity();
        var player = new PlayerNative { index = index, getentity = entity };
        entity.AddComponent(player);
        return player;
    }

    private static Entity Owned(EntityStore store, PlayerNative player, float x)
        => store.CreateEntity(new Position(x, 0, 0),
            new UnitOwner { player = player.getentity },
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });

    private static Assembly CompileNative(string[] sources, string stubs)
    {
        var all = new List<string>
        {
            "global using System; global using System.Collections.Generic;",
            stubs
        };
        all.AddRange(sources);
        return CompilationTest.Emit(CompilationTest.Create(all.ToArray()));
    }

    private const string NativeUnitStubs = """
        namespace War3Frame {
            public static class NativeRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
            }
            public static class JassApi {
                public static void SetUnitState(JUnit u, int s, float v) { }
                public static float GetUnitX(JUnit u) => 0f;
                public static float GetUnitY(JUnit u) => 0f;
                public static int OrderId(string order) => 0;
                public static int GetUnitCurrentOrder(JUnit u) => 0;
                public static void SetUnitMoveSpeed(JUnit u, float speed)
                    => NativeRecording.Calls.Add("speed:" + speed.ToString("0.###"));
                public static float GetUnitDefaultMoveSpeed(JUnit u) {
                    NativeRecording.Calls.Add("defspeed");
                    return 250f;
                }
            }
            public static class Blizzard {
                public const int UNIT_STATE_LIFE = 0;
                public const int UNIT_STATE_MANA = 1;
            }
        }
        """;

    private const string LightningStubs = """
        namespace War3Frame {
            public static class NativeRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
                public static int NextId = 100;
                public static bool ThrowColor;
                public static int DestroyFailuresRemaining;
            }
            public static class HandleHelper {
                public static void HandleAdd(JHandle h) => NativeRecording.Calls.Add("add:" + h.Handle.ToInt32());
                public static void HandleRemove(JHandle h) => NativeRecording.Calls.Add("remove:" + h.Handle.ToInt32());
            }
            public static class JassApi {
                public static JLightning AddLightningEx(string code, bool check,
                    float x1, float y1, float z1, float x2, float y2, float z2) {
                    var id = NativeRecording.NextId++;
                    NativeRecording.Calls.Add("create:" + id);
                    return new JLightning(id);
                }
                public static bool SetLightningColor(JLightning bolt, float r, float g, float b, float a) {
                    if (NativeRecording.ThrowColor)
                        throw new InvalidOperationException("color native unavailable");
                    NativeRecording.Calls.Add("color:" + bolt.Handle.ToInt32());
                    return true;
                }
                public static bool DestroyLightning(JLightning bolt) {
                    if (NativeRecording.DestroyFailuresRemaining > 0) {
                        NativeRecording.DestroyFailuresRemaining--;
                        NativeRecording.Calls.Add("destroyfail:" + bolt.Handle.ToInt32());
                        return false;
                    }
                    NativeRecording.Calls.Add("destroy:" + bolt.Handle.ToInt32());
                    return true;
                }
            }
        }
        """;

    private const string EffectStubs = """
        namespace War3Frame {
            public static class NativeRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
                public static int NextHandle = 1;
            }
            public static class HandleHelper {
                public static void HandleAdd(JHandle h)
                    => NativeRecording.Calls.Add("add:" + h.Handle.ToInt32());
                public static void HandleRemove(JHandle h)
                    => NativeRecording.Calls.Add("remove:" + h.Handle.ToInt32());
            }
            public static class JassApi {
                public static JEffect AddSpecialEffect(string model, float x, float y) {
                    NativeRecording.Calls.Add("create:point");
                    return new JEffect(NativeRecording.NextHandle++);
                }
                public static JEffect AddSpecialEffectTarget(string model, JUnit u, string p) {
                    NativeRecording.Calls.Add("create:attach");
                    return new JEffect(NativeRecording.NextHandle++);
                }
                public static void DestroyEffect(JEffect e)
                    => NativeRecording.Calls.Add("destroy:" + e.Handle.ToInt32());
            }
            public static class YDApi {
                public static void EXSetEffectXY(JEffect e, float x, float y) { }
                public static void EXSetEffectZ(JEffect e, float z) { }
                public static void EXSetEffectSize(JEffect e, float value) { }
                public static void EXSetEffectSpeed(JEffect e, float v) { }
                public static void EXEffectMatReset(JEffect e) { }
                public static void EXEffectMatRotateX(JEffect e, float v) { }
                public static void EXEffectMatRotateY(JEffect e, float v) { }
                public static void EXEffectMatRotateZ(JEffect e, float v) { }
            }
            public static class KKApi {
                public static void DzSetEffectVertexAlpha(JEffect e, int a) { }
                public static void DzSetEffectVertexColor(JEffect e, int c) { }
                public static void DzSetEffectTeamColor(JEffect e, int c) { }
                public static void DzSetEffectVisible(JEffect e, bool v) { }
                public static void DzPlayEffectAnimation(JEffect e, string a, string l) { }
            }
            public static class DzApi { public static int DzGetColor(int r, int g, int b, int a) => 0; }
        }
        """;

    private const string FormStubs = """
        namespace War3Frame {
            public static class NativeRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
            }
            public static class DzApi {
                public static void DzSetUnitModel(JUnit u, string path)
                    => NativeRecording.Calls.Add("model:" + path);
            }
        }
        """;

    private const string AbilityProjectionStubs = """
        namespace War3Frame {
            public static class NativeRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
                public static readonly System.Collections.Generic.Dictionary<(IntPtr, int), int> Levels = new();
                public static int FailAddCount;
                public static int FailRemoveCount;
                public static void SetLevel(JUnit u, int id, int level) => Levels[(u.Handle, id)] = level;
                public static int GetLevel(JUnit u, int id) => Levels.TryGetValue((u.Handle, id), out var level) ? level : 0;
            }
            public static class JassApi {
                public static int GetUnitAbilityLevel(JUnit u, int id)
                    => NativeRecording.Levels.TryGetValue((u.Handle, id), out var level) ? level : 0;
                public static bool UnitAddAbility(JUnit u, int id) {
                    if (NativeRecording.FailAddCount > 0) {
                        NativeRecording.FailAddCount--;
                        NativeRecording.Calls.Add("addfail:" + id);
                        return false;
                    }
                    NativeRecording.Calls.Add("add:" + id);
                    NativeRecording.Levels[(u.Handle, id)] = 1;
                    return true;
                }
                public static bool UnitRemoveAbility(JUnit u, int id) {
                    if (NativeRecording.FailRemoveCount > 0) {
                        NativeRecording.FailRemoveCount--;
                        NativeRecording.Calls.Add("removefail:" + id);
                        return false;
                    }
                    NativeRecording.Calls.Add("remove:" + id);
                    NativeRecording.Levels[(u.Handle, id)] = 0;
                    return true;
                }
                public static void SetUnitTimeScale(JUnit u, float v)
                    => NativeRecording.Calls.Add("ts:" + v.ToString("0.###"));
                public static void SetUnitVertexColor(JUnit u, int r, int g, int b, int a)
                    => NativeRecording.Calls.Add($"color:{r},{g},{b},{a}");
            }
        }
        """;

    private const string RemovalStubs = """
        namespace War3Frame {
            public static class NativeRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
            }
            public static class HandleHelper {
                public static void HandleRemove(JHandle h)
                    => NativeRecording.Calls.Add("remove");
            }
            public static class JassApi {
                public static int GetHandleId(JHandle h) => h.Handle.ToInt32();
                public static void KillUnit(JUnit u) => NativeRecording.Calls.Add("kill");
                public static void RemoveUnit(JUnit u) => NativeRecording.Calls.Add("removeunit");
                public static void SetUnitState(JUnit u, int s, float v) { }
                public static float GetUnitX(JUnit u) => 0f;
                public static float GetUnitY(JUnit u) => 0f;
                public static int OrderId(string order) => 0;
                public static int GetUnitCurrentOrder(JUnit u) => 0;
                public static void SetUnitMoveSpeed(JUnit u, float speed) { }
                public static float GetUnitDefaultMoveSpeed(JUnit u) => 250f;
            }
            public static class Blizzard {
                public const int UNIT_STATE_LIFE = 0;
                public const int UNIT_STATE_MANA = 1;
            }
            public static class DzApi {
                public static void DzSetUnitModel(JUnit u, string path)
                    => NativeRecording.Calls.Add("model:" + path);
                public static void DzUnitDisableAttack(JUnit u, bool v) { }
            }
        }
        """;

    private const string NativeControlStubs = """
        namespace War3Frame {
            public static class NativeRecording {
                public static readonly System.Collections.Generic.List<string> Calls = new();
                public static readonly System.Collections.Generic.Dictionary<int, int> AbilityLevels = new();
            }
            public static class JassApi {
                public static int GetUnitAbilityLevel(JUnit u, int abil) => 0;
                public static bool UnitAddAbility(JUnit u, int abil) => true;
                public static bool UnitRemoveAbility(JUnit u, int abil) => true;
                public static bool IssueImmediateOrder(JUnit u, string order) => true;
                public static bool IssuePointOrder(JUnit u, string order, float x, float y) => true;
                public static void PauseUnit(JUnit u, bool v) { }
                public static void ShowUnit(JUnit u, bool v) { }
                public static void SetUnitPathing(JUnit u, bool v)
                    => NativeRecording.Calls.Add("path:" + v);
            }
            public static class DzApi {
                public static void DzUnitDisableAttack(JUnit u, bool v)
                    => NativeRecording.Calls.Add("disableattack:" + v);
            }
        }
        """;
}
