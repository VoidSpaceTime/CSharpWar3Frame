using System.Globalization;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Components.Item;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Src.Systems;
using War3Frame.Src.Systems.Time;
using War3Frame.Systems.Time;
using War3Frame.Src.Systems.Unit;
using War3Frame.Systems;
using War3Frame.Systems.Native;
using War3Frame.Systems.Unit;

namespace War3Frame.Regression;

/// <summary>fix-runtime-correctness 的缺陷回归：每条断言对应 proposal 中的一个编号�?/summary>
internal static class RuntimeCorrectnessRegression
{
    private const string Group = "correctness";

    /// <summary>注册运行时正确性回归场景�?/summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new(Group, "A1-move-override-keeps-new-command", MoveOverrideKeepsNewCommand));
        tests.Add(new(Group, "A1-move-task-ignores-stale-override", MoveTaskIgnoresStaleOverride));
        tests.Add(new(Group, "A2-stale-arrival-does-not-start-cast", StaleArrivalDoesNotStartCast));
        tests.Add(new(Group, "A3-cancelled-cast-move-leaves-no-residue", CancelledCastMoveLeavesNoResidue));
        tests.Add(new(Group, "A3-cast-move-follows-target", CastMoveFollowsTarget));
        tests.Add(new(Group, "A3-replaced-cast-move-cancels-cast", ReplacedCastMoveCancelsCast));
        tests.Add(new(Group, "A4-new-request-replaces-current-cast", NewRequestReplacesCurrentCast));
        tests.Add(new(Group, "A5-dead-caster-and-mover", DeadCasterAndMover));
        tests.Add(new(Group, "A6-committed-interrupt-enters-cooldown", CommittedInterruptEntersCooldown));
        tests.Add(new(Group, "A7-in-range-cast-uses-target-position", InRangeCastUsesTargetPosition));
        tests.Add(new(Group, "A8-removing-ability-mid-cast", RemovingAbilityMidCast));
        tests.Add(new(Group, "B1-remove-by-key-outside-query", RemoveByKeyOutsideQuery));
        tests.Add(new(Group, "B2-sourceless-damage", SourcelessDamage));
        tests.Add(new(Group, "B3-sync-request-deleted-on-throw", SyncRequestDeletedOnThrow));
        tests.Add(new(Group, "C1-no-health-not-killed", NoHealthNotKilled));
        tests.Add(new(Group, "C2-corpse-no-regen-no-heal", CorpseNoRegenNoHeal));
        tests.Add(new(Group, "C3-reborn-and-pool-restore-health", RebornAndPoolRestoreHealth));
        tests.Add(new(Group, "C4-aura-skips-dead", AuraSkipsDead));
        tests.Add(new(Group, "C5-chain-skips-corpse", ChainSkipsCorpse));
        tests.Add(new(Group, "C6-current-clamped-when-max-drops", CurrentClampedWhenMaxDrops));
        tests.Add(new(Group, "R1-buff-dot-deals-damage", BuffDotDealsDamage));
        tests.Add(new(Group, "R2-spatial-query-skips-deleted", SpatialQuerySkipsDeleted));
        tests.Add(new(Group, "R4-negative-final-clamps", NegativeFinalDoesNotThrow));
        tests.Add(new(Group, "R4-negative-regen-kills", NegativeRegenDepletionKills));
        tests.Add(new(Group, "R5-sync-format-culture-independent", SyncFormatIsCultureIndependent));
        tests.Add(new(Group, "R3-effects-survive-deleted-source", EffectSourceDeleted));
        tests.Add(new(Group, "S1-channel-stops-when-target-lost", ChannelStopsWhenTargetLost));
        tests.Add(new(Group, "S4-slot-behaviors-fire", SlotBehaviorsFireOnGrantAndRemove));
        tests.Add(new(Group, "T1-event-marker-carries-actors", EventMarkerCarriesActors));
        tests.Add(new(Group, "T2-trigger-actions-write-intents", TriggerActionsWriteIntents));
        tests.Add(new(Group, "T5-trigger-spec-validation", TriggerSpecValidation));
        tests.Add(new(Group, "T3-trigger-chain-depth", TriggerChainDepthIsBounded));
        tests.Add(new(Group, "AURA-binder-adds-and-refreshes", AuraBinderAddsAndRefreshes));
        tests.Add(new(Group, "AURA-binder-removes-permanent-on-leave", AuraBinderRemovesPermanentOnLeave));
        tests.Add(new(Group, "AURA-binder-keeps-timed-on-leave", AuraBinderKeepsTimedOnLeave));
        tests.Add(new(Group, "AURA-binder-keeps-covered-buff", AuraBinderKeepsBuffCoveredByAnotherEmitter));
        tests.Add(new(Group, "AURA-ground-area-uses-binder", GroundAreaUsesAuraBinder));
        tests.Add(new(Group, "AURA-membership-events", AuraEmitsMembershipEvents));
        tests.Add(new(Group, "E2-projectile-model-visual", ProjectileModelCreatesVisual));
        tests.Add(new(Group, "B1-buff-refresh-respects-absorb", BuffRefreshRespectsControlAbsorb));
        tests.Add(new(Group, "I1-consumable-consumed-at-cast", ConsumableItemIsConsumedAtCastCommit));
        tests.Add(new(Group, "SPATIAL-query-bounds", SpatialQueryBoundsAreBounded));
        tests.Add(new(Group, "UI-ignore-control-not-hit", IgnoreControlDoesNotWinHit));
        tests.Add(new(Group, "UI-destroy-clears-pointer-state", DestroyClearsPointerState));
        tests.Add(new(Group, "UI-multi-panel-hit", MultiPanelHitUsesLayerRoots));
        tests.Add(new(Group, "UI-dynamic-panel-after-build", PanelAddedAfterBuildIsAttached));
        tests.Add(new(Group, "UI-context-isolation", ContextIsolation));
        tests.Add(new(Group, "UI-context-input-isolation", ContextInputIsolation));
        tests.Add(new(Group, "UI-layout-dirty-flush", LayoutDirtyFlush));
        tests.Add(new(Group, "UI-layout-min-expand", LayoutMinAndExpand));
        tests.Add(new(Group, "UI-adaptive-scale", AdaptiveScaleUsesClientSize));
        tests.Add(new(Group, "UI-theme-text", ThemeAppliesTextStyle));
        tests.Add(new(Group, "UI-focus-context", FocusIsPerContext));
        tests.Add(new(Group, "UI-scroll-clamp", ScrollContainerClampsOffset));
        tests.Add(new(Group, "UI-textarea-template", TextAreaTemplateMode));
        tests.Add(new(Group, "UI-style-template-creation", StyleTemplateCreation));
        tests.Add(new(Group, "N1-native-null-string", NativeRejectsNullString));
        tests.Add(new(Group, "N2-native-zero-handle", NativeZeroHandleGuards));
        tests.Add(new(Group, "PLAYER-index-bounds", PlayerIndexBounds));
        tests.Add(new(Group, "UNIT-dispose-requires-disposing", DisposeRequiresDisposing));
        tests.Add(new(Group, "AURA-permanent-buff-drops-on-death", AuraDropsPermanentBuffOnDeath));
        tests.Add(new(Group, "UNIT-pool-clears-timed-buffs", PoolClearsTimedBuffs));
        tests.Add(new(Group, "SYNC-module-hardening", SyncModuleHardening));
        tests.Add(new(Group, "SYNC-batch-transport", SyncBatchTransport));
        tests.Add(new(Group, "SYNC-consume-before-native-defers", SyncConsumeBeforeNativeDefers));
        tests.Add(new(Group, "PROJECTILE-template-visual-cloned", ProjectileTemplateVisualIsCloned));
        tests.Add(new(Group, "ABILITY-passive-damage-triggers", AbilityPassiveDamageTriggers));
        tests.Add(new(Group, "ABILITY-passive-other-triggers", AbilityPassiveOtherTriggers));
        tests.Add(new(Group, "ABILITY-passive-chain-depth", AbilityPassiveChainDepth));
        tests.Add(new(Group, "ABILITY-interrupt-tag-lifetime", InterruptTagLifetime));
        tests.Add(new(Group, "ABILITY-cast-request-ownership", CastRequestOwnership));
        tests.Add(new(Group, "TRIGGER-condition-library", TriggerConditionLibrary));
        tests.Add(new(Group, "TRIGGER-action-library", TriggerActionLibrary));
        tests.Add(new(Group, "D1-permanent-buff-stacks", PermanentBuffStacks));
        tests.Add(new(Group, "D2-same-buff-id-different-attrs", SameBuffIdDifferentAttrs));
        tests.Add(new(Group, "D3-ability-contribution-removed", AbilityContributionRemoved));
        tests.Add(new(Group, "E1-parabolic-projectile", ParabolicProjectile));
        tests.Add(new(Group, "E2-line-parent-does-not-settle", LineParentDoesNotSettle));
        tests.Add(new(Group, "E3-child-effect-target-position", ChildEffectTargetPosition));
        tests.Add(new(Group, "E4-effect-pipeline-uses-owner-store", EffectPipelineUsesOwnerStore));
        tests.Add(new(Group, "E5-periodic-timing", PeriodicTiming));
        tests.Add(new(Group, "F1-group-query-reentrant", GroupQueryReentrant));
        tests.Add(new(Group, "F2-bootstrap-has-no-debug-output", BootstrapHasNoDebugOutput));
        tests.Add(new(Group, "F3-pump-drops-input-without-root", PumpDropsInputWithoutRoot));
        tests.Add(new(Group, "F4-pickup-same-slot", PickupSameSlot));
        FixConfirmedScanRuntimeRegression.Register(tests);
    }

    // ---------------- A 施法 / 移动 ----------------

    /// <summary>A1：原生单位移动中写入新命令，�?token 被顶替，新命令保留并下发�?/summary>
    private static void MoveOverrideKeepsNewCommand()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        unit.AddComponent(new UnitNative());
        var root = new SystemRoot(store);
        root.Add(new MoveSystem());

        UnitHelper.MoveToTask(unit, 1000, 0, 10);
        var first = unit.GetComponent<MoveCommand>().commandToken;
        root.Update(new UpdateTick(.1f, .1f));
        Check.That(unit.GetComponent<MoveExecutionState>().commandToken == first, "first command is issued");

        UnitHelper.MoveToTask(unit, 0, 1000, 10);
        var second = unit.GetComponent<MoveCommand>().commandToken;
        root.Update(new UpdateTick(.1f, .2f));

        Check.That(unit.TryGetComponent<MoveCommand>(out var command) && command.commandToken == second,
            "the replacing command survives");
        Check.That(unit.GetComponent<MoveOutcome>().commandToken == first
            && unit.GetComponent<MoveOutcome>().outcome == MoveOutcomeType.Overridden,
            "the override outcome carries the old token");
        Check.That(unit.GetComponent<MoveNativeRequest>().commandToken == second,
            "the replacing command is issued to native");
        Check.That(unit.GetComponent<MoveExecutionState>().commandToken == second,
            "execution state follows the new command");
    }

    /// <summary>A1/A2：移动任务被新任务替换时，旧 token 的顶替结果不取消新任务�?/summary>
    private static void MoveTaskIgnoresStaleOverride()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        unit.AddComponent(new UnitNative());
        var root = new SystemRoot(store);
        root.Add(new MoveSystem());
        root.Add(new MoveToTaskSystem());

        UnitHelper.MoveToTask(unit, 1000, 0, 10);
        root.Update(new UpdateTick(.1f, .1f));
        UnitHelper.MoveToTask(unit, 0, 1000, 10);
        root.Update(new UpdateTick(.1f, .2f));
        root.Update(new UpdateTick(.1f, .3f));

        Check.That(!unit.HasComponent<MoveTaskState>(), "the second task is neither completed nor cancelled");
        Check.That(unit.HasComponent<MoveCommand>() && unit.HasComponent<MoveContinuation>(),
            "the second task keeps moving");

        unit.GetComponent<Position>().y = 1000;
        root.Update(new UpdateTick(.1f, .4f));
        root.Update(new UpdateTick(.1f, .5f));
        Check.That(unit.TryGetComponent<MoveTaskState>(out var state) && state.completed,
            "the second task completes on arrival");
    }

    /// <summary>A2：单位身上遗留的旧到达结果不能让超距施法原地开始吟唱�?/summary>
    private static void StaleArrivalDoesNotStartCast()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = Ability(store, "a2", range: 100, castPoint: .1f);
        unit.AddComponent(new MoveOutcome { commandToken = -42, outcome = MoveOutcomeType.Arrived });
        var root = CastRoot(store);

        unit.AddComponent(new CastRequest { ability = ability, targetX = 2000 });
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(unit.TryGetComponent<CastState>(out var cast) && cast.phase == CastPhase.MovingToCast,
            "out-of-range cast moves first");
        Check.That(unit.HasComponent<MoveCommand>(), "the move command is kept");
    }

    /// <summary>A3：走位施法被眩晕取消后不留残留，解除眩晕后可以再次走位施法�?/summary>
    private static void CancelledCastMoveLeavesNoResidue()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = Ability(store, "a3", range: 100, castPoint: 5);
        var root = CastRoot(store);

        unit.AddComponent(new CastRequest { ability = ability, targetX = 1000 });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(unit.GetComponent<CastState>().phase == CastPhase.MovingToCast, "fixture walks to cast");

        var stun = AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Stun, 1);
        root.Update(new UpdateTick(.05f, .1f));
        root.Update(new UpdateTick(.05f, .15f));
        Check.That(!unit.HasComponent<CastState>(), "stun cancels the cast");
        Check.That(!unit.HasComponent<MoveOutcome>() && !unit.HasComponent<MoveContinuation>()
            && !unit.HasComponent<MoveCommand>(), "no move residue after cancellation");
        Check.That(ability.GetComponent<AbilityBase>().state == AbilityState.Ready, "ability returns to ready");

        ref var stunValue = ref stun.GetComponent<AttrValue>();
        stunValue.baseValue = 0;
        stunValue.finalValue = 0;
        unit.AddComponent(new CastRequest { ability = ability, targetX = 1000 });
        root.Update(new UpdateTick(.05f, .2f));
        Check.That(unit.TryGetComponent<CastState>(out var again) && again.phase == CastPhase.MovingToCast,
            "a second cast walks again");
        unit.GetComponent<Position>().x = 950;
        root.Update(new UpdateTick(.05f, .25f));
        root.Update(new UpdateTick(.05f, .3f));
        Check.That(unit.TryGetComponent<CastState>(out var arrived) && arrived.phase == CastPhase.Casting,
            "the second cast starts after arrival");
    }

    /// <summary>A3：走位施法期间目标移动超过阈值时，移动目标跟随更新�?/summary>
    private static void CastMoveFollowsTarget()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var target = Caster(store, 1000);
        var ability = Ability(store, "a3-follow", range: 100, castPoint: 5);
        var root = CastRoot(store);

        unit.AddComponent(new CastRequest { ability = ability, targetUnit = target });
        root.Update(new UpdateTick(.05f, .05f));
        Check.Near(unit.GetComponent<MoveCommand>().targetX, 1000, "walks toward the target");

        target.GetComponent<Position>().x = 1500;
        root.Update(new UpdateTick(.05f, .1f));
        Check.Near(unit.GetComponent<MoveCommand>().targetX, 1500, "move target follows the unit target");
        Check.Near(unit.GetComponent<CastState>().targetX, 1500, "cast target follows the unit target");
    }

    /// <summary>
    /// A3：走位施法的移动被其他命令替换时取消施法，不残留 MovingToCast�?
    /// (1) 外部直接写入�?token �?MoveCommand�?2) 移动任务替换了施法后续�?
    /// </summary>
    private static void ReplacedCastMoveCancelsCast()
    {
        var store = new EntityStore();
        var root = CastRoot(store);
        root.Add(new MoveToTaskSystem());

        var external = Caster(store);
        var first = Ability(store, "a3-external", range: 100, castPoint: 5);
        external.AddComponent(new CastRequest { ability = first, targetX = 1000 });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(external.GetComponent<CastState>().phase == CastPhase.MovingToCast, "fixture walks to cast");
        external.AddComponent(new MoveCommand
        {
            targetX = 0,
            targetY = 0,
            arrivalDistance = 10,
            reason = MoveReason.PlayerCommand,
            orderType = MoveOrderType.Move,
            commandToken = MoveSystem.NextCommandToken()
        });
        root.Update(new UpdateTick(.05f, .1f));
        root.Update(new UpdateTick(.05f, .15f));
        Check.That(!external.HasComponent<CastState>(), "an externally replaced move cancels the cast");
        Check.That(first.GetComponent<AbilityBase>().state == AbilityState.Ready, "the cancelled ability is ready");

        var tasked = Caster(store);
        var second = Ability(store, "a3-task", range: 100, castPoint: 5);
        tasked.AddComponent(new CastRequest { ability = second, targetX = 1000 });
        root.Update(new UpdateTick(.05f, .2f));
        UnitHelper.MoveToTask(tasked, 0, 500, 10);
        root.Update(new UpdateTick(.05f, .25f));
        Check.That(!tasked.HasComponent<CastState>(), "a move task replacing the cast move cancels the cast");
        Check.That(tasked.TryGetComponent<MoveContinuation>(out var continuation)
            && continuation.kind == MoveContinuationKind.ExecuteTask && tasked.HasComponent<MoveCommand>(),
            "the move task keeps its own command and continuation");
    }

    /// <summary>A4：施法中收到有效请求时打断当前施法；无效请求不打断�?/summary>
    private static void NewRequestReplacesCurrentCast()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var a = Ability(store, "a4-a", range: 1000, castPoint: 5);
        var b = Ability(store, "a4-b", range: 1000, castPoint: 5);
        var cooling = Ability(store, "a4-c", range: 1000, castPoint: 5);
        cooling.GetComponent<AbilityBase>().state = AbilityState.Cooldown;
        var root = CastRoot(store);

        unit.AddComponent(new CastRequest { ability = a });
        root.Update(new UpdateTick(.05f, .05f));
        unit.AddComponent(new CastRequest { ability = cooling });
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(unit.GetComponent<CastState>().ability == a
            && a.GetComponent<AbilityBase>().state == AbilityState.Casting, "an invalid request does not interrupt");

        unit.AddComponent(new CastRequest { ability = b });
        root.Update(new UpdateTick(.05f, .15f));
        Check.That(unit.GetComponent<CastState>().ability == b, "the valid request starts casting");
        Check.That(a.GetComponent<AbilityBase>().state == AbilityState.Ready, "the replaced ability returns to ready");
    }

    /// <summary>A5：死亡单位不完成前摇、不接受新请求，移动命令被打断�?/summary>
    private static void DeadCasterAndMover()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Mana, 100);
        var ability = Ability(store, "a5", range: 1000, castPoint: .1f, manaCost: 30);
        var root = CastRoot(store);

        unit.AddComponent(new CastRequest { ability = ability });
        root.Update(new UpdateTick(.05f, .05f));
        UnitHelper.KillUnit(unit);
        root.Update(new UpdateTick(.1f, .15f));
        Check.That(!unit.HasComponent<CastState>(), "death ends the cast");
        Check.Near(AttributeHelper.GetCurrent(unit, AttributeHelper.Mana), 100, "death before the cast point pays no cost");

        unit.AddComponent(new CastRequest { ability = ability });
        root.Update(new UpdateTick(.05f, .2f));
        Check.That(!unit.HasComponent<CastState>() && !unit.HasComponent<CastRequest>(),
            "a dead unit's request is rejected");

        var mover = Caster(store);
        UnitHelper.MoveToTask(mover, 1000, 0, 10);
        UnitHelper.KillUnit(mover);
        var move = new SystemRoot(store);
        move.Add(new MoveSystem());
        move.Update(new UpdateTick(.1f, .3f));
        Check.That(!mover.HasComponent<MoveCommand>()
            && mover.GetComponent<MoveOutcome>().outcome == MoveOutcomeType.Interrupted,
            "a dead mover's command is interrupted");
    }

    /// <summary>A6：引导或后摇被打断进入冷却；前摇被打断回 Ready 且不进冷却�?/summary>
    private static void CommittedInterruptEntersCooldown()
    {
        var store = new EntityStore();
        var root = CastRoot(store);

        var channeler = Caster(store);
        var channel = Ability(store, "a6-channel", range: 1000, castPoint: 0, channel: 5, cooldown: 10);
        channeler.AddComponent(new CastRequest { ability = channel });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(channeler.GetComponent<CastState>().phase == CastPhase.Channeling, "fixture is channeling");
        AttributeHelper.GetOrCreateAttr(channeler, AttributeHelper.Silence, 1);
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(!channeler.HasComponent<CastState>(), "silence interrupts the channel");
        Check.That(channel.GetComponent<AbilityBase>().state == AbilityState.Cooldown
            && channel.TryGetComponent<AbilityCooldownState>(out var channelCd) && Math.Abs(channelCd.remaining - 10) < .001f,
            "an interrupted channel enters cooldown");

        var swinger = Caster(store);
        var backswing = Ability(store, "a6-backswing", range: 1000, castPoint: 0, backswing: 1, cooldown: 10);
        swinger.AddComponent(new CastRequest { ability = backswing });
        root.Update(new UpdateTick(.05f, .15f));
        Check.That(swinger.GetComponent<CastState>().phase == CastPhase.Backswing, "fixture is in backswing");
        swinger.AddTag<CastInterruptedTag>();
        root.Update(new UpdateTick(.05f, .2f));
        Check.That(backswing.GetComponent<AbilityBase>().state == AbilityState.Cooldown,
            "an interrupted backswing enters cooldown");

        var caster = Caster(store);
        var windup = Ability(store, "a6-windup", range: 1000, castPoint: 5, cooldown: 10);
        caster.AddComponent(new CastRequest { ability = windup });
        root.Update(new UpdateTick(.05f, .25f));
        AttributeHelper.GetOrCreateAttr(caster, AttributeHelper.Stun, 1);
        root.Update(new UpdateTick(.05f, .3f));
        Check.That(windup.GetComponent<AbilityBase>().state == AbilityState.Ready
            && !windup.HasComponent<AbilityCooldownState>(), "an interrupted windup returns to ready without cooldown");
    }

    /// <summary>A7：范围内对单位施法，施法状态记录目标当前位置�?/summary>
    private static void InRangeCastUsesTargetPosition()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var target = Caster(store, 100, 50);
        var ability = Ability(store, "a7", range: 1000, castPoint: 5);
        var root = CastRoot(store);

        unit.AddComponent(new CastRequest { ability = ability, targetUnit = target });
        root.Update(new UpdateTick(.05f, .05f));

        var cast = unit.GetComponent<CastState>();
        Check.That(cast.phase == CastPhase.Casting, "in-range cast starts immediately");
        Check.Near(cast.targetX, 100, "cast target X is the unit position");
        Check.Near(cast.targetY, 50, "cast target Y is the unit position");
    }

    /// <summary>A8：施法中移除技能（销毁或保留）都清理施法状态�?/summary>
    private static void RemovingAbilityMidCast()
    {
        var store = new EntityStore();
        var root = CastRoot(store);
        root.Add(new AbilityRemoveWorkflowSystem());

        var unit = Caster(store);
        unit.AddComponent(AbilitySlotContainer.WithSlots(2));
        var destroyed = Ability(store, "a8-destroy", range: 1000, castPoint: 1);
        AbilitySlotHelper.AttachAbilityToSlot(unit, destroyed, 0);
        unit.AddComponent(new CastRequest { ability = destroyed });
        root.Update(new UpdateTick(.05f, .05f));
        AbilitySlotHelper.RemoveAbilityFromSlot(unit, 0);
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(!unit.HasComponent<CastState>(), "destroying the ability ends its cast");
        for (var i = 0; i < 30; i++) root.Update(new UpdateTick(.05f, .15f + i * .05f));

        var kept = Ability(store, "a8-keep", range: 1000, castPoint: 1);
        AbilitySlotHelper.AttachAbilityToSlot(unit, kept, 1);
        unit.AddComponent(new CastRequest { ability = kept });
        root.Update(new UpdateTick(.05f, 2f));
        store.CreateEntity(new AbilityRemoveRequest { unit = unit, slotIndex = 1, destroyAbility = false });
        root.Update(new UpdateTick(.05f, 2.05f));
        Check.That(!unit.HasComponent<CastState>(), "detaching the ability ends its cast");
        Check.That(kept.GetComponent<AbilityBase>().state == AbilityState.Ready, "the detached ability is ready");
    }

    /// <summary>
    /// S1：引导期间目标死亡或被删除时打断引导，按已提交语义进入冷却；
    /// 点目标引导不受影响�?
    /// </summary>
    private static void ChannelStopsWhenTargetLost()
    {
        var store = new EntityStore();
        var root = CastRoot(store);

        var dying = Caster(store);
        var victim = Caster(store, 500);
        var dyingAbility = Ability(store, "s1-target-dies", range: 1000, castPoint: 0, channel: 5, cooldown: 10);
        dying.AddComponent(new CastRequest { ability = dyingAbility, targetUnit = victim });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(dying.GetComponent<CastState>().phase == CastPhase.Channeling, "fixture is channeling");

        var life = victim.GetComponent<UnitLifeState>();
        life.isAlive = false;
        life.lifePhase = UnitLifecyclePhase.Death;
        victim.AddComponent(life);
        root.Update(new UpdateTick(.05f, .1f));

        Check.That(!dying.HasComponent<ChannelState>(), "target death clears the channel");
        Check.That(!dying.HasComponent<CastState>(), "target death clears the cast state");
        Check.That(dyingAbility.GetComponent<AbilityBase>().state == AbilityState.Cooldown,
            "an interrupted channel enters cooldown");

        var deleter = Caster(store);
        var doomed = Caster(store, 500);
        var deletedAbility = Ability(store, "s1-target-deleted", range: 1000, castPoint: 0, channel: 5, cooldown: 10);
        deleter.AddComponent(new CastRequest { ability = deletedAbility, targetUnit = doomed });
        root.Update(new UpdateTick(.05f, .15f));
        Check.That(deleter.GetComponent<CastState>().phase == CastPhase.Channeling,
            "fixture is channeling before deleting the target");
        doomed.DeleteEntity();
        root.Update(new UpdateTick(.05f, .2f));

        Check.That(!deleter.HasComponent<ChannelState>() && !deleter.HasComponent<CastState>(),
            "a deleted target clears the channel");

        var pointer = Caster(store);
        var pointAbility = Ability(store, "s1-point-channel", range: 1000, castPoint: 0, channel: 5);
        pointer.AddComponent(new CastRequest { ability = pointAbility, targetX = 1000 });
        root.Update(new UpdateTick(.05f, .25f));
        root.Update(new UpdateTick(.05f, .3f));

        Check.That(pointer.HasComponent<CastState>() && pointer.HasComponent<ChannelState>(),
            "a point channel is not interrupted by target checks");
    }

    /// <summary>
    /// S4：同步入口与请求工作流共用同一挂载/移除实现�?
    /// OnGranted �?OnRemoved 行为在两条路径上都只触发一次�?
    /// </summary>
    private static void SlotBehaviorsFireOnGrantAndRemove()
    {
        var store = new EntityStore();
        var unit = store.CreateEntity();
        unit.AddComponent(AbilitySlotContainer.WithSlots(2));

        var direct = store.CreateEntity();
        AbilitySpecBuilder.Create("s4-direct")
            .OnGranted(e => e.Damage(EffectValueSpec.Constant(10f)))
            .OnRemoved(e => e.Damage(EffectValueSpec.Constant(5f)))
            .BuildTo(direct, 1);

        AbilitySlotHelper.AttachAbilityToSlot(unit, direct, 0);
        Check.That(store.Query<DamageEffectData>().Count == 1,
            "OnGranted effect is created when attaching through the helper");

        Check.That(AbilitySlotHelper.RemoveAbilityFromSlot(unit, 0), "helper removes the ability");
        Check.That(store.Query<DamageEffectData>().Count == 2,
            "OnRemoved effect is created when removing through the helper");

        var requested = store.CreateEntity();
        AbilitySpecBuilder.Create("s4-request")
            .OnGranted(e => e.Damage(EffectValueSpec.Constant(10f)))
            .BuildTo(requested, 1);

        store.CreateEntity(new AbilityAttachRequest { unit = unit, ability = requested, slotIndex = 1 });
        var root = new SystemRoot(store);
        root.Add(new AbilityAttachWorkflowSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(requested.GetComponent<AbilitySlotIndex>().slotIndex == 1, "request path attaches the ability");
        Check.That(store.Query<DamageEffectData>().Count == 3,
            "OnGranted effect is created when attaching through the request workflow");
        Check.That(store.Query<AbilityAttachRequest>().Count == 0, "attach request is consumed");
    }

    /// <summary>
    /// T1：事件标记自�?source/target，TargetIs/SourceIs 对全部事件类型成立，
    /// 不再依赖按事件类型分支的字段映射�?
    /// </summary>
    private static void EventMarkerCarriesActors()
    {
        var store = new EntityStore();
        var root = new SystemRoot(store);
        root.Add(new TriggerSystem());

        var victim = Caster(store);
        var killer = Caster(store, 100);
        var hits = 0;
        var action = TriggerActionRegistry.Register((_, _) => hits++);

        TriggerHelper.Register(store, b => b
            .OnEvent<UnitDiedEvent>()
            .When(TriggerConditions.TargetIs(victim))
            .Once()
            .Then(new TriggerAction { actionId = action }));

        var died = store.CreateEntity(new UnitDiedEvent { unit = victim, source = killer });
        died.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<UnitDiedEvent>(),
            source = killer,
            target = victim
        });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(hits == 1, "TargetIs matches the death event target");

        TriggerHelper.Register(store, b => b
            .OnEvent<UnitDiedEvent>()
            .When(TriggerConditions.SourceIs(killer))
            .Once()
            .Then(new TriggerAction { actionId = action }));

        var diedAgain = store.CreateEntity(new UnitDiedEvent { unit = victim, source = killer });
        diedAgain.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<UnitDiedEvent>(),
            source = killer,
            target = victim
        });
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(hits == 2, "SourceIs matches the death event killer");
    }

    /// <summary>T2：内�?Move / Cast 动作只写意图组件，交给既有系统消费�?/summary>
    private static void TriggerActionsWriteIntents()
    {
        var store = new EntityStore();
        var root = new SystemRoot(store);
        root.Add(new TriggerSystem());

        var caster = Caster(store);
        var mover = Caster(store);

        TriggerHelper.Register(store, b => b
            .OnEvent<UnitDiedEvent>()
            .When(TriggerConditions.TargetIs(mover))
            .Once()
            .Then(TriggerActions.Move(100f, 200f, 10f)));

        var died = store.CreateEntity(new UnitDiedEvent { unit = mover, source = caster });
        died.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<UnitDiedEvent>(),
            source = caster,
            target = mover
        });
        root.Update(new UpdateTick(.05f, .05f));

        var move = mover.GetComponent<MoveCommand>();
        Check.Near(move.targetX, 100, "move action writes destination X");
        Check.Near(move.targetY, 200, "move action writes destination Y");
        Check.Near(move.arrivalDistance, 10, "move action writes arrival radius");

        var ability = Ability(store, "t2-cast", range: 500, castPoint: 0);
        TriggerHelper.Register(store, b => b
            .OnEvent<UnitDiedEvent>()
            .When(TriggerConditions.TargetIs(mover))
            .Once()
            .Then(TriggerActions.Cast(ability, mover)));

        var diedAgain = store.CreateEntity(new UnitDiedEvent { unit = mover, source = caster });
        diedAgain.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<UnitDiedEvent>(),
            source = caster,
            target = mover
        });
        root.Update(new UpdateTick(.05f, .1f));

        Check.That(caster.HasComponent<CastRequest>(), "cast action writes a request on the event source");
        Check.That(caster.GetComponent<CastRequest>().ability == ability, "cast action carries the ability");
    }

    /// <summary>T5：注册时校验内置条件/动作参数，配置错误立即抛出且不创建规则实体�?/summary>
    private static void TriggerSpecValidation()
    {
        var store = new EntityStore();
        var rejected = false;
        try
        {
            TriggerHelper.Register(store, new TriggerSpec
            {
                eventTypeId = EventTypeRegistry.Get<UnitDiedEvent>(),
                actions = new[] { new TriggerAction { actionId = 3 } }
            });
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        Check.That(rejected, "invalid BuffApply params are rejected at registration");
        Check.That(store.Query<TriggerSpec>().Count == 0, "rejected rule is not created");
    }

    /// <summary>
    /// T3：触发链深度从动作请求传到下一跳事件；超过上限的事件不再匹配规则�?
    /// </summary>
    private static void TriggerChainDepthIsBounded()
    {
        var store = new EntityStore();
        var root = new SystemRoot(store);
        root.Add(new TriggerSystem());

        var caster = Caster(store);
        var target = Caster(store);
        var fired = 0;
        var counter = TriggerActionRegistry.Register((_, _) => fired++);

        TriggerHelper.Register(store, b => b
            .OnEvent<DamageEvent>()
            .Then(TriggerActions.Damage(5f))
            .Then(new TriggerAction { actionId = counter }));

        var first = store.CreateEntity(new DamageEvent { source = caster, target = target, finalDamage = 1f });
        first.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
            source = caster,
            target = target,
            chainDepth = 3
        });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(fired == 1, "an event below the cap fires its rule");

        var requestDepth = -1;
        store.Query<DamageRequest>().ForEachEntity((ref DamageRequest _, Entity entity) =>
            requestDepth = entity.GetComponent<TriggerChain>().depth);
        Check.That(requestDepth == 4, "the action request carries parent depth + 1");

        var resolve = new SystemRoot(store);
        resolve.Add(new DamageResolveSystem());
        resolve.Update(new UpdateTick(.05f, .1f));

        var deepest = 0;
        store.Query<DamageEvent>().ForEachEntity((ref DamageEvent _, Entity entity) =>
        {
            var depth = entity.GetComponent<TriggerEventMarker>().chainDepth;
            if (depth > deepest) deepest = depth;
        });
        Check.That(deepest == 4, "the resolver copies chain depth to the next event");

        var capStore = new EntityStore();
        var capRoot = new SystemRoot(capStore);
        capRoot.Add(new TriggerSystem());
        var capFired = 0;
        var capCounter = TriggerActionRegistry.Register((_, _) => capFired++);
        TriggerHelper.Register(capStore, b => b
            .OnEvent<DamageEvent>()
            .Then(new TriggerAction { actionId = capCounter }));

        var capCaster = Caster(capStore);
        var capTarget = Caster(capStore);
        var capped = capStore.CreateEntity(new DamageEvent { source = capCaster, target = capTarget, finalDamage = 1f });
        capped.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
            source = capCaster,
            target = capTarget,
            chainDepth = TriggerChainRules.MaxDepth + 1
        });
        capRoot.Update(new UpdateTick(.05f, .15f));

        Check.That(capFired == 0, "events beyond the cap do not fire rules");
        Check.That(capStore.Query<DamageRequest>().Count == 0, "events beyond the cap create no request");
    }

    /// <summary>
    /// AURA：绑定器首次刷新建立成员关系并施�?Buff；再次刷新只更新数值，不新增实例�?
    /// </summary>
    private static void AuraBinderAddsAndRefreshes()
    {
        var store = new EntityStore();
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());

        var unit = store.CreateEntity(new Position(10, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var emitter = AuraEmitter(store, 0, 0, 100, "aura:t1", 5f);

        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);

        Check.That(MemberCount(emitter) == 1, "unit becomes an aura member");
        var buff = BuffHelper.FindBuffByIdOnUnit(unit, "aura:t1");
        Check.That(!buff.IsNull && buff.GetComponent<ModifyValue>().value == 5f, "aura buff is applied");

        var payload = emitter.GetComponent<AuraPayload>();
        payload.value = EffectValueSpec.Constant(9f);
        emitter.AddComponent(payload);
        AuraBinder.Update(emitter);

        Check.That(MemberCount(emitter) == 1, "refresh keeps a single member link");
        Check.That(CountBuffs(store, "aura:t1") == 1, "refresh keeps a single buff instance");
        Check.That(buff.GetComponent<ModifyValue>().value == 9f, "refresh updates the value in place");
    }

    /// <summary>AURA：永�?Buff 在单位离开范围后立即移除�?/summary>
    private static void AuraBinderRemovesPermanentOnLeave()
    {
        var store = new EntityStore();
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());

        var unit = store.CreateEntity(new Position(10, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var emitter = AuraEmitter(store, 0, 0, 100, "aura:perm", 5f);

        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);
        Check.That(CountBuffs(store, "aura:perm") == 1, "permanent aura buff exists while inside");

        unit.AddComponent(new Position(1000, 0, 0));
        grid.Update(new UpdateTick(.05f, .1f));
        AuraBinder.Update(emitter);

        Check.That(MemberCount(emitter) == 0, "leaving removes the member link");
        Check.That(CountBuffs(store, "aura:perm") == 0, "leaving removes a permanent aura buff");
    }

    /// <summary>AURA：有时长�?Buff 在离开后保留，由时长系统自然到期�?/summary>
    private static void AuraBinderKeepsTimedOnLeave()
    {
        var store = new EntityStore();
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());

        var unit = store.CreateEntity(new Position(10, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var emitter = AuraEmitter(store, 0, 0, 100, "aura:timed", 5f, duration: 5f);

        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);
        Check.That(CountBuffs(store, "aura:timed") == 1, "timed aura buff exists while inside");

        unit.AddComponent(new Position(1000, 0, 0));
        grid.Update(new UpdateTick(.05f, .1f));
        AuraBinder.Update(emitter);

        Check.That(MemberCount(emitter) == 0, "leaving removes the member link");
        Check.That(CountBuffs(store, "aura:timed") == 1, "a timed aura buff lingers after leaving");
    }

    /// <summary>AURA：两个同 buffId 发射器重叠时，单方离开不删除仍被另一方覆盖的 Buff�?/summary>
    private static void AuraBinderKeepsBuffCoveredByAnotherEmitter()
    {
        var store = new EntityStore();
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());

        var unit = store.CreateEntity(new Position(30, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var first = AuraEmitter(store, 0, 0, 80, "aura:overlap", 5f);
        var second = AuraEmitter(store, 100, 0, 80, "aura:overlap", 7f);

        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(first);
        AuraBinder.Update(second);
        Check.That(MemberCount(first) == 1 && MemberCount(second) == 1, "unit belongs to both emitters");

        unit.AddComponent(new Position(100, 0, 0));
        grid.Update(new UpdateTick(.05f, .1f));
        AuraBinder.Update(first);
        Check.That(CountBuffs(store, "aura:overlap") == 1, "leaving one emitter keeps the shared buff");

        unit.AddComponent(new Position(1000, 0, 0));
        grid.Update(new UpdateTick(.05f, .15f));
        AuraBinder.Update(second);
        Check.That(CountBuffs(store, "aura:overlap") == 0, "leaving the last emitter removes the buff");
    }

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

    private static int MemberCount(Entity emitter)
    {
        var count = 0;
        foreach (var _ in emitter.GetIncomingLinks<AuraMemberLink>()) count++;
        return count;
    }

    private static int CountBuffs(EntityStore store, string buffId)
    {
        var count = 0;
        store.Query<Buff>().ForEachEntity((ref Buff buff, Entity _) =>
        {
            if (buff.buffId == buffId) count++;
        });
        return count;
    }

    /// <summary>AURA：地面区域通过发射器模型施�?Buff，离开与区域释放都按统一语义处理�?/summary>
    private static void GroundAreaUsesAuraBinder()
    {
        var store = new EntityStore();
        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Add(new GroundAreaBuffSystem());

        var unit = store.CreateEntity(new Position(10, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var area = store.CreateEntity(
            new GroundAreaData { radius = 100 },
            new Position(0, 0, 0),
            new AuraShape { radius = 100 },
            new AuraFilter(),
            new AuraPayload
            {
                buffId = "ground:t",
                attrTypeId = AttributeHelper.Health,
                modifyType = ModifyType.Flat,
                value = EffectValueSpec.Constant(2f),
                duration = EffectValueSpec.Constant(0f)
            },
            new AuraPolicy { updateInterval = .05f });

        root.Update(new UpdateTick(.05f, .05f));
        Check.That(MemberCount(area) == 1, "ground area drives the aura binder");
        Check.That(CountBuffs(store, "ground:t") == 1, "ground area applies its buff");

        unit.AddComponent(new Position(1000, 0, 0));
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(MemberCount(area) == 0 && CountBuffs(store, "ground:t") == 0,
            "leaving the area removes the permanent buff");

        unit.AddComponent(new Position(10, 0, 0));
        root.Update(new UpdateTick(.05f, .15f));
        Check.That(MemberCount(area) == 1, "re-entering the area reattaches the member");

        AuraBinder.Release(area);
        Check.That(MemberCount(area) == 0 && CountBuffs(store, "ground:t") == 0,
            "releasing the area detaches members and removes the permanent buff");
    }

    /// <summary>AURA：开启成员事件后，进�?离开/发射器释放各广播一次并携带双方实体�?/summary>
    private static void AuraEmitsMembershipEvents()
    {
        var store = new EntityStore();
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());

        var unit = store.CreateEntity(new Position(10, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var emitter = AuraEmitter(store, 0, 0, 100, "aura:events", 5f);
        emitter.AddComponent(new AuraPolicy { emitMembershipEvents = true });

        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);

        Check.That(store.Query<AuraEnteredEvent>().Count == 1, "entering broadcasts one event");
        var enteredAura = default(Entity);
        var enteredUnit = default(Entity);
        store.Query<AuraEnteredEvent>().ForEachEntity((ref AuraEnteredEvent entered, Entity _) =>
        {
            enteredAura = entered.aura;
            enteredUnit = entered.unit;
        });
        Check.That(enteredAura == emitter && enteredUnit == unit, "entered event carries emitter and unit");

        unit.AddComponent(new Position(1000, 0, 0));
        grid.Update(new UpdateTick(.05f, .1f));
        AuraBinder.Update(emitter);
        Check.That(store.Query<AuraExitedEvent>().Count == 1, "leaving broadcasts one exit event");
        Check.That(store.Query<AuraEnteredEvent>().Count == 1, "refresh does not broadcast extra enter events");

        unit.AddComponent(new Position(10, 0, 0));
        grid.Update(new UpdateTick(.05f, .15f));
        AuraBinder.Update(emitter);
        AuraBinder.Release(emitter);
        Check.That(store.Query<AuraExitedEvent>().Count == 2, "releasing the emitter broadcasts an exit event");
    }

    /// <summary>E2：配�?model 的弹道自动创建视觉实体并跟随位置，到达后请求销毁�?/summary>
    private static void ProjectileModelCreatesVisual()
    {
        var store = new EntityStore();
        var shot = store.CreateEntity(
            new ProjectileData
            {
                model = "bolt.mdl",
                trajectoryType = ProjectileTrajectoryType.Tracking,
                speed = 100f,
                arrivalThreshold = 5f
            },
            new EffectSource(),
            new EffectTargetInfo { targetX = 200f, targetY = 0f },
            new Position(0, 0, 0),
            new ProjectileRuntimeState());
        shot.AddTag<EffectPendingTag>();

        var root = new SystemRoot(store);
        root.Add(new ProjectileSystem());
        root.Add(new ProjectileLifecycleApplySystem());

        root.Update(new UpdateTick(.05f, .05f));
        var data = shot.GetComponent<ProjectileData>();
        Check.That(!data.effectEntity.IsNull, "model config creates a projectile visual");
        Check.That(data.effectEntity.GetComponent<EffectBase>().model == "bolt.mdl",
            "visual uses the configured model");

        var startX = data.effectEntity.GetComponent<Position>().x;
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(data.effectEntity.GetComponent<Position>().x > startX,
            "visual follows the projectile position");

        var hit = store.CreateEntity(
            new ProjectileData
            {
                model = "hit.mdl",
                trajectoryType = ProjectileTrajectoryType.Tracking,
                speed = 100f,
                arrivalThreshold = 1000f
            },
            new EffectSource(),
            new EffectTargetInfo { targetX = 0f, targetY = 0f },
            new Position(0, 0, 0),
            new ProjectileRuntimeState());
        hit.AddTag<EffectPendingTag>();

        root.Update(new UpdateTick(.05f, .2f));
        var hitVisual = hit.GetComponent<ProjectileData>().effectEntity;
        Check.That(!hitVisual.IsNull && hitVisual.HasComponent<EffectDestroyRequest>(),
            "arrival requests destruction of the auto visual");
    }

    /// <summary>B1：控�?Buff 刷新同样遵守无敌/免疫吸收，不会在无敌结束后延迟生效�?/summary>
    private static void BuffRefreshRespectsControlAbsorb()
    {
        var store = new EntityStore();
        var unit = store.CreateEntity();
        var invulnerable = AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Invulnerable, 1f);

        var buff = BuffHelper.AddTimedBuff(store, unit, unit, "buff:stun", AttributeHelper.Stun,
            ModifyType.Flat, 80f, 5f);
        Check.That(buff.GetComponent<ModifyValue>().value == 0f,
            "control applied during invulnerability is absorbed");

        var value = invulnerable.GetComponent<AttrValue>();
        value.finalValue = 0f;
        invulnerable.AddComponent(value);
        BuffHelper.AddTimedBuff(store, unit, unit, "buff:stun", AttributeHelper.Stun,
            ModifyType.Flat, 80f, 5f);
        Check.That(buff.GetComponent<ModifyValue>().value == 80f,
            "refreshing outside invulnerability restores the contribution");

        value.finalValue = 1f;
        invulnerable.AddComponent(value);
        BuffHelper.AddTimedBuff(store, unit, unit, "buff:stun", AttributeHelper.Stun,
            ModifyType.Flat, 80f, 5f);
        Check.That(buff.GetComponent<ModifyValue>().value == 0f,
            "refreshing during invulnerability is absorbed again");
    }

    /// <summary>I1：消耗品在施法生效点被消耗；非消耗品不产生销毁请求�?/summary>
    private static void ConsumableItemIsConsumedAtCastCommit()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var item = store.CreateEntity(new ItemBase { isConsumable = true }, new ItemOwner(unit));
        var ability = Ability(store, "item-consume", range: 100, castPoint: 0);
        var root = new SystemRoot(store);
        root.Add(new CastingSystem());

        unit.AddComponent(new CastState
        {
            phase = CastPhase.Casting,
            ability = ability,
            timer = 0f,
            itemOrigin = new ItemCastOrigin { item = item, user = unit }
        });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(store.Query<ItemDestroyRequest>().Count == 1,
            "consumable item is consumed at the cast point");

        var kept = store.CreateEntity(new ItemBase { isConsumable = false }, new ItemOwner(unit));
        var second = Ability(store, "item-keep", range: 100, castPoint: 0);
        unit.RemoveComponent<CastState>();
        unit.AddComponent(new CastState
        {
            phase = CastPhase.Casting,
            ability = second,
            timer = 0f,
            itemOrigin = new ItemCastOrigin { item = kept, user = unit }
        });
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(store.Query<ItemDestroyRequest>().Count == 1,
            "non-consumable item is not consumed");
    }

    /// <summary>SPATIAL：超�?异常半径不会展开成海量格子，非有限与负半径返回空�?/summary>
    private static void SpatialQueryBoundsAreBounded()
    {
        var grid = new SpatialGrid(256f);
        var store = new EntityStore();
        var near = store.CreateEntity(new Position { x = 0, y = 0 });
        var mid = store.CreateEntity(new Position { x = 1000, y = 0 });
        var far = store.CreateEntity(new Position { x = 1_000_000, y = 0 });
        foreach (var entity in new[] { near, mid, far })
        {
            var position = entity.GetComponent<Position>();
            grid.Insert(entity, position.x, position.y);
        }

        var results = new List<Entity>();
        grid.QueryCircle(0, 0, float.PositiveInfinity, results);
        Check.That(results.Count == 0, "non-finite radius returns empty");

        results.Clear();
        grid.QueryCircle(0, 0, -1f, results);
        Check.That(results.Count == 0, "negative radius returns empty");

        results.Clear();
        grid.QueryCircle(0, 0, 1_000_000_000f, results);
        Check.That(results.Count == 3, "huge finite radius falls back to bounded scan");

        results.Clear();
        grid.QueryRect(0, 0, float.NaN, 10f, results);
        Check.That(results.Count == 0, "non-finite rect bounds return empty");
    }

    /// <summary>UI：MouseFilter.Ignore 的控件不参与命中派发；Stop 控件命中并吞世界点击�?/summary>
    private static void IgnoreControlDoesNotWinHit()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        try
        {
            var panel = new UIFrame(0);
            panel.Size = new UIVec(0.8f, 0.6f);
            panel.Position = new UIVec(0.4f, 0.3f);

            var button = new UIButton(0);
            button.Size = new UIVec(0.1f, 0.1f);
            button.Position = new UIVec(0.4f, 0.3f);
            panel.AddChild(button);

            button.MouseFilter = MouseFilter.Ignore;
            panel.FlushLayout();
            var ignored = UILayout.Hit(panel, 0.4f, 0.3f, null);
            Check.That(!ReferenceEquals(ignored.Winner, button),
                "an Ignore control does not win the hit");

            button.MouseFilter = MouseFilter.Stop;
            var stopped = UILayout.Hit(panel, 0.4f, 0.3f, null);
            Check.That(stopped.Winner == button && stopped.WorldClickSwallowed,
                "a Stop control wins and swallows world clicks");
        }
        finally
        {
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：销毁控件时清空捕获与悬停引用�?/summary>
    private static void DestroyClearsPointerState()
    {
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        try
        {
            var button = new UIButton(0);
            button.Size = new UIVec(0.1f, 0.1f);
            button.Position = new UIVec(0.5f, 0.5f);
            button.FlushLayout();

            UIInput.CapturePointer(button);
            Check.That(UIInput.Capture == button, "capture is set before destroy");

            button.Destroy();
            Check.That(UIInput.Capture == null, "destroy clears the capture reference");
        }
        finally
        {
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
        }
    }

    /// <summary>UI：多面板都在同一层级树下，各自按钮都能命中�?/summary>
    private static void MultiPanelHitUsesLayerRoots()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var kit = new UIKit();
        try
        {
            kit.Add(new HitPanel("left", 0.2f), UILayer.Panel);
            kit.Add(new HitPanel("right", 0.8f), UILayer.Panel);
            kit.Build();

            var left = kit.Get<HitPanel>("left")!;
            var right = kit.Get<HitPanel>("right")!;
            kit.Show("left");
            kit.Show("right");
            UIInput.Root!.FlushLayout();

            var leftHit = UILayout.Hit(UIInput.Root!, 0.2f, 0.5f, null);
            Check.That(ReferenceEquals(leftHit.Winner, left.Button),
                "left panel button wins on its own area");

            var rightHit = UILayout.Hit(UIInput.Root!, 0.8f, 0.5f, null);
            Check.That(ReferenceEquals(rightHit.Winner, right.Button),
                "right panel button wins on its own area");
        }
        finally
        {
            kit.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：Build 之后新增的面板也会初始化并挂到对应层�?/summary>
    private static void PanelAddedAfterBuildIsAttached()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var kit = new UIKit();
        try
        {
            kit.Build();
            var late = new HitPanel("late", 0.5f);
            kit.Add(late, UILayer.Popup);

            Check.That(late.IsInitialized, "panel added after build is initialized");
            kit.Show("late");
            UIInput.Root!.FlushLayout();
            Check.That(late.Root.IsVisibleEffective, "late panel becomes visible after show");
        }
        finally
        {
            kit.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：两�?UIKit 使用不同 UIContext 时命中表互不污染�?/summary>
    private static void ContextIsolation()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        var contextA = new UIContext();
        var contextB = new UIContext();
        var kitA = new UIKit(contextA);
        var kitB = new UIKit(contextB);
        try
        {
            kitA.Add(new HitPanel("a", 0.2f));
            kitA.Build();
            kitA.Show("a");

            kitB.Add(new HitPanel("b", 0.8f));
            kitB.Build();
            kitB.Show("b");

            contextA.Root!.FlushLayout();
            contextB.Root!.FlushLayout();

            Check.That(contextA.HitCount > 0 && contextB.HitCount > 0,
                "each context owns its hit table");
            Check.That(UIContext.Default.HitCount == 0,
                "default context is not polluted by isolated contexts");

            var hitA = UILayout.Hit(contextA.Root!, 0.2f, 0.5f, null);
            Check.That(hitA.Winner is UIButton, "context A resolves hits in its own tree");

            var hitB = UILayout.Hit(contextB.Root!, 0.8f, 0.5f, null);
            Check.That(hitB.Winner is UIButton, "context B resolves hits in its own tree");
        }
        finally
        {
            kitA.Destroy();
            kitB.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：输入派发的捕获/悬停状态按上下文隔离�?/summary>
    private static void ContextInputIsolation()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        var contextA = new UIContext();
        var contextB = new UIContext();
        var kitA = new UIKit(contextA);
        var kitB = new UIKit(contextB);
        try
        {
            kitA.Add(new HitPanel("a", 0.2f));
            kitA.Build();
            kitA.Show("a");

            kitB.Add(new HitPanel("b", 0.8f));
            kitB.Build();
            kitB.Show("b");

            contextA.Root!.FlushLayout();
            contextB.Root!.FlushLayout();

            var panelA = kitA.Get<HitPanel>("a")!;
            var panelB = kitB.Get<HitPanel>("b")!;

            UIInput.DispatchTo(contextA.Root!, new UIRawInput(UIRawKind.LeftDown, 0.2f, 0.5f, 0), 1f);
            Check.That(ReferenceEquals(contextA.Capture, panelA.Button),
                "context A captures its own control");
            Check.That(contextB.Capture == null, "context B capture is untouched");

            UIInput.DispatchTo(contextB.Root!, new UIRawInput(UIRawKind.LeftDown, 0.8f, 0.5f, 0), 1f);
            Check.That(ReferenceEquals(contextB.Capture, panelB.Button),
                "context B captures its own control");

            panelB.Button.Destroy();
            Check.That(contextB.Capture == null, "destroy clears only its own context capture");
            Check.That(ReferenceEquals(contextA.Capture, panelA.Button),
                "other context capture is preserved");
        }
        finally
        {
            kitA.Destroy();
            kitB.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：无几何变化时重�?FlushLayout 不再解析；变化后只解析一次�?/summary>
    private static void LayoutDirtyFlush()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        var context = new UIContext();
        var kit = new UIKit(context);
        try
        {
            kit.Add(new HitPanel("p", 0.5f));
            kit.Build();
            kit.Show("p");

            context.Root!.FlushLayout();
            var count = context.LayoutResolveCount;
            Check.That(count > 0, "first flush resolves the tree");

            context.Root!.FlushLayout();
            Check.That(context.LayoutResolveCount == count, "a clean flush does not resolve again");

            var panel = kit.Get<HitPanel>("p")!;
            panel.Root.Position = new UIVec(0.4f, 0.4f);
            context.Root!.FlushLayout();
            Check.That(context.LayoutResolveCount == count + 1,
                "a geometry change triggers exactly one resolve");
            Check.That(context.LastLayoutResolveNodes == 1,
                "only the changed node is processed");
        }
        finally
        {
            kit.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：竖排容器先满足最小尺寸，再把剩余高度分配�?Expand 子控件�?/summary>
    private static void LayoutMinAndExpand()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        var box = new VBoxContainer(0)
        {
            Size = new UIVec(0.2f, 0.4f),
            Position = new UIVec(0.5f, 0.5f)
        };
        var fixedChild = new UIText(0) { MinSize = new UIVec(0.1f, 0.1f) };
        var growChild = new UIText(0) { MinSize = new UIVec(0.1f, 0.1f), ExpandHeight = true };
        box.AddChild(fixedChild);
        box.AddChild(growChild);

        box.FlushLayout();

        Check.Near(fixedChild.Anchor.H, 0.1f, "non-expanding child keeps its minimum height");
        Check.Near(growChild.Anchor.H, 0.3f, "expanding child receives the remaining height");
        Check.Near(fixedChild.Anchor.W, 0.2f, "children fill the container cross axis");

        box.FlushLayout();
        Check.Near(growChild.Anchor.H, 0.3f, "layout is stable across a second flush");
    }

    /// <summary>UI：自适应换算�?4:3 为逻辑空间，异常客户区尺寸回退单位换算�?/summary>
    private static void AdaptiveScaleUsesClientSize()
    {
        var originalWidth = UIAdaptive.ClientWidth;
        var originalHeight = UIAdaptive.ClientHeight;
        try
        {
            UIAdaptive.SetClientSize(1600f, 900f);

            Check.Near(UIAdaptive.ScaleX(0.1f), 0.075f, "horizontal value follows the shorter axis");
            Check.Near(UIAdaptive.ScaleY(0.1f), 0.1f, "vertical value keeps its baseline");
            Check.Near(UIAdaptive.UnscaleX(0.075f), 0.1f, "unscale reverses the horizontal conversion");
            Check.That(UIAdaptive.IsWideScreen, "16:9 is treated as wide screen");

            UIAdaptive.SetClientSize(0f, 0f);
            Check.Near(UIAdaptive.ScaleX(0.1f), 0.1f, "invalid client size falls back to identity");
        }
        finally
        {
            UIAdaptive.SetClientSize(originalWidth, originalHeight);
        }
    }

    /// <summary>UI：主题颜色在挂入上下文时应用；控件显式设置后不被覆盖�?/summary>
    private static void ThemeAppliesTextStyle()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        var context = new UIContext
        {
            Theme = new UITheme { TextAlpha = 255, TextRed = 10, TextGreen = 20, TextBlue = 30 }
        };
        var kit = new UIKit(context);
        try
        {
            kit.Add(new ThemePanel("themed", overrideColor: false));
            kit.Add(new ThemePanel("override", overrideColor: true));
            kit.Build();

            var themed = kit.Get<ThemePanel>("themed")!;
            var overridden = kit.Get<ThemePanel>("override")!;

            Check.That(themed.Text.Color == (255, 10, 20, 30),
                "theme color is applied when the control joins the context");
            Check.That(overridden.Text.Color == (1, 2, 3, 4),
                "explicit color is not overwritten by the theme");
        }
        finally
        {
            kit.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：焦点按上下文切换，销毁持有焦点的控件会清空焦点�?/summary>
    private static void FocusIsPerContext()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        var context = new UIContext();
        var kit = new UIKit(context);
        try
        {
            kit.Add(new HitPanel("a", 0.2f));
            kit.Add(new HitPanel("b", 0.8f));
            kit.Build();
            kit.Show("a");
            kit.Show("b");

            var panelA = kit.Get<HitPanel>("a")!;
            var panelB = kit.Get<HitPanel>("b")!;
            var changes = 0;
            panelA.Button.FocusChanged += (_, _) => changes++;

            context.Focus(panelA.Button);
            Check.That(panelA.Button.Focused, "context focus applies to the requested control");
            Check.That(changes == 1, "focus change raises exactly one event");

            context.Focus(panelB.Button);
            Check.That(!panelA.Button.Focused && panelB.Button.Focused,
                "focus moves between controls in the same context");
            Check.That(changes == 2, "losing focus raises an event");

            context.Focus(panelA.Button);
            panelA.Button.Destroy();
            Check.That(context.Focused == null && !panelA.Button.Focused,
                "destroying the focused control clears context focus");
            Check.That(UIContext.Default.Focused == null,
                "default context focus is untouched");
        }
        finally
        {
            kit.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>UI：滚动容器按内容高度钳制偏移，滚动后子控件位置更新�?/summary>
    private static void ScrollContainerClampsOffset()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        var scroll = new ScrollContainer(0)
        {
            Size = new UIVec(0.2f, 0.2f),
            Position = new UIVec(0.5f, 0.5f)
        };
        var first = new UIText(0) { MinSize = new UIVec(0.1f, 0.15f) };
        var second = new UIText(0) { MinSize = new UIVec(0.1f, 0.15f) };
        scroll.AddChild(first);
        scroll.AddChild(second);
        scroll.FlushLayout();

        Check.Near(scroll.MaxScroll, 0.1f, "content taller than viewport is scrollable");
        Check.Near(first.Anchor.Y, 0.525f, "first child starts at the top");

        scroll.Scroll = 0.1f;
        scroll.FlushLayout();

        Check.Near(scroll.Scroll, 0.1f, "scroll offset is clamped to the content height");
        Check.Near(first.Anchor.Y, 0.425f, "scrolling moves the first child up");
        Check.Near(second.Anchor.Y, 0.275f, "scrolling moves the second child up");

        scroll.Scroll = 1f;
        Check.Near(scroll.Scroll, 0.1f, "overscroll is clamped");
    }

    /// <summary>UI：模板加载在非原生环境不解锁；托�?TEXTAREA 时填满容器且不产生滚动�?/summary>
    private static void TextAreaTemplateMode()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();

        UILoader.ResetForTest();
        UILoader.LoadTemplates();
        Check.That(!UILoader.TemplatesLoaded, "template loading is skipped without a native runtime");

        var scroll = new ScrollContainer(0)
        {
            Size = new UIVec(0.4f, 0.3f),
            Position = new UIVec(0.5f, 0.5f)
        };
        var textView = scroll.AttachTextArea("line\nline\nline");
        scroll.FlushLayout();

        Check.That(ReferenceEquals(scroll.TextView, textView), "text view is attached to the scroll container");
        Check.Near(textView.Anchor.W, 0.4f, "text area fills the container width");
        Check.Near(textView.Anchor.H, 0.3f, "text area fills the container height");
        Check.Near(scroll.MaxScroll, 0f, "textarea mode disables manual scrolling");
    }

    /// <summary>UI：样式模板常量存在，非原生环境用模板创建不产生句柄�?/summary>
    private static void StyleTemplateCreation()
    {
        Check.That(!string.IsNullOrEmpty(UILoader.TextTemplate)
                    && !string.IsNullOrEmpty(UILoader.SmallTextTemplate)
                    && !string.IsNullOrEmpty(UILoader.TitleTextTemplate)
                    && !string.IsNullOrEmpty(UILoader.PanelTemplate),
            "style template names are defined");

        var text = new UIText(0, "x", UILoader.TextTemplate);
        var panel = new UIFrame(0, template: UILoader.PanelTemplate);
        Check.That(text.Handle == 0 && panel.Handle == 0,
            "non-native template creation keeps handles empty");
    }

    /// <summary>N1：原生调用传 null 字符串参数时给出 ArgumentException，而不�?NRE�?/summary>
    private static void NativeRejectsNullString()
    {
        var rejected = false;
        try
        {
            War3.CallNative(1, (string)null!);
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        Check.That(rejected, "null native string argument is rejected with ArgumentException");
    }

    /// <summary>N2�? 原生句柄不登记引用、不进入反查索引�?/summary>
    private static void NativeZeroHandleGuards()
    {
        var store = new EntityStore();
        var entity = store.CreateEntity();

        HandleHelper.HandleAdd(default);
        HandleHelper.HandleRemove(default);
        NativeEntityIndex.Register(entity, default);
        NativeEntityIndex.Unregister(default);

        Check.That(!NativeEntityIndex.TryGetByNative(default, out _),
            "zero native handle is never indexed");
    }

    /// <summary>PLAYER：玩家索引越界时给出 ArgumentOutOfRangeException，且失败不破坏静态镜像�?/summary>
    private static void PlayerIndexBounds()
    {
        var countBefore = PlayerHelper.Players.Length;

        var rejectedHigh = false;
        try
        {
            PlayerHelper.GetPlayer(countBefore);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejectedHigh = true;
        }

        var rejectedNegative = false;
        try
        {
            PlayerHelper.GetPlayer(-1);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejectedNegative = true;
        }

        var store = new EntityStore();
        var sourceEntity = store.CreateEntity();
        var targetEntity = store.CreateEntity();
        sourceEntity.AddComponent(PlayerAllianceState.Create(16));

        var source = new PlayerNative { index = 0, getentity = sourceEntity };
        var target = new PlayerNative { index = 99, getentity = targetEntity };

        var rejectedAlliance = false;
        try
        {
            PlayerHelper.SetAlliance(source, target, true);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejectedAlliance = true;
        }

        var invalidPlayers = new[]
        {
            new PlayerNative { index = 20, getentity = store.CreateEntity() }
        };
        var rejectedInit = false;
        try
        {
            PlayerHelper.InitializePlayers(ref invalidPlayers);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejectedInit = true;
        }

        Check.That(rejectedHigh, "player index equal to count is rejected");
        Check.That(rejectedNegative, "negative player index is rejected");
        Check.That(rejectedAlliance, "alliance target index is rejected");
        Check.That(rejectedInit, "invalid player index is rejected during initialization");
        Check.That(PlayerHelper.Players.Length == countBefore,
            "failed initialization does not replace the static mirror");
    }

    /// <summary>UNIT：终态收尾只允许 Disposing 阶段；错误阶段抛异常且不删除实体�?/summary>
    private static void DisposeRequiresDisposing()
    {
        var store = new EntityStore();
        var alive = Caster(store);
        var rejected = false;
        try
        {
            UnitHelper.CleanupFinalizeEntityDispose(alive);
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }

        Check.That(rejected, "disposing an alive unit is rejected");
        Check.That(!alive.IsNull, "rejected disposal keeps the entity");

        var disposing = store.CreateEntity(
            new UnitLifeState { isAlive = false, lifePhase = UnitLifecyclePhase.Disposing });
        UnitHelper.CleanupFinalizeEntityDispose(disposing);
        Check.That(disposing.IsNull, "a Disposing unit is finalized and deleted");
    }

    /// <summary>AURA：成员死亡或入池后永�?Buff 会被回收，复活且仍在范围内会重新获得�?/summary>
    private static void AuraDropsPermanentBuffOnDeath()
    {
        var store = new EntityStore();
        var grid = new SystemRoot(store);
        grid.Add(new SpatialGridSystem());

        var unit = store.CreateEntity(new Position(10, 0, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var emitter = AuraEmitter(store, 0, 0, 100, "aura:death", 5f);

        grid.Update(new UpdateTick(.05f, .05f));
        AuraBinder.Update(emitter);
        Check.That(CountBuffs(store, "aura:death") == 1, "aura buff exists while alive");

        var life = unit.GetComponent<UnitLifeState>();
        life.isAlive = false;
        life.lifePhase = UnitLifecyclePhase.Death;
        unit.AddComponent(life);
        AuraBinder.Update(emitter);
        Check.That(MemberCount(emitter) == 0 && CountBuffs(store, "aura:death") == 0,
            "death removes membership and the permanent aura buff");

        life.isAlive = true;
        life.lifePhase = UnitLifecyclePhase.Alive;
        unit.AddComponent(life);
        AuraBinder.Update(emitter);
        Check.That(CountBuffs(store, "aura:death") == 1, "reviving inside the aura re-applies the buff");
    }

    /// <summary>UNIT：入池清有时�?Buff 与自身光环，永久 Buff、装备与技能保留�?/summary>
    private static void PoolClearsTimedBuffs()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Health, 100);

        BuffHelper.AddTimedBuff(store, unit, unit, "pool:timed", AttributeHelper.Health,
            ModifyType.Flat, 5f, 5f);
        BuffHelper.AddTimedBuff(store, unit, unit, "pool:permanent", AttributeHelper.Health,
            ModifyType.Flat, 5f, -1f);
        var aura = AuraHelper.CreateAura(store, unit, "pool:aura", 100f, AttributeHelper.Health,
            ModifyType.Flat, 5f);

        Check.That(UnitHelper.RequestPool(unit), "alive unit enters the pool");
        Check.That(BuffHelper.FindBuffByIdOnUnit(unit, "pool:timed").IsNull,
            "timed buffs are removed when pooling");
        Check.That(!BuffHelper.FindBuffByIdOnUnit(unit, "pool:permanent").IsNull,
            "permanent buffs survive pooling");
        Check.That(aura.IsNull, "owner aura entities are removed when pooling");

        Check.That(UnitHelper.AcquirePooled(unit), "pooled unit is reused");
        Check.That(!BuffHelper.FindBuffByIdOnUnit(unit, "pool:permanent").IsNull,
            "permanent buffs remain after reuse");
    }

    /// <summary>SYNC：重复注册只保留最新处理器、异常不穿透、可反注册；提供非抛异常解析入口�?/summary>
    private static void SyncModuleHardening()
    {
        var calls = 0;
        SyncHelper.Register("sync:dup", (_, _) => calls++);
        SyncHelper.Register("sync:dup", (_, _) =>
        {
            calls++;
            throw new InvalidOperationException("handler failure");
        });

        var threw = false;
        try
        {
            SyncHelper.Dispatch("sync:dup", "x", null);
        }
        catch (Exception)
        {
            threw = true;
        }

        Check.That(!threw, "a throwing handler does not escape dispatch");
        Check.That(calls == 1, "only the latest handler is invoked");
        Check.That(SyncHelper.Unregister("sync:dup"), "registered prefix can be removed");
        Check.That(!SyncHelper.Unregister("sync:dup"), "removing twice reports false");

        Check.That(!SyncHelper.TryDecodeFloat("bad", out _), "malformed float is rejected without throwing");
        Check.That(SyncHelper.TryDecodeFloat("123", out var decoded) && Math.Abs(decoded - 12.3f) < .001f,
            "try-decode parses valid floats");
        Check.That(SyncHelper.TryBase36ToInt("z", out var base36) && base36 == 35,
            "try-base36 parses valid values");
        Check.That(!SyncHelper.TryBase36ToInt("!", out _), "invalid base36 is rejected");

        UISyncBridge.Reset();
        try
        {
            JPlayer? seenPlayer = null;
            string? seenData = null;
            var player = new JPlayer();
            UISyncBridge.Consume("sync:player", (sender, data) =>
            {
                seenPlayer = sender;
                seenData = data;
            });

            var store = new EntityStore();
            var request = store.CreateEntity(new UISyncRequest
            {
                Prefix = "sync:player",
                Data = "payload",
                player = player
            });
            var root = new SystemRoot(store);
            root.Add(new UISyncResolveSystem());
            root.Update(new UpdateTick(.01f, .01f));

            Check.That(ReferenceEquals(seenPlayer, player) && seenData == "payload",
                "sync request carries the sender into the consumer");
            Check.That(request.IsNull, "the request is consumed");
        }
        finally
        {
            UISyncBridge.Reset();
        }
    }

    /// <summary>SYNC：原生就绪前 Consume 不提前标记为已接入，避免错误注册�?/summary>
    private static void SyncConsumeBeforeNativeDefers()
    {
        UISyncBridge.Reset();
        try
        {
            UISyncBridge.Consume("sync:late", _ => { });
            UISyncBridge.Activate();

            Check.That(!UISyncBridge.IsPrefixRegistered("sync:late"),
                "prefix consumed before native readiness stays deferred");
        }
        finally
        {
            UISyncBridge.Reset();
        }
    }

    /// <summary>PROJECTILE：模板级 effectEntity 不被多枚弹道共享，每枚弹道克隆自己的视觉�?/summary>
    private static void ProjectileTemplateVisualIsCloned()
    {
        var store = new EntityStore();
        var template = store.CreateEntity(
            new EffectBase
            {
                model = "template.mdl",
                sizeScale = 2f,
                speed = 1f,
                visible = true,
                alpha = 255,
                red = 10,
                green = 20,
                blue = 30,
                effectType = EffectType.Position
            },
            new Position { x = 0, y = 0, z = 0 });

        Entity Shot(float x)
        {
            var shot = store.CreateEntity(
                new ProjectileData
                {
                    trajectoryType = ProjectileTrajectoryType.Tracking,
                    speed = 100f,
                    arrivalThreshold = 5f,
                    effectEntity = template
                },
                new EffectSource(),
                new EffectTargetInfo { targetX = x + 200f, targetY = 0f },
                new Position { x = x, y = 0, z = 0 },
                new ProjectileRuntimeState());
            shot.AddTag<EffectPendingTag>();
            return shot;
        }

        var first = Shot(0f);
        var second = Shot(10f);

        var root = new SystemRoot(store);
        root.Add(new ProjectileSystem());
        root.Update(new UpdateTick(.05f, .05f));

        var firstData = first.GetComponent<ProjectileData>();
        var secondData = second.GetComponent<ProjectileData>();

        Check.That(!firstData.effectEntity.IsNull && !secondData.effectEntity.IsNull,
            "each projectile gets a visual");
        Check.That(firstData.effectEntity != secondData.effectEntity,
            "projectiles do not share one visual entity");
        Check.That(firstData.effectEntity != template && secondData.effectEntity != template,
            "the template entity is not used directly");

        var visualBase = firstData.effectEntity.GetComponent<EffectBase>();
        Check.That(visualBase.model == "template.mdl" && Math.Abs(visualBase.sizeScale - 2f) < .001f,
            "cloned visual copies the template appearance");
        Check.That(!template.IsNull, "the template entity is preserved");
    }

    /// <summary>ABILITY：伤害事实触发拥有者的 OnOwnerDamaged / OnOwnerDealDamage 行为�?/summary>
    private static void AbilityPassiveDamageTriggers()
    {
        var store = new EntityStore();
        var attacker = Caster(store, 10);
        var victim = Caster(store);

        var victimAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("passive:damaged")
            .OnOwnerDamaged(e => e.Heal(EffectValueSpec.Constant(5f)))
            .BuildTo(victimAbility, 1);
        victimAbility.AddComponent(new AbilityOwner(victim));

        var attackerAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("passive:deal")
            .OnOwnerDealDamage(e => e.Heal(EffectValueSpec.Constant(3f)))
            .BuildTo(attackerAbility, 1);
        attackerAbility.AddComponent(new AbilityOwner(attacker));

        store.CreateEntity(new DamageEvent { source = attacker, target = victim });

        var root = new SystemRoot(store);
        root.Add(new AbilityPassiveTriggerSystem());
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(store.Query<HealEffectData>().Count == 2,
            "both passive behaviors create their effect chains");

        var targets = new HashSet<int>();
        store.Query<EffectTargetInfo>().ForEachEntity((ref EffectTargetInfo target, Entity _) =>
            targets.Add(target.targetUnit.Id));

        Check.That(targets.Contains(attacker.Id) && targets.Contains(victim.Id),
            "damaged behavior targets the attacker and dealt behavior targets the victim");
    }

    /// <summary>ABILITY：命�?死亡/装备/卸下/周期被动各自在对应事实下触发�?/summary>
    private static void AbilityPassiveOtherTriggers()
    {
        // OnHit：近战伤害事实触发攻击者技能�?
        var store = new EntityStore();
        var attacker = Caster(store, 10);
        var victim = Caster(store);
        var ability = store.CreateEntity();
        AbilitySpecBuilder.Create("passive:hit")
            .OnHit(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(ability, 1);
        ability.AddComponent(new AbilityOwner(attacker));
        store.CreateEntity(new DamageEvent
        {
            source = attacker,
            target = victim,
            damage = new DamageBase { damage = 10f, damageSrc = DamageSrc.Melee }
        });
        var damageRoot = new SystemRoot(store);
        damageRoot.Add(new AbilityPassiveTriggerSystem());
        damageRoot.Update(new UpdateTick(.01f, .01f));
        Check.That(store.Query<HealEffectData>().Count == 1, "OnHit fires on melee damage");

        // OnDeath：死亡事实触发死者技能�?
        var deathStore = new EntityStore();
        var dying = Caster(deathStore);
        var killer = Caster(deathStore, 10);
        var deathAbility = deathStore.CreateEntity();
        AbilitySpecBuilder.Create("passive:death")
            .OnDeath(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(deathAbility, 1);
        deathAbility.AddComponent(new AbilityOwner(dying));
        deathStore.CreateEntity(new UnitDiedEvent { unit = dying, source = killer });
        var deathRoot = new SystemRoot(deathStore);
        deathRoot.Add(new AbilityPassiveDeathSystem());
        deathRoot.Update(new UpdateTick(.01f, .01f));
        Check.That(deathStore.Query<HealEffectData>().Count == 1, "OnDeath fires when the owner dies");

        // OnEquip / OnUnequip：装备与卸下事实触发拥有者技能�?
        var itemStore = new EntityStore();
        var unit = itemStore.CreateEntity(new ItemSlotContainer { maxSlots = 1 });
        var equipAbility = itemStore.CreateEntity();
        AbilitySpecBuilder.Create("passive:equip")
            .OnEquip(e => e.Heal(EffectValueSpec.Constant(1f)))
            .OnUnequip(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(equipAbility, 1);
        equipAbility.AddComponent(new AbilityOwner(unit));
        var item = itemStore.CreateEntity(new ItemBase());
        var itemRoot = new SystemRoot(itemStore);
        itemRoot.Add(new ItemAttachWorkflowSystem());
        itemRoot.Add(new ItemRemoveWorkflowSystem());
        ItemHelper.EquipToUnit(item, unit, 0);
        itemRoot.Update(new UpdateTick(.01f, .01f));
        Check.That(item.HasComponent<ItemOwner>(), "fixture item is attached");
        Check.That(itemStore.Query<HealEffectData>().Count == 1, "OnEquip fires when the item is attached");

        ItemHelper.DropToGround(item, 0f, 0f);
        itemRoot.Update(new UpdateTick(.01f, .02f));
        Check.That(itemStore.Query<HealEffectData>().Count == 2, "OnUnequip fires when the item is detached");

        // Periodic：按间隔触发�?
        var periodicStore = new EntityStore();
        var owner = Caster(periodicStore);
        var periodicAbility = periodicStore.CreateEntity();
        AbilitySpecBuilder.Create("passive:periodic")
            .Periodic(1f, e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(periodicAbility, 1);
        periodicAbility.AddComponent(new AbilityOwner(owner));
        var periodicRoot = new SystemRoot(periodicStore);
        periodicRoot.Add(new AbilityPeriodicTriggerSystem());
        periodicRoot.Update(new UpdateTick(.6f, .6f));
        Check.That(periodicStore.Query<HealEffectData>().Count == 0, "periodic does not fire early");
        periodicRoot.Update(new UpdateTick(.6f, 1.2f));
        Check.That(periodicStore.Query<HealEffectData>().Count == 1, "periodic fires after the interval");
    }

    /// <summary>ABILITY：被动链深随效果/请求/事件传递，超过上限不再触发�?/summary>
    private static void AbilityPassiveChainDepth()
    {
        var store = new EntityStore();
        var attacker = Caster(store, 10);
        var victim = Caster(store);
        var ability = store.CreateEntity();
        AbilitySpecBuilder.Create("passive:chain")
            .OnOwnerDamaged(e => e.Damage(EffectValueSpec.Constant(10f)))
            .BuildTo(ability, 1);
        ability.AddComponent(new AbilityOwner(victim));

        var passiveRoot = new SystemRoot(store);
        passiveRoot.Add(new AbilityPassiveTriggerSystem());

        var capped = store.CreateEntity(
            new DamageEvent
            {
                source = attacker,
                target = victim,
                damage = new DamageBase { damage = 1f, damageSrc = DamageSrc.Skill }
            },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = attacker,
                target = victim,
                chainDepth = TriggerChainRules.MaxDepth + 1
            });
        passiveRoot.Update(new UpdateTick(.01f, .01f));
        Check.That(store.Query<DamageEffectData>().Count == 0,
            "events beyond the chain cap do not fire passives");

        var fired = store.CreateEntity(
            new DamageEvent
            {
                source = attacker,
                target = victim,
                damage = new DamageBase { damage = 1f, damageSrc = DamageSrc.Skill }
            },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = attacker,
                target = victim,
                chainDepth = 3
            });
        passiveRoot.Update(new UpdateTick(.01f, .02f));
        Check.That(store.Query<DamageEffectData>().Count == 1, "an event below the cap fires the passive");

        var effectDepth = -1;
        store.Query<DamageEffectData>().ForEachEntity((ref DamageEffectData _, Entity entity) =>
            effectDepth = entity.GetComponent<TriggerChain>().depth);
        Check.That(effectDepth == 4, "the passive effect carries parent depth + 1");

        var pipeline = new SystemRoot(store);
        pipeline.Add(new DamageEffectSystem());
        pipeline.Add(new DamageResolveSystem());
        pipeline.Update(new UpdateTick(.01f, .03f));

        var depthFour = 0;
        store.Query<DamageEvent>().ForEachEntity((ref DamageEvent _, Entity entity) =>
        {
            if (entity.TryGetComponent<TriggerEventMarker>(out var marker) && marker.chainDepth == 4)
                depthFour++;
        });
        Check.That(depthFour == 1, "the resolved damage event keeps the chain depth");
    }

    /// <summary>TRIGGER：新增内置条件（HasBuff/生命阈�?死亡/存活）与注册校验�?/summary>
    private static void TriggerConditionLibrary()
    {
        static Entity Fire(EntityStore store, Entity source, Entity target)
        {
            return store.CreateEntity(
                new DamageEvent { source = source, target = target },
                new TriggerEventMarker
                {
                    eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                    source = source,
                    target = target
                });
        }

        // HealthBelow
        var store1 = new EntityStore();
        var unit1 = Caster(store1);
        var attacker1 = Caster(store1, 10);
        AttributeHelper.GetOrCreateAttr(unit1, AttributeHelper.Health, 100f);
        AttributeHelper.SetCurrent(unit1, AttributeHelper.Health, 20f);
        var hits1 = 0;
        var action1 = TriggerActionRegistry.Register((_, _) => hits1++);
        TriggerHelper.Register(store1, b => b.OnEvent<DamageEvent>()
            .When(TriggerConditions.HealthBelow(.5f))
            .Then(new TriggerAction { actionId = action1 }));
        Fire(store1, attacker1, unit1);
        var root1 = new SystemRoot(store1);
        root1.Add(new TriggerSystem());
        root1.Update(new UpdateTick(.01f, .01f));
        Check.That(hits1 == 1, "HealthBelow matches a low-health target");

        // HasBuff
        var store2 = new EntityStore();
        var unit2 = Caster(store2);
        var attacker2 = Caster(store2, 10);
        BuffHelper.AddTimedBuff(store2, unit2, unit2, "cond:buff", AttributeHelper.Health,
            ModifyType.Flat, 1f, 5f);
        var hits2 = 0;
        var action2 = TriggerActionRegistry.Register((_, _) => hits2++);
        TriggerHelper.Register(store2, b => b.OnEvent<DamageEvent>()
            .When(TriggerConditions.HasBuff("cond:buff"))
            .Then(new TriggerAction { actionId = action2 }));
        Fire(store2, attacker2, unit2);
        var root2 = new SystemRoot(store2);
        root2.Add(new TriggerSystem());
        root2.Update(new UpdateTick(.01f, .01f));
        Check.That(hits2 == 1, "HasBuff matches a buffed target");

        // TargetIsDead
        var store3 = new EntityStore();
        var dead = store3.CreateEntity(new UnitLifeState
        {
            isAlive = false,
            lifePhase = UnitLifecyclePhase.Death
        });
        var attacker3 = Caster(store3, 10);
        var hits3 = 0;
        var action3 = TriggerActionRegistry.Register((_, _) => hits3++);
        TriggerHelper.Register(store3, b => b.OnEvent<DamageEvent>()
            .When(TriggerConditions.TargetIsDead())
            .Then(new TriggerAction { actionId = action3 }));
        Fire(store3, attacker3, dead);
        var root3 = new SystemRoot(store3);
        root3.Add(new TriggerSystem());
        root3.Update(new UpdateTick(.01f, .01f));
        Check.That(hits3 == 1, "TargetIsDead matches a dead target");

        // TargetIsAlive
        var store4 = new EntityStore();
        var alive = Caster(store4);
        var attacker4 = Caster(store4, 10);
        var hits4 = 0;
        var action4 = TriggerActionRegistry.Register((_, _) => hits4++);
        TriggerHelper.Register(store4, b => b.OnEvent<DamageEvent>()
            .When(TriggerConditions.TargetIsAlive())
            .Then(new TriggerAction { actionId = action4 }));
        Fire(store4, attacker4, alive);
        var root4 = new SystemRoot(store4);
        root4.Add(new TriggerSystem());
        root4.Update(new UpdateTick(.01f, .01f));
        Check.That(hits4 == 1, "TargetIsAlive matches a living target");

        // 注册校验：HasBuff 缺参�?
        var rejected = false;
        try
        {
            TriggerHelper.Register(new EntityStore(), b => b.OnEvent<DamageEvent>()
                .When(new TriggerCondition { conditionId = 4 }));
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        Check.That(rejected, "HasBuff without buffId is rejected at registration");
    }

    /// <summary>TRIGGER：新增动作（移除 Buff/驱散/击杀/打断）在事件上下文下生效�?/summary>
    private static void TriggerActionLibrary()
    {
        static Entity Fire(EntityStore store, Entity source, Entity target)
        {
            return store.CreateEntity(
                new DamageEvent { source = source, target = target },
                new TriggerEventMarker
                {
                    eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                    source = source,
                    target = target
                });
        }

        // RemoveBuff
        var store1 = new EntityStore();
        var unit1 = Caster(store1);
        var attacker1 = Caster(store1, 10);
        BuffHelper.AddTimedBuff(store1, unit1, unit1, "action:buff", AttributeHelper.Health,
            ModifyType.Flat, 1f, 5f);
        TriggerHelper.Register(store1, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.RemoveBuff("action:buff")));
        Fire(store1, attacker1, unit1);
        var root1 = new SystemRoot(store1);
        root1.Add(new TriggerSystem());
        root1.Update(new UpdateTick(.01f, .01f));
        Check.That(!BuffHelper.HasBuff(unit1, "action:buff"), "RemoveBuff removes the target buff");

        // PurgeDebuffs
        var store2 = new EntityStore();
        var unit2 = Caster(store2);
        var attacker2 = Caster(store2, 10);
        BuffHelper.Stun(store2, unit2, attacker2, 5f);
        TriggerHelper.Register(store2, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.PurgeDebuffs()));
        Fire(store2, attacker2, unit2);
        var root2 = new SystemRoot(store2);
        root2.Add(new TriggerSystem());
        root2.Update(new UpdateTick(.01f, .01f));
        Check.That(!BuffHelper.HasBuff(unit2, "control:stun"), "PurgeDebuffs clears debuffs");

        // Kill
        var store3 = new EntityStore();
        var victim = Caster(store3);
        var attacker3 = Caster(store3, 10);
        TriggerHelper.Register(store3, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.Kill()));
        Fire(store3, attacker3, victim);
        var root3 = new SystemRoot(store3);
        root3.Add(new TriggerSystem());
        root3.Update(new UpdateTick(.01f, .01f));
        Check.That(victim.TryGetComponent<UnitLifeState>(out var deadState)
            && !deadState.isAlive && deadState.lifePhase == UnitLifecyclePhase.Death,
            "Kill moves the target into death");

        // InterruptCast
        var store4 = new EntityStore();
        var caster4 = Caster(store4);
        var attacker4 = Caster(store4, 10);
        var interruptedAbility = Ability(store4, "action:interrupt", range: 1000, castPoint: 1);
        caster4.AddComponent(new CastState
        {
            phase = CastPhase.Casting,
            ability = interruptedAbility,
            timer = 1f
        });
        TriggerHelper.Register(store4, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.InterruptCast()));
        Fire(store4, attacker4, caster4);
        var root4 = new SystemRoot(store4);
        root4.Add(new TriggerSystem());
        root4.Update(new UpdateTick(.01f, .01f));
        Check.That(caster4.Tags.Has<CastInterruptedTag>(), "InterruptCast marks the target interrupted");

        // 注册校验：RemoveBuff �?buffId
        var rejected = false;
        try
        {
            TriggerHelper.Register(new EntityStore(), b => b.OnEvent<DamageEvent>()
                .Then(new TriggerAction { actionId = 6 }));
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        Check.That(rejected, "RemoveBuff without buffId is rejected at registration");
    }

    /// <summary>SYNC：批量载荷合并�?12 上限续发、接收拆分、限流与队列上限�?/summary>
    private static void SyncBatchTransport()
    {
        var merged = SyncBatch.BuildPayload(new List<string> { "a", "b", "c" }, out var mergedCount);
        Check.That(merged == "a||b||c" && mergedCount == 3, "messages merge with the outer separator");

        var first = new string('x', 300);
        var second = new string('y', 300);
        var limited = SyncBatch.BuildPayload(new List<string> { first, second }, out var limitedCount);
        Check.That(limited == first && limitedCount == 1, "payload above 512 keeps the rest queued");

        var oversized = new string('z', 600);
        var alone = SyncBatch.BuildPayload(new List<string> { oversized }, out var aloneCount);
        Check.That(alone == oversized && aloneCount == 1, "a single oversized message is sent intact");

        var parts = SyncBatch.SplitPayload("a||b||||c");
        Check.That(parts.Count == 3 && parts[0] == "a" && parts[2] == "c", "batch split skips empty segments");

        var received = new List<string>();
        SyncHelper.Register("sync:batch", (_, data) => received.Add(data));
        SyncHelper.DispatchPayload("sync:batch", "x||y||z", null);
        Check.That(received.Count == 3 && received[0] == "x" && received[2] == "z",
            "batch payload dispatches each message");
        SyncHelper.Unregister("sync:batch");

        SyncHelper.ResetForTests();
        var sent = new List<string>();
        SyncHelper.SetTransportForTests((_, payload) => sent.Add(payload));
        AsyncHelper.Send("sync:q", "m1");
        AsyncHelper.Send("sync:q", "m2");
        Check.That(sent.Count == 0, "sends are queued instead of transmitted immediately");
        SyncHelper.FlushDue(0f);
        Check.That(sent.Count == 1 && sent[0] == "m1||m2", "the first flush merges same-tick sends");

        AsyncHelper.Send("sync:q", first);
        AsyncHelper.Send("sync:q", second);
        SyncHelper.FlushDue(0.8f);
        Check.That(sent.Count == 2 && sent[1] == first, "a capped payload sends one message per flush");
        SyncHelper.FlushDue(0.81f);
        Check.That(sent.Count == 2, "the per-prefix interval delays the next flush");
        SyncHelper.FlushDue(0.9f);
        Check.That(sent.Count == 3 && sent[2] == second, "the remaining message flushes after the interval");

        for (var i = 0; i < SyncBatch.MaxPendingMessages + 2; i++)
            AsyncHelper.Send("sync:cap", "m" + i);
        Check.That(SyncHelper.PendingCount("sync:cap") == SyncBatch.MaxPendingMessages,
            "pending queue is capped");

        SyncHelper.ResetForTests();
        SyncHelper.SetTransportForTests((_, _) => { });
        AsyncHelper.Send("sync:grammar", "ok");
        var rejected = false;
        try { SyncHelper.Encode("act", ""); } catch (ArgumentException) { rejected = true; }
        Check.That(rejected, "empty encoded argument is rejected");

        rejected = false;
        try { SyncHelper.Encode("act", "a|b"); } catch (ArgumentException) { rejected = true; }
        Check.That(rejected, "argument containing the field separator is rejected");

        rejected = false;
        try { AsyncHelper.Send("sync:grammar", "x||y"); } catch (ArgumentException) { rejected = true; }
        Check.That(rejected, "raw message containing the batch separator is rejected");

        SyncHelper.ResetForTests();
    }

    /// <summary>ABILITY：打断标签只作用于施法中的单位，空闲期残留不阻断新施法�?/summary>
    private static void InterruptTagLifetime()
    {
        // 空闲单位残留打断标签：新施法应清除标签并正常进入前摇�?
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = Ability(store, "interrupt-tag", range: 1000, castPoint: 5);
        unit.AddTag<CastInterruptedTag>();
        var root = CastRoot(store);
        unit.AddComponent(new CastRequest { ability = ability });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(unit.HasComponent<CastState>() && !unit.Tags.Has<CastInterruptedTag>(),
            "a stale interrupt tag does not block a new cast");

        // 空闲单位不会�?InterruptCast 动作打上标签�?
        var idleStore = new EntityStore();
        var idle = Caster(idleStore);
        var attacker = Caster(idleStore, 10);
        TriggerHelper.Register(idleStore, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.InterruptCast()));
        idleStore.CreateEntity(
            new DamageEvent { source = attacker, target = idle },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = attacker,
                target = idle
            });
        var idleRoot = new SystemRoot(idleStore);
        idleRoot.Add(new TriggerSystem());
        idleRoot.Update(new UpdateTick(.01f, .01f));
        Check.That(!idle.Tags.Has<CastInterruptedTag>(), "InterruptCast ignores an idle target");

        // 施法中的单位会被 InterruptCast 动作打上标签�?
        var castStore = new EntityStore();
        var caster = Caster(castStore);
        var castAttacker = Caster(castStore, 10);
        var castAbility = Ability(castStore, "interrupt-active", range: 1000, castPoint: 5);
        caster.AddComponent(new CastState
        {
            phase = CastPhase.Casting,
            ability = castAbility,
            timer = 1f
        });
        TriggerHelper.Register(castStore, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.InterruptCast()));
        castStore.CreateEntity(
            new DamageEvent { source = castAttacker, target = caster },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = castAttacker,
                target = caster
            });
        var castRoot = new SystemRoot(castStore);
        castRoot.Add(new TriggerSystem());
        castRoot.Update(new UpdateTick(.01f, .01f));
        Check.That(caster.Tags.Has<CastInterruptedTag>(), "InterruptCast tags a casting target");
    }

    /// <summary>ABILITY：非物品技能登�?owner 后，只有 owner 能发起施法�?/summary>
    private static void CastRequestOwnership()
    {
        var store = new EntityStore();
        var caster = Caster(store);
        var owner = Caster(store, 10);
        var ability = Ability(store, "ownership", range: 1000, castPoint: 5);
        ability.AddComponent(new AbilityOwner(owner));
        var root = CastRoot(store);

        caster.AddComponent(new CastRequest { ability = ability });
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(!caster.HasComponent<CastState>() && !caster.HasComponent<CastRequest>(),
            "a foreign-owned ability request is rejected");
        Check.That(ability.GetComponent<AbilityBase>().state == AbilityState.Ready,
            "rejected request keeps the ability ready");

        owner.AddComponent(new CastRequest { ability = ability });
        root.Update(new UpdateTick(.05f, .1f));
        Check.That(owner.HasComponent<CastState>(), "the owner can cast the ability");
    }

    /// <summary>R3：来源技能或施法者被删除后，在途效果不抛异常，按无来源完成或跳过�?/summary>
    private static void EffectSourceDeleted()
    {
        var store = new EntityStore();
        var ability = store.CreateEntity();
        ability.DeleteEntity();
        Check.That(AbilityHelper.GetStat(ability, AbilityHelper.Range) == null,
            "a deleted ability yields no stat instead of throwing");

        var deadCaster = Caster(store);
        deadCaster.DeleteEntity();

        var line = store.CreateEntity(
            new LineSearchData { range = 100f, width = 10f },
            new EffectSource { caster = deadCaster },
            new EffectTargetInfo { targetX = 100f, targetY = 0f });
        line.AddTag<EffectPendingTag>();
        var lineRoot = new SystemRoot(store);
        lineRoot.Add(new LineSearchSystem());
        lineRoot.Update(new UpdateTick(.05f, .05f));
        Check.That(line.Tags.Has<EffectCompleted>(), "line search completes when the caster is deleted");

        var areaSearch = store.CreateEntity(
            new AreaSearchData { radiusValue = EffectValueSpec.Constant(100f) },
            new EffectSource { caster = deadCaster },
            new EffectTargetInfo { targetX = 0f, targetY = 0f });
        areaSearch.AddTag<EffectPendingTag>();
        var areaSearchRoot = new SystemRoot(store);
        areaSearchRoot.Add(new AreaSearchSystem());
        areaSearchRoot.Update(new UpdateTick(.05f, .1f));
        Check.That(areaSearch.Tags.Has<EffectCompleted>(), "area search completes when the caster is deleted");

        var areaCreate = store.CreateEntity(
            new GroundAreaCreateData { radius = 100f, duration = 1f },
            new EffectSource { caster = deadCaster },
            new EffectTargetInfo { targetX = 0f, targetY = 0f });
        areaCreate.AddTag<EffectPendingTag>();
        var areaRoot = new SystemRoot(store);
        areaRoot.Add(new GroundAreaCreateSystem());
        areaRoot.Update(new UpdateTick(.05f, .15f));
        Check.That(store.Query<GroundAreaData>().Count == 0, "no ground area is created without a caster");

        var area = store.CreateEntity(
            new GroundAreaData { radius = 100f },
            new GroundAreaSource { caster = deadCaster },
            new GroundAreaPeriodicDamageData
            {
                enabled = true,
                fallbackDamage = 10f,
                tickInterval = .01f,
                timeSinceTick = 1f,
                filter = TargetFilter.EnemyAlive
            },
            new Position { x = 0f, y = 0f, z = 0f });
        var damageRoot = new SystemRoot(store);
        damageRoot.Add(new GroundAreaPeriodicDamageSystem());
        damageRoot.Update(new UpdateTick(.05f, .2f));
        Check.That(store.Query<DamageRequest>().Count == 0, "periodic damage is skipped without a caster");
    }

    private sealed class ThemePanel : UIPanel
    {
        private readonly bool _overrideColor;

        public ThemePanel(string name, bool overrideColor) : base(name) => _overrideColor = overrideColor;

        public UIText Text { get; private set; } = null!;

        protected override void OnCreate(int parentFrame)
        {
            Root = new UIFrame(parentFrame)
            {
                Size = new UIVec(0.2f, 0.1f),
                Position = new UIVec(0.5f, 0.5f)
            };
            Text = new UIText(Root.Handle, "x") { MinSize = new UIVec(0.1f, 0.05f) };
            if (_overrideColor)
                Text.SetColor(1, 2, 3, 4);
            Root.AddChild(Text);
        }

        public override void Refresh()
        {
        }
    }

    private sealed class HitPanel : UIPanel
    {
        private readonly float _x;

        public HitPanel(string name, float x) : base(name) => _x = x;

        public UIButton Button { get; private set; } = null!;

        protected override void OnCreate(int parentFrame)
        {
            Root = new UIFrame(parentFrame)
            {
                Size = new UIVec(0.2f, 0.2f),
                Position = new UIVec(_x, 0.5f)
            };
            Button = new UIButton(Root.Handle)
            {
                Size = new UIVec(0.1f, 0.1f),
                Position = new UIVec(_x, 0.5f)
            };
            Root.AddChild(Button);
        }

        public override void Refresh()
        {
        }
    }

    // ---------------- B tick 中断异常 ----------------

    /// <summary>B1：RemoveByKey 不在查询循环内做结构变更�?/summary>
    private static void RemoveByKeyOutsideQuery()
    {
        var store = Game.Store;
        var owner = store.CreateEntity();
        var wings = store.CreateEntity(new EffectVisualLink { owner = owner, key = "wings" });
        var other = store.CreateEntity(new EffectVisualLink { owner = owner, key = "other" });
        var effect = store.CreateEntity(
            new EffectSource { caster = owner },
            new EffectTargetInfo(),
            new EffectVisualData { kind = EffectVisualKind.RemoveByKey, key = "wings" });
        effect.AddTag<EffectPendingTag>();
        try
        {
            var root = new SystemRoot(store);
            root.Add(new EffectVisualSystem());
            root.Update(new UpdateTick(.05f, .05f));
            Check.That(wings.HasComponent<EffectDestroyRequest>(), "the matching visual is destroyed");
            Check.That(!other.HasComponent<EffectDestroyRequest>(), "other keys are kept");
            Check.That(effect.Tags.Has<EffectCompleted>(), "the remove step completes");
        }
        finally
        {
            foreach (var entity in new[] { effect, wings, other, owner })
                if (!entity.IsNull) entity.DeleteEntity();
        }
    }

    /// <summary>B2：无来源的近战伤害正常结算，不影响同轮其他请求�?/summary>
    private static void SourcelessDamage()
    {
        var store = new EntityStore();
        var target = Caster(store);
        AttributeHelper.GetOrCreateAttr(target, AttributeHelper.Health, 100);
        var attacker = Caster(store);
        store.CreateEntity(new DamageRequest
        {
            target = target,
            damage = new DamageBase { damage = 10, damageType = DamageType.Physical, damageSrc = DamageSrc.Melee, target = target }
        });
        store.CreateEntity(new DamageRequest
        {
            source = attacker,
            target = target,
            damage = new DamageBase { damage = 10, damageType = DamageType.Physical, damageSrc = DamageSrc.Melee, source = attacker, target = target }
        });
        var root = new SystemRoot(store);
        root.Add(new DamageResolveSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.Near(AttributeHelper.GetCurrent(target, AttributeHelper.Health), 80, "both requests settle");
        Check.That(store.Query<DamageRequest>().Count == 0, "no request is left behind");
    }

    /// <summary>B3：同步处理器抛异常后请求仍被删除，不会下一轮重放�?/summary>
    private static void SyncRequestDeletedOnThrow()
    {
        UISyncBridge.Reset();
        try
        {
            var calls = 0;
            UISyncBridge.Consume("correctness-throw", _ =>
            {
                calls++;
                throw new InvalidOperationException("handler failure");
            });
            var store = new EntityStore();
            var request = store.CreateEntity(new UISyncRequest { Prefix = "correctness-throw", Data = "x" });
            var root = new SystemRoot(store);
            root.Add(new UISyncResolveSystem());
            try { root.Update(new UpdateTick(.01f, .01f)); } catch (InvalidOperationException) { }
            Check.That(request.IsNull, "the request is deleted even when the handler throws");
            try { root.Update(new UpdateTick(.01f, .02f)); } catch (InvalidOperationException) { }
            Check.That(calls == 1, "the request is not replayed");
        }
        finally
        {
            UISyncBridge.Reset();
        }
    }

    // ---------------- C 死亡 / 生命 ----------------

    /// <summary>C1：没�?Health 属性的存活单位不会�?0 伤害击杀；有生命的单位照常死亡�?/summary>
    private static void NoHealthNotKilled()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var mortal = Caster(store);
        AttributeHelper.GetOrCreateAttr(mortal, AttributeHelper.Health, 10);
        store.CreateEntity(new DamageRequest { target = unit, damage = new DamageBase { damageType = DamageType.Real, target = unit } });
        store.CreateEntity(new DamageRequest { target = mortal, damage = new DamageBase { damage = 10, damageType = DamageType.Real, target = mortal } });
        var root = new SystemRoot(store);
        root.Add(new DamageResolveSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(UnitHelper.IsAlive(unit), "a unit without Health survives");
        Check.That(!UnitHelper.IsAlive(mortal), "a unit whose Health reaches zero dies");
    }

    /// <summary>C2：尸体不回血、不回蓝、不被治疗；存活单位照常回复�?/summary>
    private static void CorpseNoRegenNoHeal()
    {
        var store = new EntityStore();
        var corpse = Caster(store);
        AttributeHelper.GetOrCreateAttr(corpse, AttributeHelper.Health, 100);
        AttributeHelper.GetOrCreateAttr(corpse, AttributeHelper.HealthRegen, 10);
        AttributeHelper.GetOrCreateAttr(corpse, AttributeHelper.Mana, 100);
        AttributeHelper.GetOrCreateAttr(corpse, AttributeHelper.ManaRegen, 10);
        AttributeHelper.SetCurrent(corpse, AttributeHelper.Health, 0);
        AttributeHelper.SetCurrent(corpse, AttributeHelper.Mana, 0);
        UnitHelper.KillUnit(corpse);
        var living = Caster(store);
        AttributeHelper.GetOrCreateAttr(living, AttributeHelper.Health, 100);
        AttributeHelper.GetOrCreateAttr(living, AttributeHelper.HealthRegen, 10);
        AttributeHelper.SetCurrent(living, AttributeHelper.Health, 0);

        var root = new SystemRoot(store);
        root.Add(new HealthSystem());
        root.Add(new ManaSystem());
        root.Add(new HealResolveSystem());
        root.Update(new UpdateTick(1f, 1f));
        Check.Near(AttributeHelper.GetCurrent(corpse, AttributeHelper.Health), 0, "a corpse does not regenerate health");
        Check.Near(AttributeHelper.GetCurrent(corpse, AttributeHelper.Mana), 0, "a corpse does not regenerate mana");
        Check.Near(AttributeHelper.GetCurrent(living, AttributeHelper.Health), 10, "a living unit regenerates");

        store.CreateEntity(new HealRequest { source = living, target = corpse, amount = 50 });
        root.Update(new UpdateTick(.01f, 1.01f));
        Check.Near(AttributeHelper.GetCurrent(corpse, AttributeHelper.Health), 0, "a corpse cannot be healed");
        Check.That(store.Query<HealEvent>().Count == 0 && store.Query<HealRequest>().Count == 0,
            "the heal request is dropped without an event");
    }

    /// <summary>C3：复活与出池�?ECS 生命回满，复活后第一次受击不会直接死亡�?/summary>
    private static void RebornAndPoolRestoreHealth()
    {
        var store = new EntityStore();
        var unit = store.CreateEntity(new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive, rebornTime = 1f });
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Health, 100);
        AttributeHelper.SetCurrent(unit, AttributeHelper.Health, 0);
        UnitHelper.KillUnit(unit);
        var root = new SystemRoot(store);
        root.Add(new TimerTaskSystem());
        root.Add(new UnitRemoveNativeSystem());
        root.Add(new UnitLifecycleTransitionSystem());
        root.Add(new UnitRebornNativeSystem());
        root.Add(new UnitLifecycleDisposeSystem());
        root.Add(new DamageResolveSystem());
        root.Update(new UpdateTick(.1f, .1f));
        root.Update(new UpdateTick(3.1f, 3.2f));
        root.Update(new UpdateTick(1.1f, 4.3f));
        Check.That(UnitHelper.IsAlive(unit), "fixture is reborn");
        Check.Near(AttributeHelper.GetCurrent(unit, AttributeHelper.Health), 100, "reborn restores ECS health");

        store.CreateEntity(new DamageRequest { target = unit, damage = new DamageBase { damage = 30, damageType = DamageType.Real, target = unit } });
        root.Update(new UpdateTick(.01f, 4.31f));
        Check.That(UnitHelper.IsAlive(unit), "the first hit after reborn does not kill");
        Check.Near(AttributeHelper.GetCurrent(unit, AttributeHelper.Health), 70, "health after reborn hit");

        var pooled = Caster(store);
        AttributeHelper.GetOrCreateAttr(pooled, AttributeHelper.Health, 80);
        AttributeHelper.SetCurrent(pooled, AttributeHelper.Health, 5);
        UnitHelper.RequestPool(pooled);
        UnitHelper.AcquirePooled(pooled);
        Check.Near(AttributeHelper.GetCurrent(pooled, AttributeHelper.Health), 80, "acquiring from the pool restores health");
    }

    /// <summary>C4：光环不作用于死亡目标；owner 死亡时回收全部贡献�?/summary>
    private static void AuraSkipsDead()
    {
        var store = new EntityStore();
        var player = Player(store, 0);
        var owner = Owned(store, player, 0);
        var target = Owned(store, player, 10);
        var root = new SystemRoot(store);
        root.Add(new AuraSystem());
        AuraHelper.CreateAura(store, owner, "correctness", 50, AttributeHelper.Health, ModifyType.Flat, 10);
        root.Update(new UpdateTick(.5f, .5f));
        Check.That(store.Query<Buff>().Count == 1, "fixture applies the aura to the ally");

        UnitHelper.KillUnit(target);
        root.Update(new UpdateTick(.5f, 1f));
        Check.That(store.Query<Buff>().Count == 0, "a dead target loses the aura");

        ref var life = ref target.GetComponent<UnitLifeState>();
        life.isAlive = true;
        life.lifePhase = UnitLifecyclePhase.Alive;
        root.Update(new UpdateTick(.5f, 1.5f));
        Check.That(store.Query<Buff>().Count == 1, "a revived target regains the aura");

        UnitHelper.KillUnit(owner);
        root.Update(new UpdateTick(.5f, 2f));
        Check.That(store.Query<Buff>().Count == 0, "a dead owner stops the aura");
    }

    /// <summary>C5：闪电链不跳向尸体�?/summary>
    private static void ChainSkipsCorpse()
    {
        var store = new EntityStore();
        var attackerPlayer = Player(store, 0);
        var enemyPlayer = Player(store, 1);
        PlayerNative[] players = [attackerPlayer, enemyPlayer];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(attackerPlayer, enemyPlayer, false);
        var attacker = Owned(store, attackerPlayer, 0);
        var first = Owned(store, enemyPlayer, 10);
        var corpse = Owned(store, enemyPlayer, 40);
        UnitHelper.KillUnit(corpse);
        AttributeHelper.GetOrCreateAttr(attacker, AttributeHelper.AttackDamage, 100);
        AttributeHelper.GetOrCreateAttr(attacker, AttributeHelper.AttackRange, 200);
        AttackHelper.SetAttackType(attacker, AttackType.Chain);
        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Add(new AttackSimulationSystem());

        store.CreateEntity(new UnitAttackedRequest { attacker = attacker, target = first });
        root.Update(new UpdateTick(.01f, .01f));

        var targets = new List<Entity>();
        store.Query<DamageRequest>().ForEachEntity((ref DamageRequest request, Entity _) => targets.Add(request.target));
        Check.That(targets.Count == 1 && targets[0] == first, "the chain stops instead of jumping to a corpse");
    }

    /// <summary>C6：最终值下降后当前值向下夹紧，过期护盾不再吸收�?/summary>
    private static void CurrentClampedWhenMaxDrops()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.DamageShield, 0);
        var source = store.CreateEntity();
        ModifyHelper.AddModifierToUnit(unit, AttributeHelper.DamageShield, source, ModifyType.Flat, 100);
        var root = new SystemRoot(store);
        root.Add(new AttrCalculationSystem());
        root.Update(new UpdateTick(.05f, .05f));
        AttributeHelper.SetCurrent(unit, AttributeHelper.DamageShield, 100);
        Check.Near(AttributeHelper.GetCurrent(unit, AttributeHelper.DamageShield), 100, "fixture fills the shield");

        ModifyHelper.RemoveModifiersFromSource(source);
        root.Update(new UpdateTick(.05f, .1f));
        Check.Near(AttributeHelper.GetCurrent(unit, AttributeHelper.DamageShield), 0, "current follows the lowered maximum");
    }

    // ---------------- R 审查缺陷 ----------------

    /// <summary>R1：Buff 型持续伤害每跳扣血并产�?DamageEvent�?/summary>
    private static void BuffDotDealsDamage()
    {
        var store = new EntityStore();
        var target = Caster(store);
        AttributeHelper.GetOrCreateAttr(target, AttributeHelper.Health, 100);
        var caster = Caster(store);
        BuffHelper.ApplyBuff(store, target, caster, new BuffSpec(
            buffId: "dot-r1",
            icon: null,
            attrTypeId: AttributeHelper.Health,
            modifyType: ModifyType.Flat,
            value: 0f,
            duration: 1f,
            maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration,
            tickInterval: 0.1f,
            tickActionId: "DealDamage",
            tags: default,
            tickValue: 10f,
            kind: BuffKind.Tick));

        var root = new SystemRoot(store);
        root.Add(new DurationSystem());
        root.Add(new BuffTickSystem());
        root.Add(new DamageResolveSystem());
        root.Update(new UpdateTick(.11f, .11f));

        Check.Near(AttributeHelper.GetCurrent(target, AttributeHelper.Health), 90, "dot tick damages the target");
        Check.That(store.Query<DamageEvent>().Count == 1, "dot tick emits a damage event");
        Check.That(store.Query<DamageRequest>().Count == 0, "dot request settles in the same update");
    }

    /// <summary>R2：网格重建之间被删除的实体不得让空间查询抛异常�?/summary>
    private static void SpatialQuerySkipsDeleted()
    {
        var store = new EntityStore();
        var grid = new SpatialGrid(64f);
        var keep = store.CreateEntity(new Position(0, 0, 0));
        var gone = store.CreateEntity(new Position(1, 1, 0));
        grid.Insert(keep, 0, 0);
        grid.Insert(gone, 1, 1);
        gone.DeleteEntity();

        var circle = new List<Entity>();
        grid.QueryCircle(0, 0, 10, circle);
        Check.That(!circle.Contains(gone), "deleted entity excluded from circle query");
        Check.That(circle.Contains(keep), "live entity returned");

        var rect = new List<Entity>();
        grid.QueryRect(0, 0, 10, 10, rect);
        Check.That(!rect.Contains(gone), "deleted entity excluded from rect query");
    }

    /// <summary>R4：最终值被压成负数时，扣血与治疗不再抛异常，当前值归零并进入死亡�?/summary>
    private static void NegativeFinalDoesNotThrow()
    {
        var store = new EntityStore();
        var target = Caster(store);
        var health = AttributeHelper.GetOrCreateAttr(target, AttributeHelper.Health, 100);
        var value = health.GetComponent<AttrValue>();
        value.finalValue = -1f;
        health.AddComponent(value);

        var remaining = AttributeHelper.ModifyCurrent(target, AttributeHelper.Health, -10f);
        Check.Near(remaining, 0, "negative final clamps current to zero");
        AttributeHelper.SetCurrent(target, AttributeHelper.Health, 5f);
        Check.Near(AttributeHelper.GetCurrent(target, AttributeHelper.Health), 0, "set current stays at zero");

        var attacker = Caster(store);
        store.CreateEntity(new DamageRequest
        {
            source = attacker,
            target = target,
            damage = new DamageBase { damage = 10, damageType = DamageType.Physical, damageSrc = DamageSrc.Melee, source = attacker, target = target }
        });
        var root = new SystemRoot(store);
        root.Add(new DamageResolveSystem());
        root.Update(new UpdateTick(.05f, .05f));
        Check.That(store.Query<DamageRequest>().Count == 0, "damage request is consumed instead of replayed");
        Check.That(IsDead(target), "health depleted by damage enters death");
        Check.That(store.Query<UnitDiedEvent>().Count == 1, "death broadcasts exactly one event");
    }

    /// <summary>R4：负生命恢复把生命压�?0 时同样进入死亡，不留下零血存活单位�?/summary>
    private static void NegativeRegenDepletionKills()
    {
        var store = new EntityStore();
        var target = Caster(store);
        AttributeHelper.GetOrCreateAttr(target, AttributeHelper.Health, 10);
        AttributeHelper.GetOrCreateAttr(target, AttributeHelper.HealthRegen, -20);

        var root = new SystemRoot(store);
        root.Add(new HealthSystem());
        root.Update(new UpdateTick(1f, 1f));

        Check.Near(AttributeHelper.GetCurrent(target, AttributeHelper.Health), 0, "negative regen clamps health to zero");
        Check.That(IsDead(target), "zero health from regen enters death");
        Check.That(store.Query<UnitDiedEvent>().Count == 1, "regen death broadcasts one event");
    }

    /// <summary>R5：同步数值编解码固定用不变区域，异区编码后仍能一致解码�?/summary>
    private static void SyncFormatIsCultureIndependent()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            // 瑞典语区负号�?U+2212，旧实现在该区写出的数据无法被中文区解析
            CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
            var encodedFloat = SyncHelper.EncodeFloat(-1.5f);
            var encodedInt = SyncHelper.EncodeInt(-15);
            Check.That(encodedFloat == "-15", $"float payload stays ASCII: {encodedFloat}");
            Check.That(encodedInt == "-15", $"int payload stays ASCII: {encodedInt}");

            CultureInfo.CurrentCulture = new CultureInfo("zh-CN");
            Check.Near(SyncHelper.DecodeFloat(encodedFloat), -1.5f, "float round-trips across cultures");
            Check.That(int.Parse(encodedInt, CultureInfo.InvariantCulture) == -15, "int round-trips across cultures");
            Check.That(SyncHelper.EncodeFloat(12.34f) == "123", "float keeps one decimal digit");
            Check.Near(SyncHelper.DecodeFloat("123"), 12.3f, "decode matches encode scale");
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    // ---------------- D Buff / 属性贡�?----------------
    /// <summary>D1：永久可叠层 Buff 重复施加时叠层�?/summary>
    private static void PermanentBuffStacks()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        BuffHelper.AddStackableBuff(store, unit, unit, "permanent-stack", AttributeHelper.Health, ModifyType.Flat, 1, 3, -1);
        BuffHelper.AddStackableBuff(store, unit, unit, "permanent-stack", AttributeHelper.Health, ModifyType.Flat, 1, 3, -1);
        Check.That(BuffHelper.GetBuffStacks(unit, "permanent-stack") == 2, "a permanent stackable buff stacks");
    }

    /// <summary>D2：同 buffId 作用于不同属性时各自成立；按 buffId 移除全部�?/summary>
    private static void SameBuffIdDifferentAttrs()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Health, 100);
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.Mana, 50);
        BuffHelper.AddTimedBuff(store, unit, unit, "shared", AttributeHelper.Health, ModifyType.Flat, 10, 5);
        BuffHelper.AddTimedBuff(store, unit, unit, "shared", AttributeHelper.Mana, ModifyType.Flat, 5, 5);
        var root = new SystemRoot(store);
        root.Add(new AttrCalculationSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(store.Query<Buff>().Count == 2, "each attribute gets its own instance");
        Check.Near(AttributeHelper.GetFinalValue(unit, AttributeHelper.Health), 110, "health keeps its value");
        Check.Near(AttributeHelper.GetFinalValue(unit, AttributeHelper.Mana), 55, "mana receives its value");

        BuffHelper.RemoveBuff(unit, "shared");
        Check.That(store.Query<Buff>().Count == 0, "removing by id removes every instance");
    }

    /// <summary>D3：移除技能（销毁或保留）后其属性贡献被回收�?/summary>
    private static void AbilityContributionRemoved()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        unit.AddComponent(AbilitySlotContainer.WithSlots(2));
        AttributeHelper.GetOrCreateAttr(unit, AttributeHelper.ManaRegen, 1);
        var root = new SystemRoot(store);
        root.Add(new AbilityRemoveWorkflowSystem());
        root.Add(new AbilityAttributeApplySystem());
        root.Add(new AbilityAttributeRemoveSystem());
        root.Add(new AttrCalculationSystem());

        var destroyed = Talent(store);
        AbilitySlotHelper.AttachAbilityToSlot(unit, destroyed, 0);
        root.Update(new UpdateTick(.05f, .05f));
        Check.Near(AttributeHelper.GetFinalValue(unit, AttributeHelper.ManaRegen), 1.75, "fixture applies the contribution");
        AbilitySlotHelper.RemoveAbilityFromSlot(unit, 0);
        root.Update(new UpdateTick(.05f, .1f));
        Check.Near(AttributeHelper.GetFinalValue(unit, AttributeHelper.ManaRegen), 1, "destroying the ability removes its contribution");

        var kept = Talent(store);
        AbilitySlotHelper.AttachAbilityToSlot(unit, kept, 1);
        root.Update(new UpdateTick(.05f, .15f));
        store.CreateEntity(new AbilityRemoveRequest { unit = unit, slotIndex = 1, destroyAbility = false });
        root.Update(new UpdateTick(.05f, .2f));
        Check.Near(AttributeHelper.GetFinalValue(unit, AttributeHelper.ManaRegen), 1, "detaching the ability removes its contribution");
    }

    // ---------------- E 效果 / 弹道 ----------------

    /// <summary>E1：抛物线弹道按固定起点推进，到达时回到起点高度�?/summary>
    private static void ParabolicProjectile()
    {
        var store = new EntityStore();
        var effect = store.CreateEntity(
            new ProjectileData { trajectoryType = ProjectileTrajectoryType.Parabolic, speed = 100f, arrivalThreshold = 1f },
            new EffectSource(),
            new EffectTargetInfo { targetX = 1000, targetY = 0 },
            new Position(0, 0, 0),
            new ProjectileRuntimeState { phase = ProjectileLifecyclePhase.PendingStart });
        effect.AddTag<EffectPendingTag>();
        var root = new SystemRoot(store);
        root.Add(new ProjectileSystem());
        var steps = 0;
        while (steps < 500 && effect.GetComponent<ProjectileRuntimeState>().phase
                   is ProjectileLifecyclePhase.PendingStart or ProjectileLifecyclePhase.InFlight)
        {
            steps++;
            root.Update(new UpdateTick(.1f, steps * .1f));
        }

        Check.That(steps is >= 95 and <= 105, $"arrival takes distance / speed (steps={steps})");
        Check.Near(effect.GetComponent<Position>().z, 0, "the arc lands at the start height", .01);
    }

    /// <summary>E2：线形搜索父效果不自行结算，主目标只受一次伤害�?/summary>
    private static void LineParentDoesNotSettle()
    {
        var store = new EntityStore();
        var (caster, target) = Enemies(store, 0, 200);
        var effect = store.CreateEntity(
            new EffectSource { caster = caster },
            new EffectTargetInfo { targetUnit = target, targetX = 200, targetY = 0 },
            new LineSearchData { range = 600, width = 100, filter = TargetFilter.EnemyAlive },
            new DamageEffectData { value = EffectValueSpec.Constant(10), damageType = DamageType.Real, damageSrc = DamageSrc.Skill });
        effect.AddTag<EffectPendingTag>();
        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Add(new LineSearchSystem());
        root.Add(new DamageEffectSystem());
        root.Update(new UpdateTick(.05f, .05f));

        var hits = 0;
        store.Query<DamageRequest>().ForEachEntity((ref DamageRequest request, Entity _) =>
        {
            if (request.target == target) hits++;
        });
        Check.That(hits == 1, $"the primary target is hit once (hits={hits})");
    }

    /// <summary>E3：子效果目标坐标取命中目标位置�?/summary>
    private static void ChildEffectTargetPosition()
    {
        var store = new EntityStore();
        var caster = Caster(store);
        var hit = Caster(store, 300, 40);
        var parent = store.CreateEntity(new EffectSource { caster = caster }, new EffectTargetInfo { targetX = 500, targetY = 500 });
        var child = AbilityEffectHelper.CreateChildEffect(parent, hit);
        var info = child.GetComponent<EffectTargetInfo>();
        Check.Near(info.targetX, 300, "child target X is the hit position");
        Check.Near(info.targetY, 40, "child target Y is the hit position");
    }

    /// <summary>E4：效果管线把请求与事件写入效�?目标所�?Store�?/summary>
    private static void EffectPipelineUsesOwnerStore()
    {
        var store = new EntityStore();
        var caster = Caster(store);
        var target = Caster(store, 10);
        var effect = store.CreateEntity(
            new EffectSource { caster = caster },
            new EffectTargetInfo { targetUnit = target },
            new DamageEffectData { value = EffectValueSpec.Constant(10), damageType = DamageType.Real, damageSrc = DamageSrc.Skill });
        effect.AddTag<EffectPendingTag>();
        store.CreateEntity(new BuffApplyRequest
        {
            source = caster,
            target = target,
            buffId = "store",
            duration = 5,
            attrTypeId = AttributeHelper.Health,
            modifyType = ModifyType.Flat,
            value = 5,
            kind = BuffKind.Attribute
        });
        var root = new SystemRoot(store);
        root.Add(new DamageEffectSystem());
        root.Add(new BuffApplyResolveSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(store.Query<DamageRequest>().Count == 1, "the damage request is written to the effect store");
        Check.That(store.Query<Buff>().Count == 1 && store.Query<BuffAppliedEvent>().Count == 1,
            "the buff and its event are written to the target store");
    }

    /// <summary>E5：地面周期伤害保留余数；引导整数倍时长触发完�?tick 次数�?/summary>
    private static void PeriodicTiming()
    {
        var store = new EntityStore();
        var caster = Caster(store);
        Caster(store, 10);
        var area = store.CreateEntity(
            new GroundAreaData { radius = 100 },
            new GroundAreaSource { caster = caster },
            new GroundAreaPeriodicDamageData
            {
                enabled = true,
                damageValue = EffectValueSpec.Constant(1),
                tickInterval = 1,
                damageType = DamageType.Real,
                damageSrc = DamageSrc.Skill,
                filter = TargetFilter.Alive
            },
            new Position(0, 0, 0));
        var ground = new SystemRoot(store);
        ground.Add(new SpatialGridSystem());
        ground.Add(new GroundAreaPeriodicDamageSystem());
        for (var i = 1; i <= 4; i++) ground.Update(new UpdateTick(.75f, i * .75f));
        Check.That(store.Query<DamageRequest>().Count == 3, $"3 seconds of 1-second ticks hit 3 times (hits={store.Query<DamageRequest>().Count})");
        area.DeleteEntity();

        var channelStore = new EntityStore();
        var channeler = Caster(channelStore);
        var ability = channelStore.CreateEntity();
        AbilitySpecBuilder.Create("e5-channel")
            .BaseValue(AbilityHelper.Range, 1000)
            .Channel(2f, .5f)
            .OnChannelTick(e => e.Damage(EffectValueSpec.Constant(1), DamageType.Real))
            .BuildTo(ability, 1);
        var cast = CastRoot(channelStore);
        channeler.AddComponent(new CastRequest { ability = ability });
        for (var i = 1; i <= 12; i++) cast.Update(new UpdateTick(.25f, i * .25f));
        Check.That(!channeler.HasComponent<CastState>(), "fixture finishes the channel");
        Check.That(channelStore.Query<EffectSource>().Count == 4,
            $"a 2s channel with 0.5s ticks fires 4 times (ticks={channelStore.Query<EffectSource>().Count})");
    }

    // ---------------- F 维护 ----------------

    /// <summary>F1：自定义筛选回调内嵌套查询不影响外层结果�?/summary>
    private static void GroupQueryReentrant()
    {
        var store = new EntityStore();
        for (var i = 0; i < 5; i++) store.CreateEntity(new Position(i * 10, 0, 0));
        var root = new SystemRoot(store);
        root.Add(new SpatialGridSystem());
        root.Update(new UpdateTick(.01f, .01f));
        const string plain = "correctness-plain";
        const string nested = "correctness-nested";
        TargetFilterRegistry.Register(plain, (_, _) => true);
        TargetFilterRegistry.Register(nested, (_, _) => GroupHelper.FindInCircle(default, 0, 0, 100).Count >= 0);
        try
        {
            var expected = GroupHelper.FindInCircle(default, 0, 0, 100, TargetFilter.None, plain);
            var actual = GroupHelper.FindInCircle(default, 0, 0, 100, TargetFilter.None, nested);
            Check.That(expected.Count == 5 && actual.Count == expected.Count && actual.All(expected.Contains),
                "a nested query does not corrupt the outer result");
        }
        finally
        {
            TargetFilterRegistry.Unregister(plain);
            TargetFilterRegistry.Unregister(nested);
        }
    }

    /// <summary>F2：主计时器启动路径不向控制台输出调试信息（源码断言）�?/summary>
    private static void BootstrapHasNoDebugOutput()
    {
        var source = CompilationTest.Read("War3Frame/Src/Systems/Native/War3NativeBootstrap.cs");
        Check.That(!source.Contains("Console.WriteLine", StringComparison.Ordinal), "bootstrap has no Console.WriteLine");
    }

    /// <summary>F3：输入根为空时积压输入被丢弃，不会在之后的根上触发点击或双击�?/summary>
    private static void PumpDropsInputWithoutRoot()
    {
        UIHitRegistry.Reset();
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        var panel = new UIFrame(0);
        try
        {
            panel.Size = new UIVec(0.8f, 0.6f);
            panel.Position = new UIVec(0.4f, 0.3f);
            var button = new UIButton(0);
            panel.AddChild(button);
            button.Size = new UIVec(0.1f, 0.1f);
            button.Position = new UIVec(0.4f, 0.3f);
            panel.FlushLayout();
            var pressed = 0;
            button.Pressed += _ => pressed++;
            button.DoublePressed += _ => pressed += 100;

            foreach (var kind in new[] { UIRawKind.LeftDown, UIRawKind.LeftUp, UIRawKind.LeftDown, UIRawKind.LeftUp })
                UIInputQueue.Enqueue(new UIRawInput(kind, 0.4f, 0.3f, 0));
            UIInput.Pump(0.01f);
            UIInput.Root = panel;
            UIInput.Pump(0.02f);
            Check.That(pressed == 0, $"stale input is not dispatched (pressed={pressed})");
        }
        finally
        {
            panel.Destroy();
            UIInput.ResetDispatch();
            UIInputQueue.Reset();
            UIHitRegistry.Reset();
        }
    }

    /// <summary>F4：同一轮两件物品抢同一槽位，只挂载一件，另一件保留在地面且视觉不变�?/summary>
    private static void PickupSameSlot()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 }, new Position { x = 0, y = 0 });
        var first = GroundItem(store);
        var second = GroundItem(store);
        var root = new SystemRoot(store);
        root.Add(new ItemPickupWorkflowSystem());
        root.Add(new ItemAttachWorkflowSystem());

        ItemHelper.RequestPickup(owner, first, 0);
        ItemHelper.RequestPickup(owner, second, 0);
        root.Update(new UpdateTick(.01f, .01f));
        root.Update(new UpdateTick(.01f, .02f));

        var equipped = new[] { first, second }.Where(item => item.Tags.Has<ItemEquippedTag>()).ToArray();
        Check.That(equipped.Length == 1, "exactly one item is attached");
        var loser = equipped[0] == first ? second : first;
        var visual = loser.GetComponent<ItemGroundVisual>().effect;
        Check.That(loser.Tags.Has<ItemGroundTag>() && !visual.IsNull && !visual.HasComponent<EffectDestroyRequest>(),
            "the other item stays on the ground with its visual");
        Check.That(store.Query<ItemAttachRequest>().Count == 0, "no attach request is left behind");
    }

    // ---------------- 夹具 ----------------

    private static SystemRoot CastRoot(EntityStore store)
    {
        var root = new SystemRoot(store);
        root.Add(new CastRequestSystem());
        root.Add(new MoveToCastSystem());
        root.Add(new CastingSystem());
        root.Add(new ChannelingSystem());
        root.Add(new MoveSystem());
        return root;
    }

    /// <summary>按生命周期判定死亡，避免依赖框架内部 helper�?/summary>
    private static bool IsDead(Entity unit)
        => unit.TryGetComponent<UnitLifeState>(out var state) && state.lifePhase == UnitLifecyclePhase.Death;

    private static Entity Caster(EntityStore store, float x = 0, float y = 0)
        => store.CreateEntity(new Position(x, y, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });

    private static Entity Ability(EntityStore store, string name, float range, float castPoint,
        float channel = 0, float backswing = 0, float cooldown = 0, float manaCost = 0)
    {
        var ability = store.CreateEntity();
        var builder = AbilitySpecBuilder.Create(name)
            .BaseValue(AbilityHelper.Range, range)
            .BaseValue(AbilityHelper.CooldownDuration, cooldown)
            .BaseValue(AbilityHelper.ManaCost, manaCost)
            .CastPoint(castPoint)
            .Backswing(backswing);
        if (channel > 0) builder.Channel(channel);
        builder.BuildTo(ability, 1);
        return ability;
    }

    private static Entity Talent(EntityStore store)
    {
        var ability = AbilityHelper.CreateAbility("correctness-talent", store: store);
        ability.AddComponent(new AttributeContributionEntry { attrTypeId = AttributeHelper.ManaRegen, modifyType = ModifyType.Flat, value = .75f });
        return ability;
    }

    private static PlayerNative Player(EntityStore store, int index)
    {
        var entity = store.CreateEntity();
        var player = new PlayerNative { index = index, getentity = entity };
        entity.AddComponent(player);
        return player;
    }

    private static Entity Owned(EntityStore store, PlayerNative player, float x)
        => store.CreateEntity(new Position(x, 0, 0), new UnitOwner { player = player.getentity },
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });

    private static (Entity caster, Entity target) Enemies(EntityStore store, float casterX, float targetX)
    {
        var a = Player(store, 0);
        var b = Player(store, 1);
        PlayerNative[] players = [a, b];
        PlayerHelper.InitializePlayers(ref players);
        PlayerHelper.SetAlliance(a, b, false);
        return (Owned(store, a, casterX), Owned(store, b, targetX));
    }

    private static Entity GroundItem(EntityStore store)
    {
        var item = store.CreateEntity(new ItemBase { name = "ground" });
        item.AddTag<ItemGroundTag>();
        item.AddComponent(new Position { x = 0, y = 0 });
        var effect = store.CreateEntity(new EffectBase(), new Position { x = 0, y = 0 });
        item.AddComponent(new ItemGroundVisual { model = "ground.mdl", effect = effect });
        item.AddComponent(new ItemGroundPickRange { radius = 160 });
        return item;
    }
}
