using System.Reflection;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Components.Item;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Src.Systems;
using War3Frame.Src.Systems.Time;
using War3Frame.Src.Systems.Unit;
using War3Frame.Systems;
using War3Frame.Systems.Native;
using War3Frame.Systems.Time;
using War3Frame.TemplateInit;

namespace War3Frame.Regression;

/// <summary>旧 backlog 复核后仍成立的运行时缺陷回归。</summary>
internal static class BacklogRuntimeRegression
{
    private const string Group = "correctness";

    /// <summary>注册移动任务、玩家名与特效模型边界回归。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new(Group, "MOVE-pending-task-cancelled-by-cast", PendingTaskCancelledByCastMove));
        tests.Add(new(Group, "MOVE-new-task-clears-old-state", NewTaskClearsOldState));
        tests.Add(new(Group, "PLAYER-set-name-rejects-null", SetNameRejectsNull));
        tests.Add(new(Group, "PLAYER-sync-skips-null-name", SyncSkipsNullName));
        tests.Add(new(Group, "EFFECT-helper-rejects-empty-model", EffectHelperRejectsEmptyModel));
        tests.Add(new(Group, "EFFECT-native-recycles-invalid-model", NativeRecyclesInvalidModel));
        tests.Add(new(Group, "TIMER-empty-owner-removes-only-timer", TimerEmptyOwnerKeepsHost));
        tests.Add(new(Group, "TIMER-deleted-owner-removes-only-timer", TimerDeletedOwnerKeepsHost));
        tests.Add(new(Group, "EFFECT-native-delete-list-cleared", EffectNativeDeleteListCleared));
        tests.Add(new(Group, "UI-frame-helper-no-priority", FrameHelperHasNoPriority));
        tests.Add(new(Group, "TRIGGER-builder-requires-event", TriggerBuilderRequiresEvent));
        tests.Add(new(Group, "PLAYER-init-native-alliance-snapshot", PlayerInitNativeAllianceSnapshot));
        tests.Add(new(Group, "EVENT-listener-before-cleanup-same-tick", EventListenerBeforeCleanup));
        tests.Add(new(Group, "UI-tick-projection-without-input", UiTickProjectionWithoutInput));
        tests.Add(new(Group, "UI-child-native-parent-uses-own-handle", UiChildNativeParent));
        tests.Add(new(Group, "EXEC-async-context-and-async-tick", AsyncContextAndTick));
        tests.Add(new(Group, "SYNC-inbound-queue-dispatch", SyncInboundQueueDispatch));
        tests.Add(new(Group, "EXEC-async-boundary-guards", AsyncBoundaryGuards));
        tests.Add(new(Group, "SYNC-inbound-order-with-ui-request", SyncInboundOrderWithUiRequest));
        tests.Add(new(Group, "TEMPLATE-register-rejects-duplicates", TemplateRegisterRejectsDuplicates));
        tests.Add(new(Group, "MOVE-native-order-override-cancels-ecs-move", NativeMoveOverrideCancelsEcsMove));
        tests.Add(new(Group, "SYNC-ui-handler-exception-isolated", UiSyncHandlerExceptionIsolated));
        tests.Add(new(Group, "EXEC-sync-entry-guards-in-async", SyncEntryGuardsInAsync));
        tests.Add(new(Group, "SYNC-flush-rate-limit-persists", SyncFlushRateLimitPersists));
        tests.Add(new(Group, "UI-input-batch-survives-destroy", UiInputBatchSurvivesDestroy));
        tests.Add(new(Group, "UI-input-batch-survives-throw", UiInputBatchSurvivesThrow));
        tests.Add(new(Group, "UI-resize-marks-all-contexts", UiResizeMarksAllContexts));
        tests.Add(new(Group, "UI-input-event-time-preserved", UiInputEventTimePreserved));
        tests.Add(new(Group, "SYNC-prefix-native-registration-deduped", SyncPrefixNativeRegistrationDeduped));
        tests.Add(new(Group, "UI-visual-properties-deferred", UiVisualPropertiesDeferred));
        tests.Add(new(Group, "UI-key-down-dispatches-local", UiKeyDownDispatchesLocal));
        tests.Add(new(Group, "UI-key-input-filters-remote", UiKeyInputFiltersRemote));
        tests.Add(new(Group, "UI-key-batch-survives-throw", UiKeyBatchSurvivesThrow));
        tests.Add(new(Group, "UI-key-without-root-dropped", UiKeyWithoutRootDropped));
        tests.Add(new(Group, "UI-key-table-matches-xlik", UiKeyTableMatchesXlik));
        tests.Add(new(Group, "UI-key-event-registration-path", UiKeyEventRegistrationPath));
        tests.Add(new(Group, "UI-pointer-event-registration-path", UiPointerEventRegistrationPath));
        tests.Add(new(Group, "UI-key-polling-without-native", UiKeyPollingWithoutNative));
        tests.Add(new(Group, "SYNC-decode-validation", SyncDecodeValidation));
        tests.Add(new(Group, "SYNC-malformed-message-dropped", SyncMalformedMessageDropped));
        tests.Add(new(Group, "NATIVE-zero-handle-creation-paths", NativeZeroHandleCreationPaths));
        tests.Add(new(Group, "SYNC-register-after-trigger-failure", SyncRegisterAfterTriggerFailure));
        tests.Add(new(Group, "TARGET-caster-excluded-unless-self", TargetCasterExcludedUnlessSelf));
        tests.Add(new(Group, "JASS-named-function-name-buffer-persistent", NamedFunctionNameBufferPersistent));
        tests.Add(new(Group, "NATIVE-persistent-string-registration", PersistentStringRegistration));
        tests.Add(new(Group, "HOTKEY-command-binding", HotkeyCommandBinding));
        tests.Add(new(Group, "HOTKEY-customize-and-capture", HotkeyCustomizeAndCapture));
        tests.Add(new(Group, "EVENT-cast-lifecycle", CoreEventCastLifecycle));
        tests.Add(new(Group, "EVENT-chain-depth-guard", CoreEventChainDepthGuard));
        tests.Add(new(Group, "EVENT-cross-domain-chain-depth", CoreEventCrossDomainChainDepth));
        tests.Add(new(Group, "EVENT-chain-depth-expiry-loop", CoreEventChainDepthExpiryLoop));
        tests.Add(new(Group, "EVENT-chain-depth-derived-events", CoreEventChainDepthDerivedEvents));
        tests.Add(new(Group, "EVENT-chain-depth-tick-postprocess", CoreEventChainDepthTickPostProcess));
        tests.Add(new(Group, "EVENT-chain-depth-interrupt-cost", CoreEventChainDepthInterruptCost));
        tests.Add(new(Group, "EVENT-item-buff-ability", CoreEventItemBuffAbility));
        tests.Add(new(Group, "EVENT-unit-lifecycle", CoreEventUnitLifecycle));
    }

    /// <summary>超距施法覆盖待决移动任务时，旧任务必须得到取消终态，新施法状态保留。</summary>
    /// <summary>具名 JASS 函数的函数名必须使用非托管持久缓冲区，避免 .NET GC 后回调失效。</summary>
    private static void NamedFunctionNameBufferPersistent()
    {
        var source = CompilationTest.Read("War3Frame/Library/JassVM/JassVM.cs");
        Check.That(source.Contains("PersistentFunctionNameAddresses")
            && source.Contains("Marshal.StringToCoTaskMemUTF8(name)"),
            "named JASS function name uses persistent unmanaged buffer");
        Check.That(!source.Contains("fixed (byte* namePtr = utf8Bytes)"),
            "named JASS function no longer passes GC-managed name buffer to native CreateFunction");
    }

    /// <summary>会被原生长期保存的注册字符串必须复用持久原生字符串对象。</summary>
    private static void PersistentStringRegistration()
    {
        var first = War3.GetPersistentNativeString("wft-persistent-test");
        var second = War3.GetPersistentNativeString("wft-persistent-test");
        var other = War3.GetPersistentNativeString("wft-persistent-other");
        Check.That(first != 0 && first == second, "same persistent string reuses cached native buffer");
        Check.That(other != 0 && other != first, "different persistent strings use distinct native buffers");

        var source = CompilationTest.Read("War3Frame/Library/Api/DzApi.cs");
        Check.That(source.Contains("GetPersistentNativeString(func)") && source.Contains("GetPersistentNativeString(prefix)"),
            "native event registration strings are passed as persistent native strings");
    }

    /// <summary>快捷键命令：本地单次触发、按住去重、远程过滤、未知命令忽略与非法注册校验。</summary>
    private static void HotkeyCommandBinding()
    {
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        UISyncBridge.Reset();
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        HotkeyHelper.ResetForTests();
        var panel = new UIFrame(0);
        UIInput.Root = panel;
        try
        {
            var received = new List<HotkeyCommandContext>();
            HotkeyHelper.Register(UIKey.A, 101, ctx => received.Add(ctx));
            Check.That(Throws<ArgumentOutOfRangeException>(() => HotkeyHelper.Register(UIKey.B, 0, _ => { })),
                "non-positive commandId is rejected");
            Check.That(Throws<InvalidOperationException>(() => HotkeyHelper.Register(UIKey.B, 101, _ => { })),
                "duplicate commandId is rejected");
            Check.That(Throws<InvalidOperationException>(() => HotkeyHelper.Register(UIKey.A, 102, _ => { })),
                "duplicate default key is rejected");
            Check.That(Throws<ArgumentNullException>(() => HotkeyHelper.Register(UIKey.B, 103, null!)),
                "null handler is rejected");

            var store = new EntityStore();
            var root = new SystemRoot(store);
            root.Add(new UISyncResolveSystem());

            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.A, time: 0.1f));
            UIInput.Pump(0.1f);
            // 无 KeyUp 的重复 KeyDown 不重复发送
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.A, time: 0.2f));
            UIInput.Pump(0.2f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(received.Count == 1 && received[0].CommandId == 101 && received[0].SenderPlayerId == 0,
                "local keydown dispatches one synced command with sender/command context");
            Check.That(store.Query<UISyncRequest>().Count == 0, "command request is consumed");

            // 远程玩家按键被 UIInput 过滤；释放后再次按下可重新触发
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.A, time: 0.3f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 1, key: (int)UIKey.A, time: 0.35f));
            UIInput.Pump(0.35f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(received.Count == 1, "remote player key is ignored");

            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.A, time: 0.4f));
            UIInput.Pump(0.4f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(received.Count == 2 && received[1].CommandId == 101, "keydown after keyup triggers again");

            // 未知命令：忽略并隔离
            UISyncBridge.Send(HotkeyHelper.SyncPrefix,
                SyncHelper.Encode("hotkey", SyncHelper.EncodeInt(0), SyncHelper.EncodeInt(999)));
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(received.Count == 2, "unknown command id is ignored");

            Check.That(HotkeyHelper.Unregister(101), "unregister removes command");
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.A, time: 0.5f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.A, time: 0.6f));
            UIInput.Pump(0.6f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(received.Count == 2, "unregistered command no longer triggers");
        }
        finally
        {
            HotkeyHelper.ResetForTests();
            UISyncBridge.Reset();
            panel.Destroy();
            UIInput.ResetDispatch();
            UIInputQueue.Reset();
            UIHitRegistry.Reset();
            UIRuntime.NativeReady = previousNative;
        }
    }

    /// <summary>快捷键自定义：修饰键组合、改键冲突策略、恢复默认、快照往返与游戏内捕获。</summary>
    private static void HotkeyCustomizeAndCapture()
    {
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        UISyncBridge.Reset();
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        HotkeyHelper.ResetForTests();
        var panel = new UIFrame(0);
        UIInput.Root = panel;
        try
        {
            var received = new List<HotkeyCommandContext>();
            HotkeyHelper.Register(UIKey.A, 201, ctx => received.Add(ctx));
            HotkeyHelper.Register(new HotkeyKey(UIKey.A, HotkeyModifiers.Control), 202, ctx => received.Add(ctx));
            HotkeyHelper.Register(UIKey.B, 203, ctx => received.Add(ctx));

            var store = new EntityStore();
            var root = new SystemRoot(store);
            root.Add(new UISyncResolveSystem());

            // Ctrl+A 与 A 区分
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.Control, time: 0.1f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.A, time: 0.12f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.A, time: 0.14f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.Control, time: 0.16f));
            UIInput.Pump(0.2f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(received.Count == 1 && received[0].CommandId == 202,
                "modifier combo dispatches distinct command");

            // 改键 Reject / Swap
            Check.That(!HotkeyHelper.Rebind(201, new HotkeyKey(UIKey.B), HotkeyConflictPolicy.Reject),
                "reject policy refuses occupied key");
            Check.That(HotkeyHelper.TryGetKey(201, out var key201) && key201 == new HotkeyKey(UIKey.A),
                "reject policy leaves keys unchanged");
            Check.That(HotkeyHelper.Rebind(201, new HotkeyKey(UIKey.B), HotkeyConflictPolicy.Swap),
                "swap policy swaps keys");
            Check.That(HotkeyHelper.TryGetKey(203, out var key203) && key203 == new HotkeyKey(UIKey.A),
                "swapped command receives old key");
            Check.That(HotkeyHelper.Rebind(201, new HotkeyKey(UIKey.E)),
                "rebind to free key succeeds");
            Check.That(HotkeyHelper.TryGetCommand(new HotkeyKey(UIKey.E), out var mappedId) && mappedId == 201,
                "new key maps to command");

            // 快照导出 -> 恢复默认 -> 导入恢复
            var snapshot = HotkeyHelper.ExportKeymap();
            HotkeyHelper.ResetAllKeymaps();
            Check.That(HotkeyHelper.TryGetKey(201, out var resetKey) && resetKey == new HotkeyKey(UIKey.A),
                "reset all restores default key");
            Check.That(HotkeyHelper.ImportKeymap(snapshot) >= 3, "import applies snapshot entries");
            Check.That(HotkeyHelper.TryGetKey(201, out var imported201) && imported201 == new HotkeyKey(UIKey.E),
                "import restores customized key");
            Check.That(HotkeyHelper.ImportKeymap("hky1;999=0:69;") == 0, "unknown command entries are ignored");
            Check.That(Throws<ArgumentException>(() => HotkeyHelper.ImportKeymap("")),
                "empty snapshot is rejected");

            // 捕获：暂停派发，捕获组合键；单独 Esc 取消
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.A, time: 0.3f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.Shift, time: 0.32f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.F, time: 0.34f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.F, time: 0.36f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.Shift, time: 0.38f));
            UIInput.Pump(0.4f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));

            HotkeyKey? captured = null;
            var cancelCount = 0;
            HotkeyHelper.BeginCapture(k => captured = k, () => cancelCount++);
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.Shift, time: 0.5f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.Q, time: 0.52f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.Q, time: 0.54f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.Shift, time: 0.56f));
            UIInput.Pump(0.6f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(captured == new HotkeyKey(UIKey.Q, HotkeyModifiers.Shift),
                "capture records modifier combo and suppresses normal dispatch");
            Check.That(received.Count == 1, "capture key does not send command");

            HotkeyHelper.BeginCapture(_ => { }, () => cancelCount++);
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.Escape, time: 0.7f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.Escape, time: 0.72f));
            UIInput.Pump(0.8f);
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));
            Check.That(cancelCount == 1, "Esc cancels capture and invokes cancel callback");
            Check.That(received.Count == 1, "Esc during capture sends no command");
        }
        finally
        {
            HotkeyHelper.ResetForTests();
            UISyncBridge.Reset();
            panel.Destroy();
            UIInput.ResetDispatch();
            UIInputQueue.Reset();
            UIHitRegistry.Reset();
            UIRuntime.NativeReady = previousNative;
        }
    }

    /// <summary>核心事件：施法 Started/Committed/Finished/Interrupted 与触发器消费/清理。</summary>
    private static void CoreEventCastLifecycle()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = Ability(store, "event-cast", range: 1000f, castPoint: 0.1f);
        var secondAbility = Ability(store, "event-cast-2", range: 1000f, castPoint: 0.1f);
        var root = new SystemRoot(store);
        root.Add(new CastRequestSystem());
        root.Add(new CastingSystem());
        root.Add(new ChannelingSystem());
        root.Add(new TriggerSystem());

        var fired = 0;
        var actionId = TriggerActionRegistry.Register((_, _) => fired++);
        TriggerHelper.Register(store, b => b.OnEvent<CastFinishedEvent>().Then(new TriggerAction { actionId = actionId }));

        // 无效请求：不产生 Started，也不应影响后续合法施法
        unit.AddComponent(new CastRequest { ability = default, targetX = 100f, targetY = 0f });
        root.Update(new UpdateTick(0.01f, 0.01f));
        Check.That(store.Query<CastStartedEvent>().Count == 0, "invalid cast request emits no event");

        unit.AddComponent(new CastRequest { ability = ability, targetX = 100f, targetY = 0f });
        root.Update(new UpdateTick(0.05f, 0.06f));
        root.Update(new UpdateTick(0.05f, 0.11f));

        var started = store.Query<CastStartedEvent>();
        Check.That(started.Count == 1 && store.Query<CastCommittedEvent>().Count == 1
            && store.Query<CastFinishedEvent>().Count == 1 && store.Query<CastInterruptedEvent>().Count == 0,
            "normal cast emits started/committed/finished once");
        var startedEventEntity = started.Entities.First();
        var startedEvent = startedEventEntity.GetComponent<CastStartedEvent>();
        Check.That(startedEvent.caster == unit && startedEvent.ability == ability
            && MathF.Abs(startedEvent.targetX - 100f) < 0.01f,
            "cast started event carries caster/ability/target");
        var startedMarker = startedEventEntity.GetComponent<TriggerEventMarker>();
        Check.That(startedMarker.eventTypeId == EventTypeRegistry.Get<CastStartedEvent>()
            && startedMarker.source == unit && startedMarker.target == unit
            && fired == 1, "cast event is registered with marker and consumed by TriggerSpec");
        var committedEvent = store.Query<CastCommittedEvent>().Entities.First().GetComponent<CastCommittedEvent>();
        var finishedEvent = store.Query<CastFinishedEvent>().Entities.First().GetComponent<CastFinishedEvent>();
        Check.That(committedEvent.caster == unit && committedEvent.ability == ability
            && finishedEvent.caster == unit && finishedEvent.ability == ability,
            "cast committed/finished events carry caster/ability");

        // 打断：Started 再产生一次，Interrupted 产生一次，Finished 不增加
        unit.AddComponent(new CastRequest { ability = ability, targetX = 100f, targetY = 0f });
        root.Update(new UpdateTick(0.01f, 0.11f));
        unit.AddTag<CastInterruptedTag>();
        root.Update(new UpdateTick(0.05f, 0.16f));
        Check.That(store.Query<CastStartedEvent>().Count == 2
            && store.Query<CastInterruptedEvent>().Count == 1
            && store.Query<CastFinishedEvent>().Count == 1,
            "interrupted cast emits interrupted without finished");

        // 替换：另一技能的新请求先中断旧施法再启动新施法
        unit.AddComponent(new CastRequest { ability = ability, targetX = 100f, targetY = 0f });
        root.Update(new UpdateTick(0.01f, 0.17f));
        unit.AddComponent(new CastRequest { ability = secondAbility, targetX = 100f, targetY = 0f });
        root.Update(new UpdateTick(0.01f, 0.18f));
        Check.That(store.Query<CastStartedEvent>().Count == 4
            && store.Query<CastInterruptedEvent>().Count == 2
            && store.Query<CastFinishedEvent>().Count == 1,
            "replacement interrupts old cast and starts new cast once");

        var cleanup = new SystemRoot(store);
        cleanup.Add(new EventCleanupSystem());
        cleanup.Update(new UpdateTick(0.01f, 0.19f));
        Check.That(store.Query<CastStartedEvent>().Count == 0
            && store.Query<CastInterruptedEvent>().Count == 0,
            "core events are cleaned up by EventCleanupSystem");
    }

    /// <summary>核心事件：触发链深写入 CastRequest/CastState 并受 TriggerChainRules.MaxDepth 限制。</summary>
    private static void CoreEventChainDepthGuard()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = Ability(store, "event-chain", range: 1000f, castPoint: 0f);
        var root = new SystemRoot(store);
        root.Add(new CastRequestSystem());
        root.Add(new CastingSystem());
        root.Add(new TriggerSystem());
        TriggerHelper.Register(store, b => b.OnEvent<CastFinishedEvent>().Then(TriggerActions.Cast(ability)));

        unit.AddComponent(new CastRequest { ability = ability, targetX = 100f, targetY = 0f });
        for (var i = 0; i < TriggerChainRules.MaxDepth + 10; i++)
            root.Update(new UpdateTick(0.01f, 0.01f * (i + 1)));

        var finished = store.Query<CastFinishedEvent>();
        var maxDepth = -1;
        foreach (var entity in finished.Entities)
            maxDepth = Math.Max(maxDepth, entity.GetComponent<TriggerEventMarker>().chainDepth);
        Check.That(finished.Count == TriggerChainRules.MaxDepth + 2,
            $"cast chain stops at MaxDepth boundary (count={finished.Count})");
        Check.That(maxDepth == TriggerChainRules.MaxDepth + 1,
            $"cast chain increments depth before guard (maxDepth={maxDepth})");
    }

    /// <summary>核心事件：跨域链深 Cast → Effect → Buff Replace → BuffRemoved → Trigger 必须受限。</summary>
    private static void CoreEventCrossDomainChainDepth()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = store.CreateEntity();
        AbilitySpecBuilder.Create("event-chain-cross")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(0f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .OnEffect(e => e.Buff(
                "event-chain-buff",
                AbilityValue.Constant(5f),
                AttributeHelper.Health,
                ModifyType.Flat,
                AbilityValue.Constant(1f),
                BuffRefreshBehavior.Replace))
            .BuildTo(ability, 1);

        // 预先建立可被 Replace 的同名 Buff
        BuffHelper.ApplyBuff(store, unit, unit, new BuffSpec(
            buffId: "event-chain-buff", icon: null, attrTypeId: AttributeHelper.Health,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.Replace, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.None, tickValue: 0f, kind: BuffKind.Attribute));

        var root = new SystemRoot(store);
        root.Add(new CastRequestSystem());
        root.Add(new CastingSystem());
        root.Add(new BuffEffectSystem());
        root.Add(new BuffApplyResolveSystem());
        root.Add(new TriggerSystem());
        TriggerHelper.Register(store,
            b => b.OnEvent<BuffRemovedEvent>().Then(TriggerActions.Cast(ability, unit)));

        unit.AddComponent(new CastRequest { ability = ability, targetUnit = unit, targetX = 0f, targetY = 0f });
        for (var i = 0; i < TriggerChainRules.MaxDepth + 10; i++)
            root.Update(new UpdateTick(0.01f, 0.01f * (i + 1)));

        var removed = store.Query<BuffRemovedEvent>();
        var maxDepth = -1;
        foreach (var entity in removed.Entities)
            maxDepth = Math.Max(maxDepth, entity.GetComponent<TriggerEventMarker>().chainDepth);
        Check.That(removed.Count == TriggerChainRules.MaxDepth + 2,
            $"cross-domain cast/buff chain stops (count={removed.Count})");
        Check.That(maxDepth == TriggerChainRules.MaxDepth + 1,
            $"cross-domain chain depth increments through effect/buff (maxDepth={maxDepth})");
    }

    /// <summary>核心事件：Buff 自然到期链路保持链深并在 MaxDepth 截止。</summary>
    private static void CoreEventChainDepthExpiryLoop()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = store.CreateEntity();
        AbilitySpecBuilder.Create("event-chain-expiry")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(0f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .OnEffect(e => e.Buff(
                "event-chain-expiry-buff",
                AbilityValue.Constant(0.2f),
                AttributeHelper.Health,
                ModifyType.Flat,
                AbilityValue.Constant(1f),
                BuffRefreshBehavior.RefreshDuration))
            .BuildTo(ability, 1);

        var root = new SystemRoot(store);
        root.Add(new CastRequestSystem());
        root.Add(new CastingSystem());
        root.Add(new BuffEffectSystem());
        root.Add(new BuffApplyResolveSystem());
        root.Add(new DurationSystem());
        root.Add(new BuffDurationSystem());
        root.Add(new BuffExpireSystem());
        root.Add(new TriggerSystem());
        TriggerHelper.Register(store,
            b => b.OnEvent<BuffRemovedEvent>().Then(TriggerActions.Cast(ability, unit)));

        unit.AddComponent(new CastRequest { ability = ability, targetUnit = unit, targetX = 0f, targetY = 0f });
        for (var i = 0; i < (TriggerChainRules.MaxDepth + 2) * 10; i++)
            root.Update(new UpdateTick(0.05f, 0.05f * (i + 1)));

        var removed = store.Query<BuffRemovedEvent>();
        var maxDepth = -1;
        foreach (var entity in removed.Entities)
            maxDepth = Math.Max(maxDepth, entity.GetComponent<TriggerEventMarker>().chainDepth);
        Check.That(removed.Count == TriggerChainRules.MaxDepth + 2
            && removed.Entities.All(e => e.GetComponent<BuffRemovedEvent>().reason == BuffRemoveReason.Expired),
            $"buff expiry chain stops at MaxDepth boundary (count={removed.Count})");
        Check.That(maxDepth == TriggerChainRules.MaxDepth + 1,
            $"buff expiry carries incremented chain depth (maxDepth={maxDepth})");
    }

    /// <summary>核心事件：弹道过期、地面区域周期伤害与致死事件继承触发链深并受 MaxDepth 限制。</summary>
    private static void CoreEventChainDepthDerivedEvents()
    {
        // 弹道过期事件继承弹道实体链深
        var projectileStore = new EntityStore();
        var projectileCaster = Caster(projectileStore);
        var projectile = projectileStore.CreateEntity(
            new EffectSource { caster = projectileCaster },
            new EffectTargetInfo { targetX = 1000f, targetY = 0f },
            new Position(0f, 0f, 0f),
            new ProjectileData
            {
                trajectoryType = ProjectileTrajectoryType.Linear,
                speed = 100f,
                maxDistance = 150f,
                arrivalThreshold = 30f
            },
            new ProjectileRuntimeState { phase = ProjectileLifecyclePhase.PendingStart },
            new TriggerChain { depth = TriggerChainRules.MaxDepth + 1 });
        projectile.AddTag<EffectPendingTag>();
        var expiryFired = 0;
        var expiryAction = TriggerActionRegistry.Register((_, _) => expiryFired++);
        TriggerHelper.Register(projectileStore, b => b.OnEvent<ProjectileExpiredEvent>()
            .Then(new TriggerAction { actionId = expiryAction }));
        var projectileRoot = new SystemRoot(projectileStore);
        projectileRoot.Add(new ProjectileSystem());
        projectileRoot.Add(new ProjectileLifecycleApplySystem());
        projectileRoot.Add(new TriggerSystem());
        projectileRoot.Update(new UpdateTick(1f, 1f));
        projectileRoot.Update(new UpdateTick(1f, 2f));
        var expiredEvents = projectileStore.Query<ProjectileExpiredEvent>();
        Check.That(expiredEvents.Count == 1
            && expiredEvents.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "projectile expiry inherits projectile chain depth");
        Check.That(expiryFired == 0, "projectile expiry above MaxDepth does not fire trigger rules");

        // 地面区域周期伤害：效果 -> 区域 -> DamageRequest -> DamageEvent 全程继承链深
        var areaStore = new EntityStore();
        var areaCaster = Caster(areaStore);
        var areaTarget = areaStore.CreateEntity(
            new Position(1000f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(areaTarget, AttributeHelper.Health, 100f);
        var areaEffect = areaStore.CreateEntity(
            new GroundAreaCreateData
            {
                radius = 200f,
                duration = 5f,
                periodicDamage = new GroundAreaPeriodicDamageData
                {
                    enabled = true,
                    fallbackDamage = 5f,
                    tickInterval = 0.05f,
                    damageType = DamageType.Physical,
                    damageSrc = DamageSrc.Skill,
                    filter = TargetFilter.None
                }
            },
            new EffectSource { caster = areaCaster },
            new EffectTargetInfo { targetX = 1000f, targetY = 0f },
            new TriggerChain { depth = TriggerChainRules.MaxDepth + 1 });
        areaEffect.AddTag<EffectPendingTag>();
        var damageFired = 0;
        var damageAction = TriggerActionRegistry.Register((_, _) => damageFired++);
        TriggerHelper.Register(areaStore, b => b.OnEvent<DamageEvent>()
            .Then(new TriggerAction { actionId = damageAction }));
        var areaRoot = new SystemRoot(areaStore);
        areaRoot.Add(new SpatialGridSystem());
        areaRoot.Add(new GroundAreaCreateSystem());
        areaRoot.Add(new GroundAreaPeriodicDamageSystem());
        areaRoot.Add(new DamageResolveSystem());
        areaRoot.Add(new TriggerSystem());
        areaRoot.Update(new UpdateTick(0.05f, 0.05f));
        var damageEvents = areaStore.Query<DamageEvent>();
        Check.That(damageEvents.Count >= 1 && damageEvents.Entities.All(e =>
                e.GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1),
            $"ground area periodic damage inherits area chain depth (events={damageEvents.Count})");
        Check.That(damageFired == 0, "ground area periodic damage above MaxDepth does not fire trigger rules");

        // 地面区域反应：原区域深度 0，由深度 17 的请求触发替换；
        // 旧光环成员移除/离场事件、替换后的区域与后续周期伤害都必须继承请求链深。
        var reactionStore = new EntityStore();
        var reactionCaster = Caster(reactionStore);
        var reactionTarget = reactionStore.CreateEntity(
            new Position(1000f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(reactionTarget, AttributeHelper.Health, 100f);
        var reactionArea = reactionStore.CreateEntity(
            new GroundAreaData { tags = GroundAreaTag.Oil, radius = 200f },
            new GroundAreaSource { caster = reactionCaster },
            Duration.Create(5f),
            new Position(1000f, 0f, 0f),
            new AuraAnchor { owner = reactionCaster, followOwner = false },
            new AuraShape { radius = 200f },
            new AuraFilter { filter = TargetFilter.Alive },
            new AuraPayload
            {
                caster = reactionCaster,
                buffId = "event-reaction-aura",
                attrTypeId = AttributeHelper.Health,
                modifyType = ModifyType.Flat,
                value = EffectValueSpec.Constant(3f),
                duration = EffectValueSpec.Constant(0f)
            },
            new AuraPolicy { updateInterval = 0.05f, emitMembershipEvents = true },
            new GroundAreaReactionData
            {
                enabled = true,
                triggerTag = GroundAreaTag.Fire,
                resultTags = GroundAreaTag.Burning,
                resultDuration = EffectValueSpec.Constant(2f),
                fallbackDuration = 2f,
                resultPeriodicDamage = new GroundAreaPeriodicDamageData
                {
                    enabled = true,
                    fallbackDamage = 5f,
                    tickInterval = 0.05f,
                    damageType = DamageType.Physical,
                    damageSrc = DamageSrc.Skill,
                    filter = TargetFilter.Alive
                }
            });
        var reactionFired = 0;
        var reactionAction = TriggerActionRegistry.Register((_, _) => reactionFired++);
        TriggerHelper.Register(reactionStore, b => b.OnEvent<DamageEvent>()
            .Then(new TriggerAction { actionId = reactionAction }));
        var reactionRoot = new SystemRoot(reactionStore);
        reactionRoot.Add(new SpatialGridSystem());
        reactionRoot.Add(new GroundAreaReactionSystem());
        reactionRoot.Add(new GroundAreaPeriodicDamageSystem());
        reactionRoot.Add(new DamageResolveSystem());
        reactionRoot.Add(new TriggerSystem());
        // 先建立空间索引与旧区域光环成员，确认旧 Buff 初始无触发链深
        reactionRoot.Update(new UpdateTick(0.05f, 0.05f));
        AuraBinder.Update(reactionArea);
        var auraBuff = BuffHelper.FindBuffByIdOnUnit(reactionTarget, "event-reaction-aura");
        Check.That(!auraBuff.IsNull && !auraBuff.HasComponent<TriggerChain>(),
            "fixture reaction area aura buff starts without chain depth");

        reactionStore.CreateEntity(new GroundAreaReactionRequest
        {
            source = reactionCaster,
            groundArea = reactionArea,
            incomingTag = GroundAreaTag.Fire
        }, new TriggerChain { depth = TriggerChainRules.MaxDepth + 1 });
        reactionRoot.Update(new UpdateTick(0.05f, 0.10f));

        var reactionAreas = reactionStore.Query<GroundAreaData>();
        var burning = default(Entity);
        reactionAreas.ForEachEntity((ref GroundAreaData _, Entity entity) => burning = entity);
        Check.That(reactionAreas.Count == 1
            && burning.TryGetComponent<GroundAreaData>(out var burningData)
            && burningData.tags == GroundAreaTag.Burning
            && burning.TryGetComponent<TriggerChain>(out var reactionChain)
            && reactionChain.depth == TriggerChainRules.MaxDepth + 1,
            "ground area reaction replaces old area and inherits request chain depth");
        var reactionRemoved = reactionStore.Query<BuffRemovedEvent>();
        Check.That(reactionRemoved.Entities.Any(e => e.GetComponent<BuffRemovedEvent>() is
                { reason: BuffRemoveReason.Removed, buffId: "event-reaction-aura" }
            && e.GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1),
            "reaction release emits buff removed event with request chain depth");
        var reactionExited = reactionStore.Query<AuraExitedEvent>();
        Check.That(reactionExited.Count == 1
            && reactionExited.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "reaction release emits aura exited event with request chain depth");
        var reactionDamages = reactionStore.Query<DamageEvent>();
        Check.That(reactionDamages.Count >= 1 && reactionDamages.Entities.All(e =>
                e.GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1),
            $"reaction replacement area periodic damage inherits chain depth (events={reactionDamages.Count})");
        Check.That(reactionFired == 0, "reaction replacement damage above MaxDepth does not fire trigger rules");

        // 反应释放保留的限时旧光环 Buff：后续自然到期也必须继承请求链深
        var delayedStore = new EntityStore();
        var delayedCaster = Caster(delayedStore);
        var delayedTarget = delayedStore.CreateEntity(
            new Position(1000f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var delayedArea = delayedStore.CreateEntity(
            new GroundAreaData { tags = GroundAreaTag.Oil, radius = 200f },
            new GroundAreaSource { caster = delayedCaster },
            Duration.Create(5f),
            new Position(1000f, 0f, 0f),
            new AuraAnchor { owner = delayedCaster, followOwner = false },
            new AuraShape { radius = 200f },
            new AuraFilter { filter = TargetFilter.Alive },
            new AuraPayload
            {
                caster = delayedCaster,
                buffId = "event-reaction-delayed-aura",
                attrTypeId = AttributeHelper.Health,
                modifyType = ModifyType.Flat,
                value = EffectValueSpec.Constant(2f),
                duration = EffectValueSpec.Constant(0.1f)
            },
            new AuraPolicy { updateInterval = 0.05f, emitMembershipEvents = true },
            new GroundAreaReactionData
            {
                enabled = true,
                triggerTag = GroundAreaTag.Fire,
                resultTags = GroundAreaTag.Burning,
                resultDuration = EffectValueSpec.Constant(2f),
                fallbackDuration = 2f
            });
        var delayedRoot = new SystemRoot(delayedStore);
        delayedRoot.Add(new SpatialGridSystem());
        delayedRoot.Add(new DurationSystem());
        delayedRoot.Add(new BuffDurationSystem());
        delayedRoot.Add(new BuffExpireSystem());
        delayedRoot.Add(new GroundAreaReactionSystem());
        delayedRoot.Update(new UpdateTick(0.01f, 0.01f));
        AuraBinder.Update(delayedArea);
        var delayedBuff = BuffHelper.FindBuffByIdOnUnit(delayedTarget, "event-reaction-delayed-aura");
        Check.That(!delayedBuff.IsNull && !delayedBuff.HasComponent<TriggerChain>(),
            "delayed reaction aura buff starts without chain depth");
        delayedStore.CreateEntity(new GroundAreaReactionRequest
        {
            source = delayedCaster,
            groundArea = delayedArea,
            incomingTag = GroundAreaTag.Fire
        }, new TriggerChain { depth = TriggerChainRules.MaxDepth + 1 });
        delayedRoot.Update(new UpdateTick(0.05f, 0.06f));
        Check.That(!delayedBuff.IsNull
            && delayedBuff.TryGetComponent<TriggerChain>(out var delayedChain)
            && delayedChain.depth == TriggerChainRules.MaxDepth + 1,
            "reaction release stamps chain depth onto retained timed aura buff");
        for (var i = 0; i < 4; i++)
            delayedRoot.Update(new UpdateTick(0.05f, 0.11f + i * 0.05f));
        Check.That(delayedStore.Query<BuffRemovedEvent>().Entities.Any(e =>
                e.GetComponent<BuffRemovedEvent>() is
                    { reason: BuffRemoveReason.Expired, buffId: "event-reaction-delayed-aura" }
                && e.GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1),
            "delayed reaction aura expiry inherits request chain depth");

        // 致死伤害：DamageRequest 链深透传到 UnitDiedEvent 与 OnDeath 被动门禁
        var deathStore = new EntityStore();
        var killer = Caster(deathStore);
        var victim = deathStore.CreateEntity(
            new Position(0f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(victim, AttributeHelper.Health, 5f);
        var deathAbility = deathStore.CreateEntity();
        AbilitySpecBuilder.Create("event-chain-death")
            .OnDeath(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(deathAbility, 1);
        deathAbility.AddComponent(new AbilityOwner(victim));
        deathStore.CreateEntity(new DamageRequest
        {
            source = killer,
            target = victim,
            damage = new DamageBase
            {
                damage = 1000f,
                damageType = DamageType.Physical,
                damageSrc = DamageSrc.Skill,
                source = killer,
                target = victim
            }
        }, new TriggerChain { depth = TriggerChainRules.MaxDepth + 1 });
        var deathRoot = new SystemRoot(deathStore);
        deathRoot.Add(new DamageResolveSystem());
        deathRoot.Add(new AbilityPassiveDeathSystem());
        deathRoot.Update(new UpdateTick(0.05f, 0.05f));
        var died = deathStore.Query<UnitDiedEvent>();
        Check.That(died.Count == 1
            && died.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "lethal damage carries request chain depth into UnitDiedEvent");
        Check.That(deathStore.Query<HealEffectData>().Count == 0,
            "lethal damage above MaxDepth does not trigger OnDeath passive");
    }

    /// <summary>核心事件：DoT 周期伤害与吸血/反射派生请求继承链深并受 MaxDepth 限制。</summary>
    private static void CoreEventChainDepthTickPostProcess()
    {
        // DoT：Buff 实体的链深透传到周期 DamageRequest 与 DamageEvent
        var dotStore = new EntityStore();
        var dotSource = Caster(dotStore);
        var dotTarget = dotStore.CreateEntity(
            new Position(10f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        AttributeHelper.GetOrCreateAttr(dotTarget, AttributeHelper.Health, 100f);
        BuffHelper.ApplyBuff(dotStore, dotTarget, dotSource, new BuffSpec(
            buffId: "event-dot-depth", icon: null, attrTypeId: AttributeHelper.Health,
            modifyType: ModifyType.Flat, value: 0f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0.05f,
            tickActionId: "DealDamage", tags: BuffTag.Debuff, tickValue: 1f, kind: BuffKind.Tick),
            TriggerChainRules.MaxDepth + 1);
        var dotFired = 0;
        var dotAction = TriggerActionRegistry.Register((_, _) => dotFired++);
        TriggerHelper.Register(dotStore, b => b.OnEvent<DamageEvent>()
            .Then(new TriggerAction { actionId = dotAction }));
        var dotRoot = new SystemRoot(dotStore);
        dotRoot.Add(new DurationSystem());
        dotRoot.Add(new BuffTickSystem());
        dotRoot.Add(new DamageResolveSystem());
        dotRoot.Add(new TriggerSystem());
        dotRoot.Update(new UpdateTick(0.05f, 0.05f));
        var dotDamage = dotStore.Query<DamageEvent>();
        Check.That(dotDamage.Count == 1
            && dotDamage.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "dot tick damage inherits buff chain depth");
        Check.That(dotFired == 0, "dot tick damage above MaxDepth does not fire trigger rules");

        // 被动边界：事件深度 16 仍展开深度 17 效果；深度 17 不再展开
        var passiveStore = new EntityStore();
        var passiveTarget = Caster(passiveStore);
        var passiveSource = Caster(passiveStore, x: 10f);
        AttributeHelper.GetOrCreateAttr(passiveTarget, AttributeHelper.Health, 100f);
        var passiveAbility = passiveStore.CreateEntity();
        AbilitySpecBuilder.Create("event-passive-boundary")
            .OnOwnerDamaged(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(passiveAbility, 1);
        passiveAbility.AddComponent(new AbilityOwner(passiveTarget));
        var passiveRoot = new SystemRoot(passiveStore);
        passiveRoot.Add(new AbilityPassiveTriggerSystem());
        passiveStore.CreateEntity(new DamageEvent { source = passiveSource, target = passiveTarget },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = passiveSource,
                target = passiveTarget,
                chainDepth = TriggerChainRules.MaxDepth
            });
        passiveRoot.Update(new UpdateTick(0.05f, 0.05f));
        var passiveEffects = passiveStore.Query<HealEffectData>();
        Check.That(passiveEffects.Count == 1
            && passiveEffects.Entities.First().GetComponent<TriggerChain>().depth == TriggerChainRules.MaxDepth + 1,
            "passive at MaxDepth event still creates MaxDepth+1 effect");
        var consumedEvents = new List<Entity>();
        passiveStore.Query<DamageEvent>().ForEachEntity((ref DamageEvent _, Entity entity) => consumedEvents.Add(entity));
        foreach (var entity in consumedEvents) entity.DeleteEntity();
        passiveStore.CreateEntity(new DamageEvent { source = passiveSource, target = passiveTarget },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = passiveSource,
                target = passiveTarget,
                chainDepth = TriggerChainRules.MaxDepth + 1
            });
        passiveRoot.Update(new UpdateTick(0.05f, 0.10f));
        Check.That(passiveStore.Query<HealEffectData>().Count == 1,
            "passive above MaxDepth event does not create effect");

        // 吸血/反射：派生 HealRequest、DamageRequest 与反射致死事件继承链深
        var postStore = new EntityStore();
        var attacker = Caster(postStore);
        var defender = Caster(postStore, x: 10f);
        AttributeHelper.GetOrCreateAttr(attacker, AttributeHelper.Health, 50f);
        AttributeHelper.GetOrCreateAttr(attacker, AttributeHelper.Lifesteal, 0.5f);
        AttributeHelper.GetOrCreateAttr(defender, AttributeHelper.Health, 1000f);
        AttributeHelper.GetOrCreateAttr(defender, AttributeHelper.DamageReflect, 1f);
        postStore.CreateEntity(new DamageRequest
        {
            source = attacker,
            target = defender,
            damage = new DamageBase
            {
                damage = 100f,
                damageType = DamageType.Physical,
                damageSrc = DamageSrc.Skill,
                source = attacker,
                target = defender
            }
        }, new TriggerChain { depth = TriggerChainRules.MaxDepth + 1 });
        var postRoot = new SystemRoot(postStore);
        postRoot.Add(new DamageResolveSystem());
        postRoot.Update(new UpdateTick(0.05f, 0.05f));
        var healRequests = postStore.Query<HealRequest>();
        var reflectRequests = postStore.Query<DamageRequest>();
        Check.That(healRequests.Count == 1
            && healRequests.Entities.First().GetComponent<TriggerChain>().depth == TriggerChainRules.MaxDepth + 1,
            "lifesteal heal request inherits damage chain depth");
        Check.That(reflectRequests.Count == 1
            && reflectRequests.Entities.First().GetComponent<TriggerChain>().depth == TriggerChainRules.MaxDepth + 1,
            "reflect damage request inherits damage chain depth");
        postRoot.Update(new UpdateTick(0.05f, 0.10f));
        var reflectDeaths = postStore.Query<UnitDiedEvent>();
        Check.That(reflectDeaths.Count == 1
            && reflectDeaths.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "reflected lethal damage carries chain depth into UnitDiedEvent");
    }

    /// <summary>核心事件：触发打断/替换施法与生命消耗致死的链深继承。</summary>
    private static void CoreEventChainDepthInterruptCost()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = store.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-depth")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .OnInterrupted(e => e.Damage(AbilityValue.Constant(1f)))
            .BuildTo(ability, 1);
        var secondAbility = store.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-depth-second")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(secondAbility, 1);

        var interruptedFired = 0;
        var listenerAction = TriggerActionRegistry.Register((_, _) => interruptedFired++);
        TriggerHelper.Register(store, b => b.OnEvent<CastInterruptedEvent>()
            .Then(new TriggerAction { actionId = listenerAction }));
        TriggerHelper.Register(store, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.InterruptCast()));
        var root = new SystemRoot(store);
        root.Add(new CastRequestSystem());
        root.Add(new CastingSystem());
        root.Add(new TriggerSystem());

        unit.AddComponent(new CastRequest { ability = ability, targetUnit = unit, targetX = 0f, targetY = 0f });
        root.Update(new UpdateTick(0.05f, 0.05f));
        Check.That(unit.TryGetComponent<CastState>(out var interruptedCast) && interruptedCast.chainDepth == 0,
            "fixture starts depth-0 cast before trigger interrupt");
        // 深度 16 的事件执行 InterruptCast，打断深度 0 的前摇
        store.CreateEntity(new DamageEvent { source = unit, target = unit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = unit,
                target = unit,
                chainDepth = TriggerChainRules.MaxDepth
            });
        root.Update(new UpdateTick(0.05f, 0.10f));
        root.Update(new UpdateTick(0.05f, 0.15f));
        var interrupted = store.Query<CastInterruptedEvent>();
        Check.That(interrupted.Count == 1
            && interrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "trigger interrupt inherits next chain depth");
        var interruptedEffects = store.Query<DamageEffectData>();
        Check.That(interruptedEffects.Count == 1
            && interruptedEffects.Entities.First().GetComponent<TriggerChain>().depth == TriggerChainRules.MaxDepth + 1,
            "trigger interrupt on-interrupted effect inherits chain depth");
        Check.That(interruptedFired == 0,
            "interrupt listener above MaxDepth does not fire");

        // 新施法请求以深度 17 替换深度 0 施法：旧施法打断事件同样继承新请求链深
        unit.AddComponent(new CastRequest { ability = ability, targetUnit = unit, targetX = 0f, targetY = 0f });
        root.Update(new UpdateTick(0.05f, 0.20f));
        unit.AddComponent(new CastRequest
        {
            ability = secondAbility,
            targetUnit = unit,
            targetX = 0f,
            targetY = 0f,
            chainDepth = TriggerChainRules.MaxDepth + 1
        });
        root.Update(new UpdateTick(0.05f, 0.25f));
        interrupted = store.Query<CastInterruptedEvent>();
        Check.That(interrupted.Count == 2 && interrupted.Entities.All(e =>
                e.GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1),
            "cast replacement inherits new request chain depth into interrupted event");
        Check.That(interruptedFired == 0,
            "replacement interrupt listener above MaxDepth does not fire");

        // 生命消耗耗尽施法者生命：UnitDiedEvent 继承施法链深，OnDeath 被动不展开
        var costStore = new EntityStore();
        var costCaster = Caster(costStore);
        AttributeHelper.GetOrCreateAttr(costCaster, AttributeHelper.Health, 10f);
        var costAbility = costStore.CreateEntity();
        AbilitySpecBuilder.Create("event-cost-depth")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(0f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(costAbility, 1);
        costAbility.AddComponent(new HealthCost { value = 10f });
        var deathAbility = costStore.CreateEntity();
        AbilitySpecBuilder.Create("event-cost-death")
            .OnDeath(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(deathAbility, 1);
        deathAbility.AddComponent(new AbilityOwner(costCaster));
        var costRoot = new SystemRoot(costStore);
        costRoot.Add(new CastRequestSystem());
        costRoot.Add(new CastingSystem());
        costRoot.Add(new AbilityPassiveDeathSystem());
        costCaster.AddComponent(new CastRequest
        {
            ability = costAbility,
            targetUnit = costCaster,
            targetX = 0f,
            targetY = 0f,
            chainDepth = TriggerChainRules.MaxDepth + 1
        });
        costRoot.Update(new UpdateTick(0.05f, 0.05f));
        var costDied = costStore.Query<UnitDiedEvent>();
        Check.That(costDied.Count == 1
            && costDied.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "health cost lethal death inherits cast chain depth");
        Check.That(costStore.Query<HealEffectData>().Count == 0,
            "health cost lethal death above MaxDepth does not trigger OnDeath passive");
        Check.That(!costCaster.HasComponent<PendingCastInterrupt>(),
            "normal cast finish clears pending interrupt depth left by lethal cost");

        // 眩晕 Buff 打断前摇：继承眩晕 Buff 链深
        var stunStore = new EntityStore();
        var stunUnit = Caster(stunStore);
        var stunAbility = stunStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-stun")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .OnInterrupted(e => e.Damage(AbilityValue.Constant(1f)))
            .BuildTo(stunAbility, 1);
        var stunRoot = new SystemRoot(stunStore);
        stunRoot.Add(new AttrCalculationSystem());
        stunRoot.Add(new CastRequestSystem());
        stunRoot.Add(new CastingSystem());
        stunUnit.AddComponent(new CastRequest { ability = stunAbility, targetUnit = stunUnit, targetX = 0f, targetY = 0f });
        stunRoot.Update(new UpdateTick(0.05f, 0.05f));
        BuffHelper.ApplyBuff(stunStore, stunUnit, stunUnit, new BuffSpec(
            buffId: "event-stun-depth", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        stunRoot.Update(new UpdateTick(0.05f, 0.10f));
        var stunInterrupted = stunStore.Query<CastInterruptedEvent>();
        Check.That(stunInterrupted.Count == 1
            && stunInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1
            && stunStore.Query<DamageEffectData>().Entities.First().GetComponent<TriggerChain>().depth == TriggerChainRules.MaxDepth + 1,
            "control stun interruption inherits stun buff chain depth");

        // Kill 击杀施法目标导致目标丢失：继承目标死亡链深
        var targetKillStore = new EntityStore();
        var targetKiller = Caster(targetKillStore);
        var targetVictim = targetKillStore.CreateEntity(
            new Position(10f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var targetCastAbility = targetKillStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-target-death")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(targetCastAbility, 1);
        var targetRoot = new SystemRoot(targetKillStore);
        targetRoot.Add(new CastRequestSystem());
        targetRoot.Add(new CastingSystem());
        targetRoot.Add(new TriggerSystem());
        TriggerHelper.Register(targetKillStore, b => b.OnEvent<DamageEvent>().Then(TriggerActions.Kill()));
        targetKiller.AddComponent(new CastRequest
        {
            ability = targetCastAbility,
            targetUnit = targetVictim,
            targetX = 10f,
            targetY = 0f
        });
        targetRoot.Update(new UpdateTick(0.05f, 0.05f));
        targetKillStore.CreateEntity(new DamageEvent { source = targetKiller, target = targetVictim },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = targetKiller,
                target = targetVictim,
                chainDepth = TriggerChainRules.MaxDepth
            });
        targetRoot.Update(new UpdateTick(0.05f, 0.10f));
        for (var i = 0; i < 25; i++)
            targetRoot.Update(new UpdateTick(0.05f, 0.15f + i * 0.05f));
        var targetInterrupted = targetKillStore.Query<CastInterruptedEvent>();
        Check.That(targetInterrupted.Count == 1
            && targetInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "target death interruption inherits target death chain depth");

        // 物品消耗销毁：卸下事件继承消耗扣除链深
        var itemStore = new EntityStore();
        var itemUnit = itemStore.CreateEntity(new ItemSlotContainer { maxSlots = 1, currentCount = 1 });
        var potion = itemStore.CreateEntity(new ItemBase
        {
            templateName = "event-potion",
            name = "event-potion",
            stackCount = 1,
            maxStack = 1
        });
        potion.AddComponent(new ItemOwner(itemUnit));
        potion.AddComponent(new ItemSlotIndex { index = 0 });
        potion.AddTag<ItemInventoryTag>();
        var itemCostAbility = itemStore.CreateEntity(new ItemCost { templateName = "event-potion", count = 1 });
        var itemRoot = new SystemRoot(itemStore);
        itemRoot.Add(new ItemDestroyRequestSystem());
        AbilityCostHelper.ApplyCost(itemUnit, itemCostAbility, TriggerChainRules.MaxDepth + 1);
        itemRoot.Update(new UpdateTick(0f, 0f));
        var itemUnequipped = itemStore.Query<ItemUnequippedEvent>();
        Check.That(itemUnequipped.Count == 1
            && itemUnequipped.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "item cost destroy inherits cast chain depth into unequipped event");

        // OnUnequip 被动继承链深并受 MaxDepth 门禁
        var equipStore = new EntityStore();
        var equipUnit = equipStore.CreateEntity(new ItemSlotContainer { maxSlots = 1, currentCount = 1 });
        var equipAbility = equipStore.CreateEntity();
        AbilitySpecBuilder.Create("event-unequip-passive")
            .OnUnequip(e => e.Heal(EffectValueSpec.Constant(1f)))
            .BuildTo(equipAbility, 1);
        equipAbility.AddComponent(new AbilityOwner(equipUnit));
        var normalItem = equipStore.CreateEntity(new ItemBase
        {
            templateName = "event-normal-item",
            name = "event-normal-item",
            stackCount = 1,
            maxStack = 1
        });
        normalItem.AddComponent(new ItemOwner(equipUnit));
        normalItem.AddComponent(new ItemSlotIndex { index = 0 });
        normalItem.AddTag<ItemInventoryTag>();
        var normalRoot = new SystemRoot(equipStore);
        normalRoot.Add(new ItemDestroyRequestSystem());
        ItemHelper.RequestDestroy(normalItem);
        normalRoot.Update(new UpdateTick(0f, 0f));
        Check.That(equipStore.Query<HealEffectData>().Count == 1,
            "normal item destroy triggers OnUnequip passive");

        var deepItem = equipStore.CreateEntity(new ItemBase
        {
            templateName = "event-deep-item",
            name = "event-deep-item",
            stackCount = 1,
            maxStack = 1
        });
        deepItem.AddComponent(new ItemOwner(equipUnit));
        deepItem.AddComponent(new ItemSlotIndex { index = 0 });
        deepItem.AddTag<ItemInventoryTag>();
        equipUnit.AddComponent(new ItemSlotContainer { maxSlots = 1, currentCount = 1 });
        ItemHelper.RequestDestroy(deepItem, TriggerChainRules.MaxDepth + 1);
        normalRoot.Update(new UpdateTick(0f, 0f));
        Check.That(equipStore.Query<HealEffectData>().Count == 1,
            "deep item destroy above MaxDepth does not trigger OnUnequip passive");

        // 同帧多次触发打断：较浅链深不能覆盖较深链深
        var burstStore = new EntityStore();
        var burstUnit = Caster(burstStore);
        var burstAbility = burstStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-burst")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .OnInterrupted(e => e.Damage(AbilityValue.Constant(1f)))
            .BuildTo(burstAbility, 1);
        var burstFired = 0;
        var burstAction = TriggerActionRegistry.Register((_, _) => burstFired++);
        TriggerHelper.Register(burstStore, b => b.OnEvent<CastInterruptedEvent>()
            .Then(new TriggerAction { actionId = burstAction }));
        TriggerHelper.Register(burstStore, b => b.OnEvent<DamageEvent>()
            .Then(TriggerActions.InterruptCast()));
        var burstRoot = new SystemRoot(burstStore);
        burstRoot.Add(new CastRequestSystem());
        burstRoot.Add(new CastingSystem());
        burstRoot.Add(new TriggerSystem());
        burstUnit.AddComponent(new CastRequest { ability = burstAbility, targetUnit = burstUnit, targetX = 0f, targetY = 0f });
        burstRoot.Update(new UpdateTick(0.05f, 0.05f));
        // 同一帧依次执行深度 16 与深度 0 的打断事件
        burstStore.CreateEntity(new DamageEvent { source = burstUnit, target = burstUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = burstUnit,
                target = burstUnit,
                chainDepth = TriggerChainRules.MaxDepth
            });
        burstStore.CreateEntity(new DamageEvent { source = burstUnit, target = burstUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = burstUnit,
                target = burstUnit,
                chainDepth = 0
            });
        burstRoot.Update(new UpdateTick(0.05f, 0.10f));
        burstRoot.Update(new UpdateTick(0.05f, 0.15f));
        var burstInterrupted = burstStore.Query<CastInterruptedEvent>();
        Check.That(burstInterrupted.Count == 1
            && burstInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "multiple trigger interrupts in same frame keep the deepest chain depth");
        Check.That(burstStore.Query<DamageEffectData>().Count == 1
            && burstStore.Query<DamageEffectData>().Entities.First().GetComponent<TriggerChain>().depth == TriggerChainRules.MaxDepth + 1,
            "merged trigger interrupt on-interrupted effect carries deepest depth");
        Check.That(burstFired == 0, "merged trigger interrupt above MaxDepth does not fire listener");

        // 技能删除分支消费挂起打断链深
        var removeStore = new EntityStore();
        var removeUnit = Caster(removeStore);
        var removeAbility = removeStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-remove")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(removeAbility, 1);
        var removeRoot = new SystemRoot(removeStore);
        removeRoot.Add(new CastRequestSystem());
        removeRoot.Add(new CastingSystem());
        removeUnit.AddComponent(new CastRequest { ability = removeAbility, targetUnit = removeUnit, targetX = 0f, targetY = 0f });
        removeRoot.Update(new UpdateTick(0.05f, 0.05f));
        removeUnit.AddComponent(new CastInterruptDepth { chainDepth = TriggerChainRules.MaxDepth + 1 });
        removeAbility.DeleteEntity();
        removeRoot.Update(new UpdateTick(0.05f, 0.10f));
        var removeInterrupted = removeStore.Query<CastInterruptedEvent>();
        Check.That(removeInterrupted.Count == 1
            && removeInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1
            && !removeUnit.HasComponent<CastInterruptDepth>(),
            "deleted ability interrupt consumes pending interrupt depth");

        // Kill 动作打断施法继承深度；Move 动作替换走位施法继承深度
        var killStore = new EntityStore();
        var killUnit = Caster(killStore);
        AttributeHelper.GetOrCreateAttr(killUnit, AttributeHelper.Health, 10f);
        var killAbility = killStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-kill")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(killAbility, 1);
        var killRoot = new SystemRoot(killStore);
        killRoot.Add(new CastRequestSystem());
        killRoot.Add(new CastingSystem());
        killRoot.Add(new TriggerSystem());
        TriggerHelper.Register(killStore, b => b.OnEvent<DamageEvent>().Then(TriggerActions.Kill()));
        killUnit.AddComponent(new CastRequest { ability = killAbility, targetUnit = killUnit, targetX = 0f, targetY = 0f });
        killRoot.Update(new UpdateTick(0.05f, 0.05f));
        killStore.CreateEntity(new DamageEvent { source = killUnit, target = killUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = killUnit,
                target = killUnit,
                chainDepth = TriggerChainRules.MaxDepth
            });
        killRoot.Update(new UpdateTick(0.05f, 0.10f));
        killRoot.Update(new UpdateTick(0.05f, 0.15f));
        var killInterrupted = killStore.Query<CastInterruptedEvent>();
        Check.That(killInterrupted.Count == 1
            && killInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "kill action interrupts cast with inherited chain depth");

        var moveStore = new EntityStore();
        var moveUnit = Caster(moveStore);
        var moveAbility = moveStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-move")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(moveAbility, 1);
        var moveRoot = new SystemRoot(moveStore);
        moveRoot.Add(new CastRequestSystem());
        moveRoot.Add(new MoveToCastSystem());
        moveRoot.Add(new TriggerSystem());
        TriggerHelper.Register(moveStore, b => b.OnEvent<DamageEvent>().Then(TriggerActions.Move(1000f, 0f)));
        moveUnit.AddComponent(new CastRequest { ability = moveAbility, targetUnit = default, targetX = 1000f, targetY = 0f });
        moveRoot.Update(new UpdateTick(0.05f, 0.05f));
        Check.That(moveUnit.TryGetComponent<CastState>(out var moveCast) && moveCast.phase == CastPhase.MovingToCast,
            "out-of-range cast enters moving phase");
        moveStore.CreateEntity(new DamageEvent { source = moveUnit, target = moveUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = moveUnit,
                target = moveUnit,
                chainDepth = TriggerChainRules.MaxDepth
            });
        // 同帧较浅的 Move 不能覆盖较深移动链深
        moveStore.CreateEntity(new DamageEvent { source = moveUnit, target = moveUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = moveUnit,
                target = moveUnit,
                chainDepth = 0
            });
        moveRoot.Update(new UpdateTick(0.05f, 0.10f));
        moveRoot.Update(new UpdateTick(0.05f, 0.15f));
        var moveInterrupted = moveStore.Query<CastInterruptedEvent>();
        Check.That(moveInterrupted.Count == 1
            && moveInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "move action replacing moving cast inherits chain depth");
        Check.That(!moveUnit.HasComponent<MoveChainDepth>(),
            "move chain depth is consumed with the cast cancellation");

        // companion 解绑走位施法：消费移动链深并清理组件
        var companionStore = new EntityStore();
        var companionUnit = companionStore.CreateEntity(
            new Position(0f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive },
            new ItemSlotContainer { maxSlots = 1 });
        var companionItem = companionStore.CreateEntity();
        ItemSpecBuilder.Create("event-companion-item")
            .Name("Event Companion Item")
            .Stack(1, 1)
            .Usable(consumable: false)
            .UseAbility(a => a
                .Name("Event Companion Ability")
                .TargetType(AbilityTargetType.None)
                .CastPoint(1f)
                .Backswing(0f)
                .Channel(0f, 0f)
                .BaseValue(AbilityHelper.ManaCost, 0f)
                .BaseValue(AbilityHelper.CooldownDuration, 0f))
            .BuildTo(companionItem);
        var companionRoot = new SystemRoot(companionStore);
        companionRoot.Add(new ItemAttachWorkflowSystem());
        companionRoot.Add(new ItemDestroyRequestSystem());
        ItemHelper.EquipToUnit(companionItem, companionUnit, 0);
        companionRoot.Update(new UpdateTick(0.01f, 0.01f));
        var companion = companionItem.GetComponent<ItemActiveAbility>().ability;
        companionUnit.AddComponent(new CastState
        {
            phase = CastPhase.MovingToCast,
            ability = companion,
            timer = 0f,
            effectCommitted = false
        });
        companionUnit.AddComponent(new MoveChainDepth { chainDepth = TriggerChainRules.MaxDepth + 1 });
        ItemHelper.RequestDestroy(companionItem);
        companionRoot.Update(new UpdateTick(0.01f, 0.02f));
        var companionInterrupted = companionStore.Query<CastInterruptedEvent>();
        Check.That(companionInterrupted.Count == 1
            && companionInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1
            && !companionUnit.HasComponent<MoveChainDepth>(),
            "companion unbind consumes move chain depth into interrupted event");

        // 目标尸体先被回收，长前摇打断仍保留深度
        var corpseStore = new EntityStore();
        var corpseCaster = Caster(corpseStore);
        var corpseVictim = corpseStore.CreateEntity(
            new Position(10f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var corpseAbility = corpseStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-corpse")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(corpseAbility, 1);
        var corpseRoot = new SystemRoot(corpseStore);
        corpseRoot.Add(new CastRequestSystem());
        corpseRoot.Add(new CastingSystem());
        corpseRoot.Add(new TriggerSystem());
        TriggerHelper.Register(corpseStore, b => b.OnEvent<DamageEvent>().Then(TriggerActions.Kill()));
        corpseCaster.AddComponent(new CastRequest
        {
            ability = corpseAbility,
            targetUnit = corpseVictim,
            targetX = 10f,
            targetY = 0f
        });
        corpseRoot.Update(new UpdateTick(0.05f, 0.05f));
        corpseStore.CreateEntity(new DamageEvent { source = corpseCaster, target = corpseVictim },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = corpseCaster,
                target = corpseVictim,
                chainDepth = TriggerChainRules.MaxDepth
            });
        corpseRoot.Update(new UpdateTick(0.05f, 0.10f));
        corpseVictim.DeleteEntity();
        for (var i = 0; i < 25; i++)
            corpseRoot.Update(new UpdateTick(0.05f, 0.15f + i * 0.05f));
        var corpseInterrupted = corpseStore.Query<CastInterruptedEvent>();
        Check.That(corpseInterrupted.Count == 1
            && corpseInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "corpse cleanup does not lose target death interrupt depth");

        // 复活后深度 0 的再次死亡不能继承上次深度
        var resurrectStore = new EntityStore();
        var resurrectVictim = resurrectStore.CreateEntity(
            new Position(10f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        UnitHelper.KillUnit(resurrectVictim, default, TriggerChainRules.MaxDepth + 1);
        resurrectVictim.AddComponent(new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var resurrectCaster = Caster(resurrectStore);
        var resurrectAbility = resurrectStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-resurrect")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(resurrectAbility, 1);
        var resurrectRoot = new SystemRoot(resurrectStore);
        resurrectRoot.Add(new CastRequestSystem());
        resurrectRoot.Add(new CastingSystem());
        resurrectCaster.AddComponent(new CastRequest
        {
            ability = resurrectAbility,
            targetUnit = resurrectVictim,
            targetX = 10f,
            targetY = 0f
        });
        resurrectRoot.Update(new UpdateTick(0.05f, 0.05f));
        UnitHelper.KillUnit(resurrectVictim, default, 0);
        for (var i = 0; i < 25; i++)
            resurrectRoot.Update(new UpdateTick(0.05f, 0.10f + i * 0.05f));
        var resurrectInterrupted = resurrectStore.Query<CastInterruptedEvent>();
        Check.That(resurrectInterrupted.Count == 1
            && resurrectInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "resurrected unit's depth-0 death does not reuse previous death depth");

        // 走位阶段被深度 17 眩晕打断：继承控制 Buff 链深
        var moveStunStore = new EntityStore();
        var moveStunUnit = Caster(moveStunStore);
        var moveStunAbility = moveStunStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-move-stun")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(moveStunAbility, 1);
        var moveStunRoot = new SystemRoot(moveStunStore);
        moveStunRoot.Add(new AttrCalculationSystem());
        moveStunRoot.Add(new CastRequestSystem());
        moveStunRoot.Add(new MoveToCastSystem());
        moveStunUnit.AddComponent(new CastRequest
        {
            ability = moveStunAbility,
            targetUnit = default,
            targetX = 1000f,
            targetY = 0f
        });
        moveStunRoot.Update(new UpdateTick(0.05f, 0.05f));
        BuffHelper.ApplyBuff(moveStunStore, moveStunUnit, moveStunUnit, new BuffSpec(
            buffId: "event-move-stun", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        moveStunRoot.Update(new UpdateTick(0.05f, 0.10f));
        var moveStunInterrupted = moveStunStore.Query<CastInterruptedEvent>();
        Check.That(moveStunInterrupted.Count == 1
            && moveStunInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "moving cast stun interruption inherits stun buff chain depth");

        // 替换 Move 抢先到达并产出不匹配 token：仍以移动链深取消
        var moveArrivalStore = new EntityStore();
        var moveArrivalUnit = Caster(moveArrivalStore);
        var moveArrivalAbility = moveArrivalStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-move-arrival")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(moveArrivalAbility, 1);
        var moveArrivalRoot = new SystemRoot(moveArrivalStore);
        moveArrivalRoot.Add(new CastRequestSystem());
        moveArrivalRoot.Add(new MoveSystem());
        moveArrivalRoot.Add(new MoveToCastSystem());
        moveArrivalRoot.Add(new TriggerSystem());
        TriggerHelper.Register(moveArrivalStore,
            b => b.OnEvent<DamageEvent>().Then(TriggerActions.Move(0f, 0f)));
        moveArrivalUnit.AddComponent(new CastRequest
        {
            ability = moveArrivalAbility,
            targetUnit = default,
            targetX = 1000f,
            targetY = 0f
        });
        moveArrivalRoot.Update(new UpdateTick(0.05f, 0.05f));
        moveArrivalStore.CreateEntity(new DamageEvent { source = moveArrivalUnit, target = moveArrivalUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = moveArrivalUnit,
                target = moveArrivalUnit,
                chainDepth = TriggerChainRules.MaxDepth
            });
        moveArrivalRoot.Update(new UpdateTick(0.05f, 0.10f));
        moveArrivalRoot.Update(new UpdateTick(0.05f, 0.15f));
        var moveArrivalInterrupted = moveArrivalStore.Query<CastInterruptedEvent>();
        Check.That(moveArrivalInterrupted.Count == 1
            && moveArrivalInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1,
            "replacement move arriving before cast cancellation keeps chain depth");

        // 控制链深只归因实际触发打断的控制类型：缴械深度 17 + 眩晕深度 0 应为 0
        var controlStore = new EntityStore();
        var controlUnit = Caster(controlStore);
        var controlAbility = controlStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-control-filter")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(controlAbility, 1);
        var controlRoot = new SystemRoot(controlStore);
        controlRoot.Add(new AttrCalculationSystem());
        controlRoot.Add(new CastRequestSystem());
        controlRoot.Add(new CastingSystem());
        controlUnit.AddComponent(new CastRequest { ability = controlAbility, targetUnit = controlUnit, targetX = 0f, targetY = 0f });
        controlRoot.Update(new UpdateTick(0.05f, 0.05f));
        BuffHelper.ApplyBuff(controlStore, controlUnit, controlUnit, new BuffSpec(
            buffId: "event-control-noattack", icon: null, attrTypeId: AttributeHelper.NoAttack,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control), TriggerChainRules.MaxDepth + 1);
        BuffHelper.ApplyBuff(controlStore, controlUnit, controlUnit, new BuffSpec(
            buffId: "event-control-stun", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        controlRoot.Update(new UpdateTick(0.05f, 0.10f));
        var controlInterrupted = controlStore.Query<CastInterruptedEvent>();
        Check.That(controlInterrupted.Count == 1
            && controlInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "disarm buff depth does not attribute to stun interruption");

        // 同一次长前摇：目标 17 死亡 → 复活 → 0 死亡，只按最新死亡以深度 0 打断
        var latestStore = new EntityStore();
        var latestCaster = Caster(latestStore);
        var latestVictim = latestStore.CreateEntity(
            new Position(10f, 0f, 0f),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var latestAbility = latestStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-latest-death")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(latestAbility, 1);
        var latestRoot = new SystemRoot(latestStore);
        latestRoot.Add(new CastRequestSystem());
        latestRoot.Add(new CastingSystem());
        latestCaster.AddComponent(new CastRequest
        {
            ability = latestAbility,
            targetUnit = latestVictim,
            targetX = 10f,
            targetY = 0f
        });
        latestRoot.Update(new UpdateTick(0.05f, 0.05f));
        UnitHelper.KillUnit(latestVictim, default, TriggerChainRules.MaxDepth + 1);
        latestVictim.AddComponent(new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        UnitHelper.KillUnit(latestVictim, default, 0);
        for (var i = 0; i < 25; i++)
            latestRoot.Update(new UpdateTick(0.05f, 0.10f + i * 0.05f));
        var latestInterrupted = latestStore.Query<CastInterruptedEvent>();
        Check.That(latestInterrupted.Count == 1
            && latestInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "long cast uses latest target death depth, not stale previous death");

        // 击飞被免疫时其深度不归因到眩晕打断
        var immuneStore = new EntityStore();
        var immuneUnit = Caster(immuneStore);
        var immuneAbility = immuneStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-immune-control")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(immuneAbility, 1);
        var immuneRoot = new SystemRoot(immuneStore);
        immuneRoot.Add(new AttrCalculationSystem());
        immuneRoot.Add(new CastRequestSystem());
        immuneRoot.Add(new CastingSystem());
        immuneUnit.AddComponent(new CastRequest { ability = immuneAbility, targetUnit = immuneUnit, targetX = 0f, targetY = 0f });
        immuneRoot.Update(new UpdateTick(0.05f, 0.05f));
        AttributeHelper.GetOrCreateAttr(immuneUnit, AttributeHelper.CrackFlyImmunity, 1f);
        BuffHelper.ApplyBuff(immuneStore, immuneUnit, immuneUnit, new BuffSpec(
            buffId: "event-control-crackfly", icon: null, attrTypeId: AttributeHelper.CrackFly,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control), TriggerChainRules.MaxDepth + 1);
        BuffHelper.ApplyBuff(immuneStore, immuneUnit, immuneUnit, new BuffSpec(
            buffId: "event-control-stun-immune", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        immuneRoot.Update(new UpdateTick(0.05f, 0.10f));
        var immuneInterrupted = immuneStore.Query<CastInterruptedEvent>();
        Check.That(immuneInterrupted.Count == 1
            && immuneInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "immune suppressed control buff depth does not attribute to stun interruption");

        // 普通前摇收到深度 17 Move 不应记录移动深度；后续无链眩晕打断为 0
        var normalMoveStore = new EntityStore();
        var normalMoveUnit = Caster(normalMoveStore);
        var normalMoveAbility = normalMoveStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-normal-move")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(normalMoveAbility, 1);
        var normalMoveRoot = new SystemRoot(normalMoveStore);
        normalMoveRoot.Add(new AttrCalculationSystem());
        normalMoveRoot.Add(new CastRequestSystem());
        normalMoveRoot.Add(new CastingSystem());
        normalMoveRoot.Add(new TriggerSystem());
        TriggerHelper.Register(normalMoveStore,
            b => b.OnEvent<DamageEvent>().Then(TriggerActions.Move(100f, 0f)));
        normalMoveUnit.AddComponent(new CastRequest { ability = normalMoveAbility, targetUnit = normalMoveUnit, targetX = 0f, targetY = 0f });
        normalMoveRoot.Update(new UpdateTick(0.05f, 0.05f));
        normalMoveStore.CreateEntity(new DamageEvent { source = normalMoveUnit, target = normalMoveUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = normalMoveUnit,
                target = normalMoveUnit,
                chainDepth = TriggerChainRules.MaxDepth
            });
        normalMoveRoot.Update(new UpdateTick(0.05f, 0.10f));
        Check.That(normalMoveStore.Query<CastInterruptedEvent>().Count == 0
            && !normalMoveUnit.HasComponent<MoveChainDepth>(),
            "move on normal cast does not record move chain depth or interrupt");
        BuffHelper.ApplyBuff(normalMoveStore, normalMoveUnit, normalMoveUnit, new BuffSpec(
            buffId: "event-normal-move-stun", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        normalMoveRoot.Update(new UpdateTick(0.05f, 0.15f));
        var normalMoveInterrupted = normalMoveStore.Query<CastInterruptedEvent>();
        Check.That(normalMoveInterrupted.Count == 1
            && normalMoveInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "unrelated depth-0 stun interruption after move reports depth 0");

        // 提交点费用复查失败：清理挂起/移动深度组件
        var failCostStore = new EntityStore();
        var failCostUnit = Caster(failCostStore);
        AttributeHelper.GetOrCreateAttr(failCostUnit, AttributeHelper.Mana, 10f);
        var failCostAbility = failCostStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-cost-fail")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 5f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(0.5f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(failCostAbility, 1);
        var failCostRoot = new SystemRoot(failCostStore);
        failCostRoot.Add(new CastRequestSystem());
        failCostRoot.Add(new CastingSystem());
        failCostUnit.AddComponent(new CastRequest { ability = failCostAbility, targetUnit = failCostUnit, targetX = 0f, targetY = 0f });
        failCostRoot.Update(new UpdateTick(0.05f, 0.05f));
        AttributeHelper.ModifyCurrent(failCostUnit, AttributeHelper.Mana, -10f);
        failCostUnit.AddComponent(new MoveChainDepth { chainDepth = TriggerChainRules.MaxDepth + 1 });
        failCostUnit.AddComponent(new PendingCastInterrupt { chainDepth = 7 });
        for (var i = 0; i < 12; i++)
            failCostRoot.Update(new UpdateTick(0.05f, 0.10f + i * 0.05f));
        Check.That(failCostStore.Query<CastInterruptedEvent>().Count == 1
            && !failCostUnit.HasComponent<MoveChainDepth>()
            && !failCostUnit.HasComponent<PendingCastInterrupt>(),
            "cost recheck failure clears residual interrupt/move components");

        // 已死亡目标的重复 Kill 不带入较浅/较深链深
        var repeatKillStore = new EntityStore();
        var repeatKillUnit = Caster(repeatKillStore);
        AttributeHelper.GetOrCreateAttr(repeatKillUnit, AttributeHelper.Health, 10f);
        var repeatKillAbility = repeatKillStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-repeat-kill")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(repeatKillAbility, 1);
        var repeatKillRoot = new SystemRoot(repeatKillStore);
        repeatKillRoot.Add(new CastRequestSystem());
        // TriggerSystem 先于 CastingSystem 处理重复 Kill，验证其在施法收尾前被拒绝。
        repeatKillRoot.Add(new TriggerSystem());
        repeatKillRoot.Add(new CastingSystem());
        TriggerHelper.Register(repeatKillStore,
            b => b.OnEvent<DamageEvent>().Then(TriggerActions.Kill()));
        repeatKillUnit.AddComponent(new CastRequest { ability = repeatKillAbility, targetUnit = repeatKillUnit, targetX = 0f, targetY = 0f });
        repeatKillRoot.Update(new UpdateTick(0.05f, 0.05f));
        UnitHelper.KillUnit(repeatKillUnit, default, 0);
        repeatKillStore.CreateEntity(new DamageEvent { source = repeatKillUnit, target = repeatKillUnit },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = repeatKillUnit,
                target = repeatKillUnit,
                chainDepth = TriggerChainRules.MaxDepth
            });
        repeatKillRoot.Update(new UpdateTick(0.05f, 0.10f));
        repeatKillRoot.Update(new UpdateTick(0.05f, 0.15f));
        var repeatKillInterrupted = repeatKillStore.Query<CastInterruptedEvent>();
        Check.That(repeatKillStore.Query<UnitDiedEvent>().Count == 1
            && repeatKillInterrupted.Count == 1
            && repeatKillInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "rejected kill on already dead unit does not rewrite interrupt depth");

        // 同轮快照：A 先致死写入目标死亡深度 17，B 当轮提交或长前摇都不能用旧快照覆盖
        static (Entity a, Entity b, Entity aAbility, Entity bAbility) SetupSameUpdateSnapshot(
            EntityStore store, bool bLongCast)
        {
            var a = store.CreateEntity(
                new Position(0f, 0f, 0f),
                new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
            var b = store.CreateEntity(
                new Position(10f, 0f, 0f),
                new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
            AttributeHelper.GetOrCreateAttr(a, AttributeHelper.Health, 10f);
            AttributeHelper.GetOrCreateAttr(b, AttributeHelper.Health, 10f);
            var aAbility = store.CreateEntity();
            AbilitySpecBuilder.Create("event-snapshot-a")
                .TargetType(AbilityTargetType.Unit)
                .BaseValue(AbilityHelper.Range, 10000f)
                .BaseValue(AbilityHelper.ManaCost, 0f)
                .BaseValue(AbilityHelper.CooldownDuration, 0f)
                .CastPoint(0f)
                .Backswing(0f)
                .Channel(0f, 0f)
                .BuildTo(aAbility, 1);
            aAbility.AddComponent(new HealthCost { value = 10f });
            var bAbility = store.CreateEntity();
            AbilitySpecBuilder.Create("event-snapshot-b")
                .TargetType(AbilityTargetType.Unit)
                .BaseValue(AbilityHelper.Range, 10000f)
                .BaseValue(AbilityHelper.ManaCost, 0f)
                .BaseValue(AbilityHelper.CooldownDuration, 0f)
                .CastPoint(bLongCast ? 1f : 0f)
                .Backswing(0f)
                .Channel(0f, 0f)
                .BuildTo(bAbility, 1);
            a.AddComponent(new CastRequest
            {
                ability = aAbility,
                targetUnit = a,
                targetX = 0f,
                targetY = 0f,
                chainDepth = TriggerChainRules.MaxDepth + 1
            });
            b.AddComponent(new CastRequest
            {
                ability = bAbility,
                targetUnit = a,
                targetX = 0f,
                targetY = 0f
            });
            return (a, b, aAbility, bAbility);
        }

        var commitStore = new EntityStore();
        var commitSetup = SetupSameUpdateSnapshot(commitStore, bLongCast: false);
        var commitRoot = new SystemRoot(commitStore);
        commitRoot.Add(new CastRequestSystem());
        commitRoot.Add(new CastingSystem());
        commitRoot.Update(new UpdateTick(0.05f, 0.05f));
        var commitInterrupted = commitStore.Query<CastInterruptedEvent>();
        Check.That(commitInterrupted.Entities.Any(e =>
                e.GetComponent<CastInterruptedEvent>().caster == commitSetup.b
                && e.GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1),
            "same-update snapshot commit keeps target death depth");

        var longStore = new EntityStore();
        var longSetup = SetupSameUpdateSnapshot(longStore, bLongCast: true);
        var longRoot = new SystemRoot(longStore);
        longRoot.Add(new CastRequestSystem());
        longRoot.Add(new CastingSystem());
        longRoot.Update(new UpdateTick(0.05f, 0.05f));
        Check.That(longSetup.b.TryGetComponent<CastState>(out var longCast)
            && longCast.targetDeathDepth == TriggerChainRules.MaxDepth + 1,
            "same-update snapshot long cast keeps target death depth");
        for (var i = 0; i < 25; i++)
            longRoot.Update(new UpdateTick(0.05f, 0.10f + i * 0.05f));
        var longInterrupted = longStore.Query<CastInterruptedEvent>();
        Check.That(longInterrupted.Entities.Any(e =>
                e.GetComponent<CastInterruptedEvent>().caster == longSetup.b
                && e.GetComponent<TriggerEventMarker>().chainDepth == TriggerChainRules.MaxDepth + 1),
            "same-update snapshot long cast interrupts with target death depth");

        // PureTag/Tick 无属性贡献 Buff 不归因控制链深
        var noModifyStore = new EntityStore();
        var noModifyUnit = Caster(noModifyStore);
        var noModifyAbility = noModifyStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-no-modify")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(noModifyAbility, 1);
        var noModifyRoot = new SystemRoot(noModifyStore);
        noModifyRoot.Add(new AttrCalculationSystem());
        noModifyRoot.Add(new CastRequestSystem());
        noModifyRoot.Add(new CastingSystem());
        noModifyUnit.AddComponent(new CastRequest
        {
            ability = noModifyAbility,
            targetUnit = noModifyUnit,
            targetX = 0f,
            targetY = 0f
        });
        noModifyRoot.Update(new UpdateTick(0.05f, 0.05f));
        BuffHelper.ApplyBuff(noModifyStore, noModifyUnit, noModifyUnit, new BuffSpec(
            buffId: "event-stun-real", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        BuffHelper.ApplyBuff(noModifyStore, noModifyUnit, noModifyUnit, new BuffSpec(
            buffId: "event-stun-puretag", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 0f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0.5f,
            tickActionId: "DealDamage", tags: BuffTag.Debuff, tickValue: 0f,
            kind: BuffKind.PureTag), TriggerChainRules.MaxDepth + 1);
        noModifyRoot.Update(new UpdateTick(0.05f, 0.10f));
        var noModifyInterrupted = noModifyStore.Query<CastInterruptedEvent>();
        Check.That(noModifyInterrupted.Count == 1
            && noModifyInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "no-modify pure-tag buff depth does not attribute to stun interruption");

        // 被拒绝的短时 ReplaceIfLonger 不提升既有控制 Buff 链深
        var rejectStore = new EntityStore();
        var rejectUnit = Caster(rejectStore);
        var rejectAbility = rejectStore.CreateEntity();
        AbilitySpecBuilder.Create("event-interrupt-reject-refresh")
            .TargetType(AbilityTargetType.Unit)
            .BaseValue(AbilityHelper.Range, 10000f)
            .BaseValue(AbilityHelper.ManaCost, 0f)
            .BaseValue(AbilityHelper.CooldownDuration, 0f)
            .CastPoint(1f)
            .Backswing(0f)
            .Channel(0f, 0f)
            .BuildTo(rejectAbility, 1);
        var rejectRoot = new SystemRoot(rejectStore);
        rejectRoot.Add(new AttrCalculationSystem());
        rejectRoot.Add(new CastRequestSystem());
        rejectRoot.Add(new CastingSystem());
        rejectUnit.AddComponent(new CastRequest
        {
            ability = rejectAbility,
            targetUnit = rejectUnit,
            targetX = 0f,
            targetY = 0f
        });
        rejectRoot.Update(new UpdateTick(0.05f, 0.05f));
        var originalStun = BuffHelper.ApplyBuff(rejectStore, rejectUnit, rejectUnit, new BuffSpec(
            buffId: "event-stun-reject", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.ReplaceIfLonger, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        BuffHelper.ApplyBuff(rejectStore, rejectUnit, rejectUnit, new BuffSpec(
            buffId: "event-stun-reject", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 1f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.ReplaceIfLonger, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        rejectRoot.Update(new UpdateTick(0.05f, 0.10f));
        var rejectInterrupted = rejectStore.Query<CastInterruptedEvent>();
        Check.That(!originalStun.IsNull
            && TriggerChainRules.DepthOf(originalStun) == 0
            && rejectInterrupted.Count == 1
            && rejectInterrupted.Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "rejected shorter ReplaceIfLonger does not elevate existing control buff depth");

        // 叠层已满的 AddStack / 永久 RefreshAndStack 与无贡献变化的 RefreshDuration 不提升链深
        Entity BuildStackScenario(EntityStore store, EntityStore _, bool permanent, out Entity buff,
            out SystemRoot root)
        {
            var caster = store.CreateEntity(
                new Position(0f, 0f, 0f),
                new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
            var ability = store.CreateEntity();
            AbilitySpecBuilder.Create("event-interrupt-stack-full")
                .TargetType(AbilityTargetType.Unit)
                .BaseValue(AbilityHelper.Range, 10000f)
                .BaseValue(AbilityHelper.ManaCost, 0f)
                .BaseValue(AbilityHelper.CooldownDuration, 0f)
                .CastPoint(1f)
                .Backswing(0f)
                .Channel(0f, 0f)
                .BuildTo(ability, 1);
            root = new SystemRoot(store);
            root.Add(new AttrCalculationSystem());
            root.Add(new CastRequestSystem());
            root.Add(new CastingSystem());
            caster.AddComponent(new CastRequest
            {
                ability = ability,
                targetUnit = caster,
                targetX = 0f,
                targetY = 0f
            });
            root.Update(new UpdateTick(0.05f, 0.05f));
            var refresh = permanent ? BuffRefreshBehavior.RefreshAndStack : BuffRefreshBehavior.AddStack;
            // -1 才是框架的永久 Buff 语义。
            var duration = permanent ? -1f : 5f;
            buff = BuffHelper.ApplyBuff(store, caster, caster, new BuffSpec(
                buffId: "event-stack-full", icon: null, attrTypeId: AttributeHelper.Stun,
                modifyType: ModifyType.Flat, value: 1f, duration: duration, maxStacks: 2,
                onDuplicate: refresh, tickInterval: 0f, tickActionId: null,
                tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
            // 先用深度 0 叠满
            BuffHelper.ApplyBuff(store, caster, caster, new BuffSpec(
                buffId: "event-stack-full", icon: null, attrTypeId: AttributeHelper.Stun,
                modifyType: ModifyType.Flat, value: 1f, duration: duration, maxStacks: 2,
                onDuplicate: refresh, tickInterval: 0f, tickActionId: null,
                tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
            return caster;
        }

        var timedStackStore = new EntityStore();
        var timedStackUnit = BuildStackScenario(timedStackStore, timedStackStore, permanent: false,
            out var timedStackBuff, out var timedStackRoot);
        BuffHelper.ApplyBuff(timedStackStore, timedStackUnit, timedStackUnit, new BuffSpec(
            buffId: "event-stack-full", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: 5f, maxStacks: 2,
            onDuplicate: BuffRefreshBehavior.AddStack, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        timedStackRoot.Update(new UpdateTick(0.05f, 0.10f));
        Check.That(!timedStackBuff.IsNull
            && timedStackBuff.GetComponent<BuffStacks>().current == 2
            && TriggerChainRules.DepthOf(timedStackBuff) == 0
            && timedStackStore.Query<CastInterruptedEvent>().Count == 1
            && timedStackStore.Query<CastInterruptedEvent>().Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "full timed AddStack does not elevate existing buff depth");

        var permanentStackStore = new EntityStore();
        var permanentStackUnit = BuildStackScenario(permanentStackStore, permanentStackStore, permanent: true,
            out var permanentStackBuff, out var permanentStackRoot);
        BuffHelper.ApplyBuff(permanentStackStore, permanentStackUnit, permanentStackUnit, new BuffSpec(
            buffId: "event-stack-full", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: -1f, maxStacks: 2,
            onDuplicate: BuffRefreshBehavior.RefreshAndStack, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        permanentStackRoot.Update(new UpdateTick(0.05f, 0.10f));
        Check.That(!permanentStackBuff.IsNull
            && permanentStackBuff.GetComponent<BuffStacks>().current == 2
            && TriggerChainRules.DepthOf(permanentStackBuff) == 0
            && permanentStackStore.Query<CastInterruptedEvent>().Count == 1
            && permanentStackStore.Query<CastInterruptedEvent>().Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "full permanent RefreshAndStack does not elevate existing buff depth");

        var sameValueStore = new EntityStore();
        var sameValueUnit = BuildStackScenario(sameValueStore, sameValueStore, permanent: true,
            out _, out var sameValueRoot);
        var sameValueBuff = BuffHelper.ApplyBuff(sameValueStore, sameValueUnit, sameValueUnit, new BuffSpec(
            buffId: "event-same-value", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: -1f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        BuffHelper.ApplyBuff(sameValueStore, sameValueUnit, sameValueUnit, new BuffSpec(
            buffId: "event-same-value", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: -1f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        sameValueRoot.Update(new UpdateTick(0.05f, 0.10f));
        Check.That(!sameValueBuff.IsNull
            && TriggerChainRules.DepthOf(sameValueBuff) == 0
            && sameValueStore.Query<CastInterruptedEvent>().Count == 1
            && sameValueStore.Query<CastInterruptedEvent>().Entities.First().GetComponent<TriggerEventMarker>().chainDepth == 0,
            "permanent RefreshDuration with unchanged contribution does not elevate buff depth");

        // 正向对照：有效叠层/贡献变化会提升链深
        var positiveStore = new EntityStore();
        var positiveUnit = Caster(positiveStore);
        var positiveStackBuff = BuffHelper.ApplyBuff(positiveStore, positiveUnit, positiveUnit, new BuffSpec(
            buffId: "event-positive-stack", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: -1f, maxStacks: 2,
            onDuplicate: BuffRefreshBehavior.AddStack, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        BuffHelper.ApplyBuff(positiveStore, positiveUnit, positiveUnit, new BuffSpec(
            buffId: "event-positive-stack", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: -1f, maxStacks: 2,
            onDuplicate: BuffRefreshBehavior.AddStack, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        Check.That(!positiveStackBuff.IsNull
            && positiveStackBuff.GetComponent<BuffStacks>().current == 2
            && TriggerChainRules.DepthOf(positiveStackBuff) == TriggerChainRules.MaxDepth + 1,
            "accepted AddStack elevates existing buff depth");

        var positiveValueBuff = BuffHelper.ApplyBuff(positiveStore, positiveUnit, positiveUnit, new BuffSpec(
            buffId: "event-positive-value", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 1f, duration: -1f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun));
        BuffHelper.ApplyBuff(positiveStore, positiveUnit, positiveUnit, new BuffSpec(
            buffId: "event-positive-value", icon: null, attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat, value: 2f, duration: -1f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun), TriggerChainRules.MaxDepth + 1);
        Check.That(!positiveValueBuff.IsNull
            && TriggerChainRules.DepthOf(positiveValueBuff) == TriggerChainRules.MaxDepth + 1,
            "changed permanent contribution elevates existing buff depth");
    }

    /// <summary>核心事件：物品 / Buff / 技能生命周期广播与原因。</summary>
    private static void CoreEventItemBuffAbility()
    {
        // 物品：拾取 -> 装备 -> 使用 -> 卸下落地
        var itemStore = new EntityStore();
        var owner = itemStore.CreateEntity(new Position(0f, 0f, 0f),
            new ItemSlotContainer { maxSlots = 2 },
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        var item = itemStore.CreateEntity();
        ItemSpecBuilder.Create("event-item")
            .Name("Event Item")
            .Stack(1, 1)
            .Usable(consumable: false)
            .UseAbility(e => e.Heal(AbilityValue.Constant(10f)))
            .BuildTo(item);
        item.AddTag<ItemGroundTag>();
        item.AddComponent(new Position(0f, 0f, 0f));
        item.AddComponent(new ItemGroundVisual { model = "event.mdl" });
        item.AddComponent(new ItemGroundPickRange { radius = 160f });

        var itemRoot = new SystemRoot(itemStore);
        itemRoot.Add(new ItemAttachWorkflowSystem());
        itemRoot.Add(new ItemUseSystem());
        itemRoot.Add(new ItemRemoveWorkflowSystem());

        ItemHelper.EquipToUnit(item, owner, 0);
        itemRoot.Update(new UpdateTick(0.01f, 0.01f));
        Check.That(itemStore.Query<ItemPickedEvent>().Count == 1
            && itemStore.Query<ItemEquippedEvent>().Count == 1,
            "ground pickup and equip emit item events");
        var picked = itemStore.Query<ItemPickedEvent>().Entities.First().GetComponent<ItemPickedEvent>();
        var equippedEvent = itemStore.Query<ItemEquippedEvent>().Entities.First().GetComponent<ItemEquippedEvent>();
        Check.That(picked.unit == owner && picked.item == item && picked.slotIndex == 0
            && equippedEvent.unit == owner && equippedEvent.item == item && equippedEvent.slotIndex == 0,
            "item picked/equipped events carry unit/item/slot");

        // 被拒绝的装备/使用：不额外广播事件
        var rejected = itemStore.CreateEntity(new ItemBase { name = "rejected" });
        rejected.AddTag<ItemGroundTag>();
        rejected.AddComponent(new Position(0f, 0f, 0f));
        rejected.AddComponent(new ItemGroundVisual { model = "event.mdl" });
        rejected.AddComponent(new ItemGroundPickRange { radius = 160f });
        Check.That(!ItemHelper.EquipToUnit(rejected, owner, 0), "occupied slot rejects equip");
        itemRoot.Update(new UpdateTick(0.01f, 0.02f));
        Check.That(itemStore.Query<ItemPickedEvent>().Count == 1 && itemStore.Query<ItemEquippedEvent>().Count == 1,
            "rejected equip emits no item pickup/equip event");

        ItemHelper.RequestUse(owner, item);
        itemRoot.Update(new UpdateTick(0.01f, 0.03f));
        var used = itemStore.Query<ItemUsedEvent>();
        Check.That(used.Count == 1 && used.Entities.First().GetComponent<ItemUsedEvent>().unit == owner
            && used.Entities.First().GetComponent<ItemUsedEvent>().item == item,
            "item use request emits item used event");

        ItemHelper.RequestUse(owner, rejected);
        itemRoot.Update(new UpdateTick(0.01f, 0.04f));
        Check.That(itemStore.Query<ItemUsedEvent>().Count == 1, "invalid item use emits no event");

        ItemHelper.UnequipToInventory(item);
        Check.That(itemStore.Query<ItemUnequippedEvent>().Count == 1
            && !itemStore.Query<ItemUnequippedEvent>().Entities.First().GetComponent<ItemUnequippedEvent>().dropped,
            "unequip to inventory emits non-dropped event");

        ItemHelper.DropToGround(item, 10f, 20f);
        itemRoot.Update(new UpdateTick(0.01f, 0.05f));
        var unequipped = itemStore.Query<ItemUnequippedEvent>();
        Check.That(unequipped.Count == 2
            && unequipped.Entities.Any(e => e.GetComponent<ItemUnequippedEvent>() is { dropped: true, slotIndex: 0 } evt
                && evt.unit == owner && evt.item == item),
            "drop emits unequipped event with dropped flag");

        // Buff：主动移除 / 替换 / 清除 / 到期
        var buffStore = new EntityStore();
        var buffUnit = Caster(buffStore);
        BuffHelper.AddTimedBuff(buffStore, buffUnit, buffUnit, "event-buff", AttributeHelper.Health,
            ModifyType.Flat, 5f, 5f);
        BuffHelper.RemoveBuff(buffUnit, "event-buff");
        Check.That(buffStore.Query<BuffRemovedEvent>().Count == 1
            && buffStore.Query<BuffRemovedEvent>().Entities.First().GetComponent<BuffRemovedEvent>().reason == BuffRemoveReason.Removed,
            "remove buff emits removed reason");

        BuffHelper.AddTimedBuff(buffStore, buffUnit, buffUnit, "event-buff-replace", AttributeHelper.Health,
            ModifyType.Flat, 5f, 5f);
        BuffHelper.ApplyBuff(buffStore, buffUnit, buffUnit, new BuffSpec(
            buffId: "event-buff-replace", icon: null, attrTypeId: AttributeHelper.Health,
            modifyType: ModifyType.Flat, value: 6f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.Replace, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.None, tickValue: 0f, kind: BuffKind.Attribute));
        Check.That(buffStore.Query<BuffRemovedEvent>().Entities.Any(e => e.GetComponent<BuffRemovedEvent>().reason == BuffRemoveReason.Replaced),
            "replace behavior emits replaced reason");

        BuffHelper.ApplyBuff(buffStore, buffUnit, buffUnit, new BuffSpec(
            buffId: "event-buff-purge", icon: null, attrTypeId: AttributeHelper.Health,
            modifyType: ModifyType.Flat, value: 3f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.Debuff, tickValue: 0f, kind: BuffKind.Attribute));
        BuffHelper.PurgeDebuffs(buffStore, buffUnit);
        Check.That(buffStore.Query<BuffRemovedEvent>().Entities.Any(e => e.GetComponent<BuffRemovedEvent>().reason == BuffRemoveReason.Purged),
            "purge emits purged reason");

        var expireBuff = BuffHelper.AddTimedBuff(buffStore, buffUnit, buffUnit, "event-buff-expire",
            AttributeHelper.Health, ModifyType.Flat, 1f, 5f);
        expireBuff.AddTag<BuffExpired>();
        var buffRoot = new SystemRoot(buffStore);
        buffRoot.Add(new BuffExpireSystem());
        buffRoot.Update(new UpdateTick(0.01f, 0.01f));
        Check.That(buffStore.Query<BuffRemovedEvent>().Entities.Any(e => {
                var evt = e.GetComponent<BuffRemovedEvent>();
                return evt.reason == BuffRemoveReason.Expired && evt.buffId == "event-buff-expire" && evt.unit == buffUnit;
            }),
            "expire emits expired reason with target unit");

        // 按来源批量回收 modifier 时，其中的 Buff 也要广播移除
        var sourceBuffStore = new EntityStore();
        var sourceBuffUnit = Caster(sourceBuffStore);
        var sourceEntity = sourceBuffStore.CreateEntity();
        BuffHelper.ApplyBuff(sourceBuffStore, sourceBuffUnit, sourceEntity, new BuffSpec(
            buffId: "event-source-buff", icon: null, attrTypeId: AttributeHelper.Health,
            modifyType: ModifyType.Flat, value: 4f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.None, tickValue: 0f, kind: BuffKind.Attribute));
        ModifyHelper.RemoveModifiersFromSource(sourceEntity);
        Check.That(sourceBuffStore.Query<BuffRemovedEvent>().Entities.Any(e => e.GetComponent<BuffRemovedEvent>() is
            { reason: BuffRemoveReason.Removed, buffId: "event-source-buff" }),
            "source modifier cleanup emits buff removed event");

        // 技能：槽位装配 -> 公开 RemoveAbility 也必须走槽位事件与清理
        var abilityStore = new EntityStore();
        var abilityUnit = abilityStore.CreateEntity(new AbilitySlotContainer { maxSlots = 2 });
        var ability = AbilityHelper.CreateAbility("event-ability", 1, null, abilityStore);
        var abilityId = ability.Id;
        AbilitySlotHelper.AttachAbilityToSlot(abilityUnit, ability, 0);
        Check.That(abilityStore.Query<AbilityGrantedEvent>().Count == 1
            && abilityStore.Query<AbilityGrantedEvent>().Entities.First().GetComponent<AbilityGrantedEvent>().unit == abilityUnit
            && abilityStore.Query<AbilityGrantedEvent>().Entities.First().GetComponent<AbilityGrantedEvent>().ability.Id == abilityId,
            "attach emits ability granted event");
        var blockingAbility = AbilityHelper.CreateAbility("event-ability-blocked", 1, null, abilityStore);
        Check.That(Throws<InvalidOperationException>(() =>
                AbilitySlotHelper.AttachAbilityToSlot(abilityUnit, blockingAbility, 0)),
            "occupied slot rejects ability attach");
        Check.That(abilityStore.Query<AbilityGrantedEvent>().Count == 1,
            "rejected ability attach emits no granted event");
        AbilityHelper.RemoveAbility(ability);
        Check.That(abilityStore.Query<AbilityRemovedEvent>().Count == 1
            && abilityStore.Query<AbilityRemovedEvent>().Entities.First().GetComponent<AbilityRemovedEvent>().unit == abilityUnit
            && abilityStore.Query<AbilityRemovedEvent>().Entities.First().GetComponent<AbilityRemovedEvent>().ability.Id == abilityId
            && abilityUnit.GetComponent<AbilitySlotContainer>().currentCount == 0,
            "public RemoveAbility on slotted ability emits removed event and releases slot");

        // 非槽位技能移除不广播槽位技能事件
        var nonSlotStore = new EntityStore();
        var nonSlotUnit = nonSlotStore.CreateEntity();
        var nonSlotAbility = AbilityHelper.CreateAbility("event-non-slot", 1, null, nonSlotStore);
        nonSlotAbility.AddComponent(new AbilityOwner(nonSlotUnit));
        AbilitySlotHelper.RemoveAllAbilities(nonSlotUnit);
        Check.That(nonSlotStore.Query<AbilityRemovedEvent>().Count == 0,
            "non-slot ability removal emits no slot ability event");
    }

    /// <summary>核心事件：单位入池/出池/复活事件与出生事件接线断言。</summary>
    private static void CoreEventUnitLifecycle()
    {
        var store = new EntityStore();
        var unit = store.CreateEntity(new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });
        Check.That(UnitHelper.RequestPool(unit), "unit enters pool");
        Check.That(store.Query<UnitPooledEvent>().Count == 1
            && store.Query<UnitPooledEvent>().Entities.First().GetComponent<UnitPooledEvent>().unit == unit,
            "pool entry emits pooled event");
        Check.That(UnitHelper.AcquirePooled(unit), "unit leaves pool");
        Check.That(store.Query<UnitUnpooledEvent>().Count == 1
            && store.Query<UnitUnpooledEvent>().Entities.First().GetComponent<UnitUnpooledEvent>().unit == unit,
            "pool exit emits unpooled event");

        var rebornUnit = store.CreateEntity(new UnitLifeState
        {
            isAlive = false,
            lifePhase = UnitLifecyclePhase.RebornPending,
            rebornTime = 0.1f
        });
        rebornUnit.AddComponent(new TimerTask
        {
            mode = TimerTaskMode.Once,
            interval = 0.1f,
            remaining = 0.1f,
            owner = rebornUnit,
            kind = TimerTaskKind.RebornWait,
            triggerCount = 0,
            maxTriggerCount = 1
        });
        var root = new SystemRoot(store);
        root.Add(new TimerTaskSystem());
        root.Update(new UpdateTick(0.05f, 0.05f));
        root.Update(new UpdateTick(0.05f, 0.10f));
        Check.That(store.Query<UnitRebornEvent>().Count == 1
            && store.Query<UnitRebornEvent>().Entities.First().GetComponent<UnitRebornEvent>().unit == rebornUnit,
            "reborn completion emits reborn event");

        // 单位销毁回收属性上的 Buff 也广播 Removed
        var disposeUnit = store.CreateEntity(new UnitLifeState
        {
            isAlive = false,
            lifePhase = UnitLifecyclePhase.Disposing
        });
        BuffHelper.ApplyBuff(store, disposeUnit, disposeUnit, new BuffSpec(
            buffId: "event-dispose-buff", icon: null, attrTypeId: AttributeHelper.Health,
            modifyType: ModifyType.Flat, value: 2f, duration: 5f, maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration, tickInterval: 0f, tickActionId: null,
            tags: BuffTag.None, tickValue: 0f, kind: BuffKind.Attribute));
        UnitHelper.CleanupFinalizeEntityDispose(disposeUnit);
        Check.That(store.Query<BuffRemovedEvent>().Entities.Any(e => e.GetComponent<BuffRemovedEvent>() is
            { reason: BuffRemoveReason.Removed, buffId: "event-dispose-buff" }),
            "unit dispose emits buff removed event");

        var createSource = CompilationTest.Read("War3Frame/Src/Systems/Native/UnitCreateNativeSystem.cs");
        Check.That(createSource.Contains("new UnitBornEvent") && createSource.Contains("GameplayEvents.Emit"),
            "native unit creation path emits born event");
        Check.That(EventTypeRegistry.Get<UnitBornEvent>() != 0 && EventTypeRegistry.Get<UnitRebornEvent>() != 0,
            "unit lifecycle events are registered");

        var asyncRejected = false;
        using (GameContext.EnterAsync())
        {
            try
            {
                GameplayEvents.Emit(store, new UnitPooledEvent { unit = unit }, unit, unit);
            }
            catch (InvalidOperationException)
            {
                asyncRejected = true;
            }
        }
        Check.That(asyncRejected && store.Query<UnitPooledEvent>().Count == 1,
            "GameplayEvents.Emit rejects Async context");
    }

    private static bool Throws<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (TException)
        {
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void PendingTaskCancelledByCastMove()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var ability = Ability(store, "backlog:cast", range: 100, castPoint: .1f);
        var root = new SystemRoot(store);
        root.Add(new CastRequestSystem());
        root.Add(new MoveToCastSystem());
        root.Add(new CastingSystem());
        root.Add(new ChannelingSystem());
        root.Add(new MoveSystem());
        root.Add(new MoveToTaskSystem());

        UnitHelper.MoveToTask(unit, 1000, 0, 10);
        Check.That(unit.TryGetComponent<MoveContinuation>(out var oldContinuation)
            && oldContinuation.kind == MoveContinuationKind.ExecuteTask, "fixture starts a move task");
        unit.AddComponent(new CastRequest { ability = ability, targetX = 2000 });
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(unit.TryGetComponent<MoveTaskState>(out var taskState)
            && taskState.cancelled && !taskState.completed, "the pending move task receives cancelled state");
        Check.That(unit.TryGetComponent<CastState>(out var cast) && cast.phase == CastPhase.MovingToCast,
            "the new out-of-range cast enters MovingToCast");
        Check.That(unit.TryGetComponent<MoveContinuation>(out var continuation)
            && continuation.kind == MoveContinuationKind.CastAbility && unit.HasComponent<MoveCommand>(),
            "the cast move command and continuation replace the old task");
    }

    /// <summary>新移动任务开始时不暴露上一个任务的终态，到达后正常完成。</summary>
    private static void NewTaskClearsOldState()
    {
        var store = new EntityStore();
        var unit = Caster(store);
        var root = new SystemRoot(store);
        root.Add(new MoveSystem());
        root.Add(new MoveToTaskSystem());

        UnitHelper.MoveToTask(unit, 0, 0, 10);
        root.Update(new UpdateTick(.1f, .1f));
        root.Update(new UpdateTick(.1f, .2f));
        Check.That(unit.TryGetComponent<MoveTaskState>(out var completed) && completed.completed,
            "the first task completes on arrival");

        UnitHelper.MoveToTask(unit, 1000, 0, 10);
        Check.That(!unit.HasComponent<MoveTaskState>(), "a new task does not expose the previous terminal state");

        unit.GetComponent<Position>().x = 1000;
        root.Update(new UpdateTick(.1f, .3f));
        root.Update(new UpdateTick(.1f, .4f));
        Check.That(unit.TryGetComponent<MoveTaskState>(out var next) && next.completed && !next.cancelled,
            "the new task completes on arrival");
    }

    /// <summary>玩家名称入口拒绝 null，且不留下脏标记。</summary>
    private static void SetNameRejectsNull()
    {
        var store = new EntityStore();
        var entity = store.CreateEntity();
        var player = new PlayerNative { index = 0, name = "old", getentity = entity };
        entity.AddComponent(player);

        var rejected = false;
        try
        {
            PlayerHelper.SetName(ref player, null!);
        }
        catch (ArgumentNullException)
        {
            rejected = true;
        }

        Check.That(rejected, "SetName rejects a null player name");
        Check.That(!entity.HasComponent<PlayerDirty>() && player.name == "old",
            "a rejected name does not mutate the player or add dirty flags");
    }

    /// <summary>原生同步遇到已经存在的 null 名称时不调用原生、清除 dirty 并继续。</summary>
    private static void SyncSkipsNullName()
    {
        var store = new EntityStore();
        var entity = store.CreateEntity();
        var player = new PlayerNative { index = 3, name = null!, getentity = entity };
        entity.AddComponent(player);
        entity.AddComponent(new PlayerDirty { flags = PlayerDirtyFlags.Name });

        var root = new SystemRoot(store);
        root.Add(new PlayerNativeSyncSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(!entity.IsNull && !entity.HasComponent<PlayerDirty>(),
            "null player name is skipped and its dirty flag is consumed");
    }

    /// <summary>特效入口拒绝 null、空和空白模型。</summary>
    private static void EffectHelperRejectsEmptyModel()
    {
        var rejected = 0;
        try { EffectHelper.CreatePosition(null!, 0, 0); } catch (ArgumentException) { rejected++; }
        try { EffectHelper.CreatePosition("  ", 0, 0); } catch (ArgumentException) { rejected++; }
        try { EffectHelper.CreateAttached(default, null!); } catch (ArgumentException) { rejected++; }

        Check.That(rejected == 3, "EffectHelper rejects null, empty and whitespace models before creating entities");
    }

    /// <summary>EffectNativeSystem 遇到无效模型时按零句柄回收，不调用原生并继续。</summary>
    private static void NativeRecyclesInvalidModel()
    {
        var store = new EntityStore();
        var invalid = store.CreateEntity(
            new EffectBase { model = null!, effectType = EffectType.Position },
            new Position(0, 0, 0));
        var alsoInvalid = store.CreateEntity(
            new EffectBase { model = "   ", effectType = EffectType.Position },
            new Position(0, 0, 0));

        var root = new SystemRoot(store);
        root.Add(new EffectNativeSystem());
        root.Update(new UpdateTick(.02f, .02f));

        Check.That(invalid.IsNull && alsoInvalid.IsNull,
            "effects with null or whitespace models are recycled through the zero-handle path");
    }

    /// <summary>owner 为空的 TimerTask 只回收计时组件，宿主实体与其它组件保留。</summary>
    private static void TimerEmptyOwnerKeepsHost()
    {
        var store = new EntityStore();
        var host = store.CreateEntity(new Position(1, 2, 3));
        host.AddComponent(new TimerTask
        {
            mode = TimerTaskMode.Once,
            interval = 0.1f,
            remaining = 0.1f,
            owner = default,
            kind = TimerTaskKind.CorpseCleanup,
            maxTriggerCount = 1
        });

        var root = new SystemRoot(store);
        root.Add(new TimerTaskSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(!host.IsNull && host.HasComponent<Position>(), "empty owner timer keeps its host entity");
        Check.That(!host.HasComponent<TimerTask>(), "empty owner timer removes only the TimerTask component");
    }

    /// <summary>owner 已删除的 TimerTask 只回收计时组件，宿主实体保留。</summary>
    private static void TimerDeletedOwnerKeepsHost()
    {
        var store = new EntityStore();
        var host = store.CreateEntity(new Position(4, 5, 6));
        var owner = store.CreateEntity();
        host.AddComponent(new TimerTask
        {
            mode = TimerTaskMode.Once,
            interval = 0.1f,
            remaining = 0.1f,
            owner = owner,
            kind = TimerTaskKind.RebornWait,
            maxTriggerCount = 1
        });
        owner.DeleteEntity();

        var root = new SystemRoot(store);
        root.Add(new TimerTaskSystem());
        root.Update(new UpdateTick(.05f, .05f));

        Check.That(!host.IsNull && host.HasComponent<Position>(), "deleted owner timer keeps its host entity");
        Check.That(!host.HasComponent<TimerTask>(), "deleted owner timer removes only the TimerTask component");

        var validHost = store.CreateEntity(new Position(7, 8, 9));
        validHost.AddComponent(new TimerTask
        {
            mode = TimerTaskMode.Once,
            interval = 0.1f,
            remaining = 0.1f,
            owner = validHost,
            kind = TimerTaskKind.BuffExpire,
            maxTriggerCount = 1
        });
        root.Update(new UpdateTick(.2f, .3f));

        Check.That(validHost.Tags.Has<BuffExpired>() && !validHost.HasComponent<TimerTask>(),
            "valid timer still fires and completes");
    }

    /// <summary>无输入时主 tick 投影只处理脏节点；War3Init 主循环每 tick 调用投影。</summary>
    private static void UiTickProjectionWithoutInput()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var context = new UIContext();
        var kit = new UIKit(context);
        try
        {
            kit.Add(new ProjectionPanel("p"));
            kit.Build();
            kit.Show("p");
            var panel = kit.Get<ProjectionPanel>("p")!;
            context.Root!.FlushLayout();
            var resolves = context.LayoutResolveCount;

            panel.Root.Position = new UIVec(0.4f, 0.4f);
            UIInput.ProjectAll();
            Check.That(context.LayoutResolveCount == resolves + 1,
                "main tick projection resolves dirty UI without any input");
            UIInput.ProjectAll();
            Check.That(context.LayoutResolveCount == resolves + 1,
                "clean projection does not resolve again");
            Check.That(CompilationTest.Read("War3Frame/initialization/War3Init.cs").Contains("UIInput.ProjectAll();"),
                "War3Init main tick calls UIInput.ProjectAll");
        }
        finally
        {
            kit.Destroy();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            UIInputQueue.Reset();
        }
    }

    /// <summary>复合控件子 Frame 原生父节点使用自身 Handle，而不是外层 parent。</summary>
    private static void UiChildNativeParent()
    {
        var previous = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        try
        {
            var button = new UIButton(777, "icon");
            Check.That(button.Icon != null && button.Icon.ParentHandle == button.Handle,
                "button icon uses button handle as native parent");

            var slot = new UISlot(777, 0, 0.04f);
            Check.That(slot.Icon.ParentHandle == slot.Handle && slot.CountText.ParentHandle == slot.Handle,
                "slot children use slot handle as native parent");

            var tooltip = new UITooltip(777);
            Check.That(tooltip.Title.ParentHandle == tooltip.Handle
                && tooltip.Description.ParentHandle == tooltip.Handle,
                "tooltip texts use tooltip handle as native parent");
        }
        finally
        {
            UIRuntime.NativeReady = previous;
        }
    }

    /// <summary>Async 上下文禁止直接进入 Sync；AsyncTick 推进 AsyncTime 并驱动 UI 投影。</summary>
    private static void AsyncContextAndTick()
    {
        var previousAsync = Game.AsyncTime;
        Game.AsyncTime = 0f;
        try
        {
            using (GameContext.EnterAsync())
            {
                Check.That(GameContext.IsAsync && !GameContext.IsSync, "async scope marks current context");
                var rejected = false;
                try
                {
                    using var _ = GameContext.EnterSync();
                }
                catch (InvalidOperationException)
                {
                    rejected = true;
                }
                Check.That(rejected, "async context cannot enter sync directly");
            }
            Check.That(GameContext.Current == GameContextKind.Neutral, "scope exit restores previous context");

            var first = GameContext.EnterAsync();
            var stale = first;
            first.Dispose();
            using (var second = GameContext.EnterAsync())
            {
                var staleRejected = false;
                try { stale.Dispose(); } catch (InvalidOperationException) { staleRejected = true; }
                Check.That(staleRejected, "a stale scope copy cannot pop a later same-level scope");
            }

            UIInputQueue.Reset();
            UIInput.ResetDispatch();
            UIHitRegistry.Reset();
            var context = new UIContext();
            var kit = new UIKit(context);
            try
            {
                kit.Add(new ProjectionPanel("p"));
                kit.Build();
                kit.Show("p");
                var panel = kit.Get<ProjectionPanel>("p")!;
                context.Root!.FlushLayout();
                var resolves = context.LayoutResolveCount;

                panel.Root.Position = new UIVec(0.4f, 0.4f);
                Game.AsyncTick(0.02f);
                Check.Near(Game.AsyncTime, 0.02, "async tick advances AsyncTime");
                Check.That(context.LayoutResolveCount == resolves + 1,
                    "async tick projects dirty UI without input");
                Game.AsyncTick(0.02f);
                Check.That(context.LayoutResolveCount == resolves + 1,
                    "clean async tick does not resolve again");
            }
            finally
            {
                kit.Destroy();
                UIInput.ResetDispatch();
                UIHitRegistry.Reset();
                UIInputQueue.Reset();
            }

            var source = CompilationTest.Read("War3Frame/initialization/War3Init.cs");
            var syncStart = source.IndexOf("internal static void SyncTick", StringComparison.Ordinal);
            var asyncStart = source.IndexOf("internal static void AsyncTick", StringComparison.Ordinal);
            Check.That(syncStart >= 0 && asyncStart > syncStart, "War3Init exposes sync and async tick methods");
            Check.That(!source.Substring(syncStart, asyncStart - syncStart).Contains("UIInput."),
                "sync tick does not touch UI input or projection");
            Check.That(source.Substring(asyncStart).Contains("UIInput.Pump(AsyncTime)")
                && source.Substring(asyncStart).Contains("UIInput.ProjectAll()"),
                "async tick drives UI input and projection with AsyncTime");
            Check.That(source.Contains("StartTimers(TICK_RATE, SyncTick, ASYNC_TICK_RATE, AsyncTick)"),
                "War3Init starts sync and async timers as a pair");
        }
        finally
        {
            Game.AsyncTime = previousAsync;
        }
    }

    /// <summary>Async 上下文拒绝同步 Store/写 Helper；允许同步消息入队，Sync 上下文不受限。</summary>
    private static void AsyncBoundaryGuards()
    {
        SyncHelper.ResetForTests();
        UISyncBridge.Reset();
        try
        {
            using (GameContext.EnterAsync())
            {
                var storeRejected = false;
                try { _ = Game.Store; } catch (InvalidOperationException) { storeRejected = true; }
                Check.That(storeRejected, "Async context cannot access Game.Store");

                var killRejected = false;
                try { UnitHelper.KillUnit(default); } catch (InvalidOperationException) { killRejected = true; }
                Check.That(killRejected, "Async context cannot call UnitHelper mutators");

                var itemRejected = false;
                try { ItemHelper.RequestDestroy(default); } catch (InvalidOperationException) { itemRejected = true; }
                Check.That(itemRejected, "Async context cannot call ItemHelper mutators");

                var playerRejected = false;
                try { PlayerHelper.SetName(ref UnsafePlayer, "x"); } catch (InvalidOperationException) { playerRejected = true; }
                Check.That(playerRejected, "Async context cannot call PlayerHelper setters");

                UISyncBridge.Send("guard:ui", "payload");
                AsyncHelper.Send("guard:async", "payload");
                Check.That(SyncHelper.PendingCount("guard:async") == 1, "Async may enqueue sync messages");
            }

            using (GameContext.EnterSync())
            {
                var store = Game.Store;
                Check.That(store != null, "Sync context may access Game.Store");
                var killSafe = UnitHelper.KillUnit(default);
                Check.That(!killSafe, "Sync context may call sync helpers");
            }
        }
        finally
        {
            SyncHelper.ResetForTests();
            UISyncBridge.Reset();
        }
    }

    private static PlayerNative UnsafePlayer;

    /// <summary>Async 不能直接调用 Root/SyncHelper/UISyncBridge 的同步入口；War3Init 先校验再置位。</summary>
    private static void SyncEntryGuardsInAsync()
    {
        var store = new EntityStore();
        var root = new TimedSystemRoot(store);
        using (GameContext.EnterAsync())
        {
            var rootRejected = false;
            try { _ = Game.Root; } catch (InvalidOperationException) { rootRejected = true; }
            Check.That(rootRejected, "Async cannot access Game.Root");

            var updateRejected = false;
            try { root.Update(new UpdateTick(.01f, .01f)); } catch (InvalidOperationException) { updateRejected = true; }
            Check.That(updateRejected, "Async cannot call TimedSystemRoot.Update");

            var dispatchRejected = false;
            try { SyncHelper.Dispatch("guard:dispatch", "x", null); } catch (InvalidOperationException) { dispatchRejected = true; }
            Check.That(dispatchRejected, "Async cannot call SyncHelper.Dispatch");

            var storeRejected = false;
            try { _ = SyncHelper.Store; } catch (InvalidOperationException) { storeRejected = true; }
            Check.That(storeRejected, "Async cannot access SyncHelper.Store");

            var decodeRejected = false;
            try { SyncHelper.TryDecodeEntity("e1:1:0", out _); } catch (InvalidOperationException) { decodeRejected = true; }
            Check.That(decodeRejected, "Async cannot decode sync entity tokens");

            var flushRejected = false;
            try { UISyncBridge.Flush(store); } catch (InvalidOperationException) { flushRejected = true; }
            Check.That(flushRejected, "Async cannot flush UI sync requests into Store");
        }

        var source = CompilationTest.Read("War3Frame/initialization/War3Init.cs");
        Check.That(source.IndexOf("GameContext.RequireSync();", StringComparison.Ordinal)
            < source.IndexOf("_war3Initialized = true;", StringComparison.Ordinal),
            "War3Init rejects Async before setting initialized flag");
        Check.That(source.Contains("_war3Initialized = false;"), "War3Init rolls back initialized flag on failure");
    }

    /// <summary>发送限流在队列清空后仍保留时间戳；SyncFlushSystem 每个 Sync tick 执行。</summary>
    private static void SyncFlushRateLimitPersists()
    {
        SyncHelper.ResetForTests();
        try
        {
            var sent = new List<string>();
            SyncHelper.SetTransportForTests((prefix, payload) => sent.Add(prefix + ":" + payload));
            AsyncHelper.Send("sync:limit", "a");
            SyncHelper.FlushDue(0f);
            Check.That(sent.Count == 1, "first message sends immediately");

            AsyncHelper.Send("sync:limit", "b");
            SyncHelper.FlushDue(0.04f);
            Check.That(sent.Count == 1, "empty-queue interval is not bypassed by immediate re-enqueue");
            SyncHelper.FlushDue(0.08f);
            Check.That(sent.Count == 2, "message sends after 0.07s interval");
        }
        finally
        {
            SyncHelper.ResetForTests();
        }

        var attr = typeof(SyncFlushSystem).GetCustomAttribute<SystemRegisterAttribute>();
        Check.That(attr is { SystemKind: SystemKind.Immediate, Order: 250 },
            "SyncFlushSystem runs every Sync tick via Immediate order 250");
    }

    /// <summary>Pressed 销毁当前根后，同批后续输入不能访问已销毁/空根。</summary>
    private static void UiInputBatchSurvivesDestroy()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var panel = new UIFrame(0);
        panel.Size = new UIVec(0.4f, 0.4f);
        panel.Position = new UIVec(0.5f, 0.5f);
        var button = new UIButton(0);
        button.Size = new UIVec(0.2f, 0.2f);
        button.Position = new UIVec(0.5f, 0.5f);
        panel.AddChild(button);
        panel.FlushLayout();
        UIInput.Root = panel;
        var fixtureHit = UILayout.Hit(panel, 0.5f, 0.5f, null);
        Check.That(fixtureHit.Winner == button, "fixture button wins hit");
        var pressed = 0;
        button.Pressed += _ => { pressed++; panel.Destroy(); };

        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftDown, 0.5f, 0.5f, 0));
        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftUp, 0.5f, 0.5f, 0));
        var threw = false;
        try { UIInput.Pump(0.1f); } catch { threw = true; }
        Check.That(!threw, "destroying root during callback does not throw on remaining batch inputs");
        Check.That(pressed == 1, "pressed callback ran once");
        Check.That(panel.IsDestroyed && button.IsDestroyed, "root and child are destroyed");
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
    }

    /// <summary>单个 Pressed 回调抛异常时后续松开仍被处理，捕获正常清理。</summary>
    private static void UiInputBatchSurvivesThrow()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var panel = new UIFrame(0);
        panel.Size = new UIVec(0.4f, 0.4f);
        panel.Position = new UIVec(0.5f, 0.5f);
        var button = new UIButton(0);
        button.Size = new UIVec(0.2f, 0.2f);
        button.Position = new UIVec(0.5f, 0.5f);
        panel.AddChild(button);
        panel.FlushLayout();
        UIInput.Root = panel;
        var released = 0;
        button.Pressed += _ => throw new InvalidOperationException("ui callback failure");
        button.Released += _ => released++;

        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftDown, 0.5f, 0.5f, 0));
        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftUp, 0.5f, 0.5f, 0));
        var threw = false;
        try { UIInput.Pump(0.1f); } catch { threw = true; }
        Check.That(!threw, "UI callback exception is caught in Async tick");
        Check.That(released == 1, "remaining release event is still dispatched");
        Check.That(UIInput.Capture == null, "capture is cleared after release");
        panel.Destroy();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
    }

    /// <summary>Resize 标记所有活动 UIContext 的根，而非只标记默认根。</summary>
    private static void UiResizeMarksAllContexts()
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
            kitA.Add(new ProjectionPanel("a"));
            kitB.Add(new ProjectionPanel("b"));
            kitA.Build();
            kitB.Build();
            kitA.Show("a");
            kitB.Show("b");
            contextA.Root!.FlushLayout();
            contextB.Root!.FlushLayout();
            var resolvesA = contextA.LayoutResolveCount;
            var resolvesB = contextB.LayoutResolveCount;

            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.Resize, 0, 0, 0));
            UIInput.ProjectAll();
            Check.That(contextA.LayoutResolveCount == resolvesA + 1
                && contextB.LayoutResolveCount == resolvesB + 1,
                "resize marks and resolves every active context root");
            Check.That(!UIInputQueue.ResizeDirty, "resize flag is consumed");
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

    /// <summary>双击判定使用输入自身时间，跨 0.3s 的积压点击不误判。</summary>
    private static void UiInputEventTimePreserved()
    {
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var panel = new UIFrame(0);
        panel.Size = new UIVec(0.4f, 0.4f);
        panel.Position = new UIVec(0.5f, 0.5f);
        var button = new UIButton(0);
        button.Size = new UIVec(0.2f, 0.2f);
        button.Position = new UIVec(0.5f, 0.5f);
        panel.AddChild(button);
        panel.FlushLayout();
        UIInput.Root = panel;
        var doubles = 0;
        button.DoublePressed += _ => doubles++;

        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftDown, 0.5f, 0.5f, 0, time: 0.1f));
        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftUp, 0.5f, 0.5f, 0, time: 0.1f));
        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftDown, 0.5f, 0.5f, 0, time: 0.5f));
        UIInputQueue.Enqueue(new UIRawInput(UIRawKind.LeftUp, 0.5f, 0.5f, 0, time: 0.5f));
        UIInput.Pump(0.6f);
        Check.That(doubles == 0, "clicks separated by more than 0.3s in one batch are not double clicks");
        panel.Destroy();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
    }

    /// <summary>同步前缀处理器可重复注册/注销后重注册；原生订阅单独记录且只调用一次。</summary>
    private static void SyncPrefixNativeRegistrationDeduped()
    {
        var source = CompilationTest.Read("War3Frame/Src/Core/Sync/SyncHelper.cs");
        Check.That(source.Contains("private static bool TryRegisterNativePrefix(string prefix)"),
            "native prefix registration has a single helper");
        Check.That(source.Contains("if (!_nativeRegistered.Add(prefix))")
            && source.Contains("HasNativeSyncRegistration && _nativeRegistered.Contains(prefix)"),
            "native subscription state is tracked separately from handler registration");

        SyncHelper.ResetForTests();
        try
        {
            var received = new List<string>();
            SyncHelper.Register("dedup:p", (_, data) => received.Add("a:" + data));
            SyncHelper.Register("dedup:p", (_, data) => received.Add("b:" + data));
            SyncHelper.Unregister("dedup:p");
            SyncHelper.Register("dedup:p", (_, data) => received.Add("c:" + data));
            SyncHelper.Dispatch("dedup:p", "x", null);
            Check.That(received.SequenceEqual(new[] { "c:x" }),
                "re-registering a prefix replaces the handler once without duplicate dispatch");
            Check.That(!SyncHelper.IsNativePrefixRegistered("dedup:p"),
                "non-native test environment does not record native prefix registration");
        }
        finally
        {
            SyncHelper.Unregister("dedup:p");
            SyncHelper.ResetForTests();
        }
    }

    /// <summary>Alpha/Text 只写 ECS 状态并排队，等下一次布局/投影再调用原生。</summary>
    private static void UiVisualPropertiesDeferred()
    {
        var source = CompilationTest.Read("War3Frame/Src/Core/UI/UIComponent.cs");
        Check.That(!source.Contains("FrameHelper.SetAlpha(Handle, value)"),
            "Alpha setter does not call native immediately");
        Check.That(!source.Contains("FrameHelper.SetText(Handle, value)"),
            "Text setter does not call native immediately");
        Check.That(source.Contains("_projectedAlpha") && source.Contains("_projectedText")
            && source.Contains("internal override void ProjectVisual()"),
            "visual properties compare against projected state during projection");

        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var panel = new UIFrame(0);
        var text = new UIText(0, "a");
        var area = new UITextArea(0, "b");
        panel.AddChild(text);
        panel.AddChild(area);
        panel.FlushLayout();
        Check.That(!UIContext.Default.LayoutDirty, "layout clean after initial flush");

        text.Text = "changed";
        Check.That(UIContext.Default.LayoutDirty, "UIText.Text queues deferred projection");
        panel.FlushLayout();
        area.Text = "changed";
        Check.That(UIContext.Default.LayoutDirty, "UITextArea.Text queues deferred projection");
        panel.FlushLayout();
        text.Alpha = 100;
        Check.That(UIContext.Default.LayoutDirty, "Alpha queues deferred projection");
        panel.FlushLayout();

        panel.Destroy();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        UIInputQueue.Reset();
    }

    /// <summary>UI 同步处理器异常不穿透 Root.Update，请求仍删除且后续请求继续处理。</summary>
    private static void UiSyncHandlerExceptionIsolated()
    {
        UISyncBridge.Reset();
        try
        {
            var calls = new List<string>();
            UISyncBridge.Consume("ui:throw", data =>
            {
                calls.Add(data);
                if (data == "bad")
                    throw new InvalidOperationException("remote payload failure");
            });

            var store = new EntityStore();
            var root = new SystemRoot(store);
            root.Add(new UISyncResolveSystem());
            var bad = store.CreateEntity(new UISyncRequest { Prefix = "ui:throw", Data = "bad" });
            var good = store.CreateEntity(new UISyncRequest { Prefix = "ui:throw", Data = "good" });

            var threw = false;
            try { root.Update(new UpdateTick(.01f, .01f)); }
            catch (InvalidOperationException) { threw = true; }

            Check.That(!threw, "UI sync handler exception does not escape Root.Update");
            Check.That(calls.SequenceEqual(new[] { "bad", "good" }), "subsequent UI request is still dispatched");
            Check.That(bad.IsNull && good.IsNull, "both UI requests are deleted");
        }
        finally
        {
            UISyncBridge.Reset();
        }
    }

    /// <summary>原生命令被外部覆盖后结束 ECS 移动；仍为 move 时保持。</summary>
    private static void NativeMoveOverrideCancelsEcsMove()
    {
        var store = new EntityStore();
        var overridden = Caster(store);
        overridden.AddComponent(new UnitNative { orderSynced = true, isMoveOrder = false });
        overridden.AddComponent(new MoveCommand
        {
            targetX = 1000f, targetY = 0f, arrivalDistance = 10f,
            orderType = MoveOrderType.Move, commandToken = 7, issued = true
        });
        overridden.AddComponent(new MoveExecutionState { commandToken = 7, hasStarted = true });
        overridden.AddTag<MovingTag>();

        var stillMoving = Caster(store, 0, 100);
        stillMoving.AddComponent(new UnitNative { orderSynced = true, isMoveOrder = true });
        stillMoving.AddComponent(new MoveCommand
        {
            targetX = 1000f, targetY = 100f, arrivalDistance = 10f,
            orderType = MoveOrderType.Move, commandToken = 8, issued = true
        });
        stillMoving.AddComponent(new MoveExecutionState { commandToken = 8, hasStarted = true });
        stillMoving.AddTag<MovingTag>();

        var root = new SystemRoot(store);
        root.Add(new MoveSystem());
        root.Update(new UpdateTick(.1f, .1f));

        Check.That(!overridden.HasComponent<MoveCommand>() && !overridden.HasComponent<MoveExecutionState>()
            && !overridden.Tags.Has<MovingTag>(), "native override clears ECS move state");
        Check.That(overridden.TryGetComponent<MoveOutcome>(out var outcome)
            && outcome.commandToken == 7 && outcome.outcome == MoveOutcomeType.Overridden,
            "native override emits Overridden outcome with original token");

        Check.That(stillMoving.HasComponent<MoveCommand>() && stillMoving.HasComponent<MoveExecutionState>()
            && stillMoving.Tags.Has<MovingTag>(), "still moving native order keeps ECS move state");
        Check.That(!stillMoving.HasComponent<MoveOutcome>(), "still moving produces no outcome");
    }

    /// <summary>模板注册表拒绝重复名称和空白名称，且不覆盖已有模板。</summary>
    private static void TemplateRegisterRejectsDuplicates()
    {
        const string unitName = "regression:dup-unit";
        UnitTemplate.Register(unitName, new DummyUnitTemplate());
        var unitDuplicate = false;
        try { UnitTemplate.Register(unitName, new DummyUnitTemplate()); }
        catch (InvalidOperationException) { unitDuplicate = true; }
        Check.That(unitDuplicate, "unit duplicate registration is rejected");
        Check.That(UnitTemplate.HasTemplate(unitName), "unit first template remains registered");

        const string itemName = "regression:dup-item";
        var firstItem = new DummyItemTemplate();
        ItemTemplate.Register(itemName, firstItem);
        var itemDuplicate = false;
        try { ItemTemplate.Register(itemName, new DummyItemTemplate()); }
        catch (InvalidOperationException) { itemDuplicate = true; }
        Check.That(itemDuplicate, "item duplicate registration is rejected");
        Check.That(ReferenceEquals(ItemTemplate.Get(itemName), firstItem), "item first template is preserved");

        const string abilityName = "regression:dup-ability";
        var firstAbility = new DummyAbilityTemplate();
        AbilityTemplate.Register(abilityName, firstAbility);
        var abilityDuplicate = false;
        try { AbilityTemplate.Register(abilityName, new DummyAbilityTemplate()); }
        catch (InvalidOperationException) { abilityDuplicate = true; }
        Check.That(abilityDuplicate, "ability duplicate registration is rejected");
        Check.That(ReferenceEquals(AbilityTemplate.Get(abilityName), firstAbility), "ability first template is preserved");

        var whitespaceRejected = 0;
        try { UnitTemplate.Register(" ", new DummyUnitTemplate()); } catch (ArgumentException) { whitespaceRejected++; }
        try { ItemTemplate.Register(" ", new DummyItemTemplate()); } catch (ArgumentException) { whitespaceRejected++; }
        try { AbilityTemplate.Register(" ", new DummyAbilityTemplate()); } catch (ArgumentException) { whitespaceRejected++; }
        Check.That(whitespaceRejected == 3, "blank template names are rejected");
    }

    private sealed class DummyUnitTemplate : IUnitTemplate
    {
        public void Configure(Entity entity) { }
    }

    private sealed class DummyItemTemplate : IItemTemplate
    {
        public void Configure(Entity entity) { }
    }

    private sealed class DummyAbilityTemplate : IAbilityTemplate
    {
        public void Configure(Entity entity, int level) { }
    }

    /// <summary>同步 tick 内入站同步消息先分发，再 Flush UI 请求并在同一 Root 更新中消费。</summary>
    private static void SyncInboundOrderWithUiRequest()
    {
        SyncHelper.ResetForTests();
        UISyncBridge.Reset();
        try
        {
            var order = new List<string>();
            UISyncBridge.Consume("order:ui", data => order.Add("ui:" + data));
            Check.That(UISyncBridge.BindConsumerForTests("order:ui"),
                "UI prefix can bind to SyncHelper inbound chain");

            var store = new EntityStore();
            var root = new SystemRoot(store);
            root.Add(new UISyncResolveSystem());

            SyncHelper.EnqueuePayload("order:ui", "a||b", null);
            SyncHelper.DispatchInbox();
            UISyncBridge.Flush(store);
            root.Update(new UpdateTick(.01f, .01f));

            Check.That(order.SequenceEqual(new[] { "ui:a", "ui:b" }),
                "UI sync messages dispatch into UISyncRequest and resolve in the same tick");
            Check.That(store.Query<UISyncRequest>().Count == 0, "UI requests are consumed and deleted");
        }
        finally
        {
            SyncHelper.Unregister("order:sync");
            SyncHelper.ResetForTests();
            UISyncBridge.Reset();
        }
    }

    /// <summary>原生同步回调只入队；Sync tick 按序分发并隔离单条异常。</summary>
    private static void SyncInboundQueueDispatch()
    {
        SyncHelper.ResetForTests();
        var received = new List<string>();
        SyncHelper.Register("sync:in", (_, data) =>
        {
            received.Add(data);
            if (data == "bad")
                throw new InvalidOperationException("handler failure");
        });
        try
        {
            SyncHelper.EnqueuePayload("sync:in", "a||bad||b||", null);
            Check.That(received.Count == 0, "native callback enqueue does not dispatch immediately");
            Check.That(SyncHelper.InboundCount == 3, "non-empty batch messages are queued");

            SyncHelper.DispatchInbox();
            Check.That(received.SequenceEqual(new[] { "a", "bad", "b" }),
                "sync tick dispatches inbound messages in order and isolates exceptions");
            Check.That(SyncHelper.InboundCount == 0, "inbound queue is drained");

            for (var i = 0; i < SyncHelper.MaxInboundMessages + 2; i++)
                SyncHelper.EnqueuePayload("sync:in", "m" + i, null);
            Check.That(SyncHelper.InboundCount == SyncHelper.MaxInboundMessages,
                "inbound queue is capped and drops oldest messages");
            SyncHelper.ResetForTests();

            var source = CompilationTest.Read("War3Frame/Src/Core/Sync/SyncHelper.cs");
            Check.That(source.Contains("EnqueuePayload(prefix, data, player)")
                && !source.Contains("DispatchPayload(prefix, data, player)"),
                "OnSyncReceived only enqueues inbound messages");
            Check.That(CompilationTest.Read("War3Frame/initialization/War3Init.cs")
                .Contains("SyncHelper.DispatchInbox();"),
                "SyncTick drains the inbound queue");
        }
        finally
        {
            SyncHelper.Unregister("sync:in");
            SyncHelper.ResetForTests();
        }
    }

    private sealed class ProjectionPanel : UIPanel
    {
        public ProjectionPanel(string name) : base(name)
        {
        }

        protected override void OnCreate(int parentFrame)
        {
            Root = new UIFrame(parentFrame);
            var button = new UIButton(Root.Handle);
            button.Size = new UIVec(0.1f, 0.1f);
            Root.AddChild(button);
        }

        public override void Refresh()
        {
        }
    }

    /// <summary>事件监听系统与 EventCleanupSystem 同节拍时先监听、再清理。</summary>
    private static void EventListenerBeforeCleanup()
    {
        var store = new EntityStore();
        var root = new TimedSystemRoot(store);
        root.Add(new TriggerSystem());
        root.Add(new EventCleanupSystem());

        var source = store.CreateEntity();
        var target = store.CreateEntity();
        var fired = 0;
        var actionId = TriggerActionRegistry.Register((_, _) => fired++);
        TriggerHelper.Register(store, b => b.OnEvent<DamageEvent>()
            .Then(new TriggerAction { actionId = actionId }));

        var evt = store.CreateEntity(
            new DamageEvent { source = source, target = target, finalDamage = 1f },
            new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = source,
                target = target
            });
        root.Update(new UpdateTick(.04f, .04f));

        Check.That(fired == 1, "event listener observes the event before cleanup");
        Check.That(evt.IsNull, "EventCleanupSystem removes the event in the same tick");
    }

    /// <summary>原生联盟标志映射与初始化快照写入 ECS，且不产生 dirty。</summary>
    private static void PlayerInitNativeAllianceSnapshot()
    {
        Check.That(PlayerAllianceState.FromNativeFlags(false, false, false, false, false, false, false) == 0,
            "native enemy maps to zero bits");
        Check.That(PlayerAllianceState.FromNativeFlags(true, false, false, false, false, false, false)
            == PlayerAllianceState.AllianceBitNeutral, "passive-only maps to neutral");
        Check.That(PlayerAllianceState.FromNativeFlags(true, false, false, true, true, true, true)
            == (PlayerAllianceState.AllianceBitBasic | PlayerAllianceState.AllianceBitVision
                | PlayerAllianceState.AllianceBitControl | PlayerAllianceState.AllianceBitFullControl),
            "ally flags map to basic and shared flags");

        var store = new EntityStore();
        var players = new PlayerNative[3];
        for (var i = 0; i < players.Length; i++)
        {
            var entity = store.CreateEntity();
            players[i] = new PlayerNative { index = i, getentity = entity };
            entity.AddComponent(players[i]);
        }

        var snapshot = new byte[3][];
        snapshot[0] =
        [
            PlayerAllianceState.AllianceBitBasic,
            PlayerAllianceState.AllianceBitBasic | PlayerAllianceState.AllianceBitVision,
            PlayerAllianceState.AllianceBitNeutral
        ];
        snapshot[1] =
        [
            PlayerAllianceState.AllianceBitBasic | PlayerAllianceState.AllianceBitVision,
            PlayerAllianceState.AllianceBitBasic,
            0
        ];
        snapshot[2] =
        [
            PlayerAllianceState.AllianceBitNeutral,
            0,
            PlayerAllianceState.AllianceBitBasic
        ];

        PlayerHelper.InitializePlayers(ref players, snapshot);
        Check.That(PlayerHelper.GetRelation(players[0], players[1]) == PlayerTeamState.Allie,
            "snapshot ally pair is preserved");
        Check.That(PlayerHelper.GetRelation(players[0], players[2]) == PlayerTeamState.Neutral,
            "snapshot neutral pair is preserved");
        Check.That(PlayerHelper.GetRelation(players[1], players[2]) == PlayerTeamState.Enemy,
            "snapshot enemy pair is preserved");

        var state = players[0].getentity.GetComponent<PlayerAllianceState>();
        Check.That((state.bits[1] & PlayerAllianceState.AllianceBitVision) != 0,
            "snapshot copies shared vision bit");
        Check.That(state.dirty.All(value => value == 0), "snapshot initialization leaves dirty flags clear");
        Check.That(!players[0].getentity.HasComponent<PlayerDirty>(), "snapshot initialization adds no dirty component");
    }

    /// <summary>EffectNativeSystem 每轮清空删除列表，不保留历史实体引用。</summary>
    private static void EffectNativeDeleteListCleared()
    {
        var store = new EntityStore();
        var root = new SystemRoot(store);
        var system = new EffectNativeSystem();
        root.Add(system);
        var field = typeof(EffectNativeSystem).GetField("_toDelete", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var deleted = (List<Entity>)field.GetValue(system)!;

        for (var round = 0; round < 2; round++)
        {
            var invalid = store.CreateEntity(
                new EffectBase { model = null!, effectType = EffectType.Position },
                new Position(0, 0, 0));
            root.Update(new UpdateTick(.02f, .02f * (round + 1)));
            Check.That(invalid.IsNull, "invalid effect is recycled");
            Check.That(deleted.Count == 1, "delete list holds only the current update's deletions");
        }
        root.Update(new UpdateTick(.02f, .1f));
        Check.That(deleted.Count == 0, "EffectNativeSystem clears the delete list on the next update");
    }

    /// <summary>FrameHelper 不公开规约禁止的 SetPriority 原生命令入口。</summary>
    private static void FrameHelperHasNoPriority()
    {
        Check.That(typeof(FrameHelper).GetMethod("SetPriority",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance) == null,
            "FrameHelper does not expose SetPriority");
    }

    /// <summary>TriggerSpecBuilder 必须显式声明事件范围；OnAnyEvent 仍可注册全局规则。</summary>
    private static void TriggerBuilderRequiresEvent()
    {
        var store = new EntityStore();
        var rejected = false;
        try
        {
            TriggerHelper.Register(store, b => b.Then(TriggerActions.Move(1f, 1f)));
        }
        catch (InvalidOperationException)
        {
            rejected = true;
        }
        Check.That(rejected, "builder without OnEvent/OnAnyEvent is rejected");
        Check.That(store.Query<TriggerSpec>().Count == 0, "rejected builder creates no rule entity");

        TriggerHelper.Register(store, b => b.OnAnyEvent().Then(TriggerActions.Move(1f, 1f)));
        var ruleCount = 0;
        var eventTypeId = -1;
        store.Query<TriggerSpec>().ForEachEntity((ref TriggerSpec spec, Entity _) =>
        {
            ruleCount++;
            eventTypeId = spec.eventTypeId;
        });
        Check.That(ruleCount == 1 && eventTypeId == 0, "OnAnyEvent registers a universal rule");
    }

    /// <summary>创建无原生句柄的隔离游戏实体。</summary>
    /// <summary>本地按键事件携带键码、原始键码、玩家与事件时间派发到默认上下文。</summary>
    private static void UiKeyDownDispatchesLocal()
    {
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var panel = new UIFrame(0);
        UIInput.Root = panel;
        var down = new List<UIKeyEvent>();
        var up = new List<UIKeyEvent>();
        Action<UIKeyEvent> onDown = e => down.Add(e);
        Action<UIKeyEvent> onUp = e => up.Add(e);
        UIInput.KeyDown += onDown;
        UIInput.KeyUp += onUp;
        try
        {
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.A, time: 0.25f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.A, time: 0.4f));
            UIInput.Pump(0.5f);

            Check.That(down.Count == 1 && up.Count == 1, "key down/up each dispatch once");
            Check.That(down[0].Key == UIKey.A && down[0].RawKeyCode == 65 && down[0].PlayerIndex == 0,
                "key down carries A and player 0");
            Check.Near(down[0].Time, 0.25, "key down keeps event time");
            Check.Near(up[0].Time, 0.4, "key up keeps event time");
        }
        finally
        {
            UIInput.KeyDown -= onDown;
            UIInput.KeyUp -= onUp;
            panel.Destroy();
            UIInput.ResetDispatch();
            UIInputQueue.Reset();
            UIHitRegistry.Reset();
            UIRuntime.NativeReady = previousNative;
        }
    }

    /// <summary>非本地玩家的按键输入被丢弃，本地输入仍正常派发。</summary>
    private static void UiKeyInputFiltersRemote()
    {
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var panel = new UIFrame(0);
        UIInput.Root = panel;
        var keys = new List<UIKey>();
        Action<UIKeyEvent> onDown = e => keys.Add(e.Key);
        UIInput.KeyDown += onDown;
        try
        {
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 1, key: (int)UIKey.B, time: 0.1f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.C, time: 0.2f));
            UIInput.Pump(0.3f);

            Check.That(keys.Count == 1 && keys[0] == UIKey.C, "remote player key is dropped and local key dispatched");
        }
        finally
        {
            UIInput.KeyDown -= onDown;
            panel.Destroy();
            UIInput.ResetDispatch();
            UIInputQueue.Reset();
            UIHitRegistry.Reset();
            UIRuntime.NativeReady = previousNative;
        }
    }

    /// <summary>按键回调异常不中断同批后续输入。</summary>
    private static void UiKeyBatchSurvivesThrow()
    {
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var panel = new UIFrame(0);
        UIInput.Root = panel;
        var upKeys = new List<UIKey>();
        Action<UIKeyEvent> onDown = _ => throw new InvalidOperationException("key callback failure");
        Action<UIKeyEvent> onUp = e => upKeys.Add(e.Key);
        UIInput.KeyDown += onDown;
        UIInput.KeyUp += onUp;
        var threw = false;
        try
        {
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.Q, time: 0.1f));
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyUp, 0, 0, 0, key: (int)UIKey.Q, time: 0.2f));
            try { UIInput.Pump(0.3f); } catch { threw = true; }

            Check.That(!threw, "key callback exception is caught in Async tick");
            Check.That(upKeys.Count == 1 && upKeys[0] == UIKey.Q, "subsequent key up is still dispatched");
        }
        finally
        {
            UIInput.KeyDown -= onDown;
            UIInput.KeyUp -= onUp;
            panel.Destroy();
            UIInput.ResetDispatch();
            UIInputQueue.Reset();
            UIHitRegistry.Reset();
            UIRuntime.NativeReady = previousNative;
        }
    }

    /// <summary>无输入根时按键输入被丢弃，不积压到后来设置的根。</summary>
    private static void UiKeyWithoutRootDropped()
    {
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        UIInputQueue.Reset();
        UIInput.ResetDispatch();
        UIHitRegistry.Reset();
        var keys = new List<UIKey>();
        Action<UIKeyEvent> onDown = e => keys.Add(e.Key);
        UIInput.KeyDown += onDown;
        var panel = new UIFrame(0);
        try
        {
            UIInputQueue.Enqueue(new UIRawInput(UIRawKind.KeyDown, 0, 0, 0, key: (int)UIKey.E, time: 0.1f));
            UIInput.Pump(0.2f);
            UIInput.Root = panel;
            UIInput.Pump(0.3f);

            Check.That(keys.Count == 0, "key queued without root is dropped before root is set");
        }
        finally
        {
            UIInput.KeyDown -= onDown;
            panel.Destroy();
            UIInput.ResetDispatch();
            UIInputQueue.Reset();
            UIHitRegistry.Reset();
            UIRuntime.NativeReady = previousNative;
        }
    }

    /// <summary>UIKey 枚举与注册键码表均为 xlik 的 94 键且一致。</summary>
    private static void UiKeyTableMatchesXlik()
    {
        var field = typeof(UIInput).GetField("KeyCodes", BindingFlags.NonPublic | BindingFlags.Static)!;
        var codes = (int[])field.GetValue(null)!;
        var enumValues = Enum.GetValues<UIKey>().Select(v => (int)v).ToArray();

        Check.That(codes.Length == 94 && codes.Distinct().Count() == 94, "registered key table has 94 distinct keys");
        Check.That(enumValues.Length == 94 && enumValues.Distinct().Count() == 94, "UIKey exposes 94 distinct keys");
        Check.That(codes.Order().SequenceEqual(enumValues.Order()), "UIKey values match registered key table");
        Check.That(codes.Contains((int)UIKey.A) && codes.Contains((int)UIKey.F1)
            && codes.Contains((int)UIKey.Tilde) && codes.Contains((int)UIKey.NumpadAdd)
            && codes.Contains((int)UIKey.Control) && codes.Contains((int)UIKey.Space),
            "named keys cover letters, function keys, symbols, numpad and modifiers");
    }

    /// <summary>按键走事件驱动：trigger action 内用字符串函数名版 DzTriggerRegisterKeyEvent 注册，回调过滤后入队。</summary>
    private static void UiKeyEventRegistrationPath()
    {
        var source = CompilationTest.Read("War3Frame/Src/Core/UI/UIInput.cs");
        Check.That(!source.Contains("DzApi.DzTriggerRegisterKeyEventByCode("),
            "keyboard input never calls ByCode native api");
        Check.That(source.Contains("DzApi.DzTriggerRegisterKeyEvent(keyTrigger, key, 1, false, downName)")
            && source.Contains("DzApi.DzTriggerRegisterKeyEvent(keyTrigger, key, 0, false, upName)"),
            "press and release register via string function-name api");
        Check.That(source.Contains("JassApi.TriggerAddAction(bootstrap")
            && source.Contains("JassApi.TriggerExecute(bootstrap)"),
            "key registration runs inside a JASS trigger action");
        Check.That(source.Contains("War3.GetOrCreateNamedCodeName(KeyDownCallback)")
            && source.Contains("War3.GetOrCreateNamedCodeName(KeyUpCallback)"),
            "key callbacks use shared named JASS functions");
        Check.That(source.Contains("if (!DzApi.DzIsWindowActive() || DzApi.DzIsChatBoxOpen()) return;")
            && source.Contains("var key = DzApi.DzGetTriggerKey();"),
            "native key callback filters inactive window/open chat and reads trigger key");
        Check.That(source.Contains("HasNative(\"DzTriggerRegisterKeyEvent\")")
            && source.Contains("HasNative(\"DzGetTriggerKey\")")
            && source.Contains("HasNative(\"DzGetTriggerKeyPlayer\")")
            && source.Contains("HasNative(\"DzIsWindowActive\")")
            && source.Contains("HasNative(\"DzIsChatBoxOpen\")"),
            "key event probes required native functions");
        Check.That(!source.Contains("PollKeys"), "keyboard polling loop is removed");
    }

    /// <summary>指针/移动/滚轮/缩放与键盘一致：字符串函数名版注册、sync=false、trigger action 上下文，不使用 ByCode。</summary>
    private static void UiPointerEventRegistrationPath()
    {
        var source = CompilationTest.Read("War3Frame/Src/Core/UI/UIInput.cs");
        Check.That(!source.Contains("DzApi.DzTriggerRegisterMouseEventByCode(")
            && !source.Contains("DzApi.DzTriggerRegisterMouseMoveEventByCode(")
            && !source.Contains("DzApi.DzTriggerRegisterMouseWheelEventByCode(")
            && !source.Contains("DzApi.DzTriggerRegisterWindowResizeEventByCode("),
            "pointer events never use ByCode native registration");
        Check.That(source.Contains("DzApi.DzTriggerRegisterMouseEvent(trigger, button, down ? 1 : 0, false, name)")
            && source.Contains("DzApi.DzTriggerRegisterMouseMoveEvent(move, false, moveName)")
            && source.Contains("DzApi.DzTriggerRegisterMouseWheelEvent(wheel, false, wheelName)")
            && source.Contains("DzApi.DzTriggerRegisterWindowResizeEvent(resize, false, resizeName)"),
            "pointer events register via string function-name api with sync=false");
        Check.That(source.Contains("RegisterPointerEvents(")
            && source.Contains("TryGetNamedCallback(MouseMoveCallback"),
            "pointer registration uses shared named callbacks");
    }

    /// <summary>原生未就绪时 IsKeyDown 安全返回 false。</summary>
    private static void UiKeyPollingWithoutNative()
    {
        var previousNative = UIRuntime.NativeReady;
        UIRuntime.NativeReady = false;
        try
        {
            Check.That(!UIInput.IsKeyDown(UIKey.A), "UIKey polling returns false without native");
            Check.That(!UIInput.IsKeyDown(65), "raw code polling returns false without native");
        }
        finally
        {
            UIRuntime.NativeReady = previousNative;
        }
    }

    /// <summary>同步文本/数值解码容错：畸形输入返回空数组/0 且不抛异常；合法输入结果不变。</summary>
    private static void SyncDecodeValidation()
    {
        Check.That(!SyncHelper.TryDecode(null, out _), "null text is rejected");
        Check.That(!SyncHelper.TryDecode("", out _), "empty text is rejected");
        Check.That(!SyncHelper.TryDecode("|", out _), "separator-only text is rejected");
        Check.That(!SyncHelper.TryDecode("a|", out _), "trailing empty field is rejected");
        Check.That(!SyncHelper.TryDecode("|a", out _), "leading empty field is rejected");
        Check.That(!SyncHelper.TryDecode("a||b", out _), "middle empty field is rejected");
        Check.That(SyncHelper.TryDecode("use|a3|b7", out var fields)
            && fields.Length == 3 && fields[0] == "use" && fields[1] == "a3" && fields[2] == "b7",
            "valid fields decode unchanged");
        Check.That(SyncHelper.TryDecode("open", out var single) && single.Length == 1 && single[0] == "open",
            "single-field message is valid");

        var threw = false;
        string[] decoded = [];
        try { decoded = SyncHelper.Decode("a|"); } catch { threw = true; }
        Check.That(!threw && decoded.Length == 0, "malformed text returns empty fields without throwing");
        threw = false;
        string[] decodedNull = [];
        try { decodedNull = SyncHelper.Decode(null!); } catch { threw = true; }
        Check.That(!threw && decodedNull.Length == 0, "null text returns empty fields without throwing");
        Check.That(SyncHelper.Decode("use|a3").Length == 2, "valid Decode keeps fields");

        threw = false;
        var badFloat = -1f;
        try { badFloat = SyncHelper.DecodeFloat("bad"); } catch { threw = true; }
        Check.That(!threw && badFloat == 0f, "malformed float returns 0 without throwing");
        Check.Near(SyncHelper.DecodeFloat("123"), 12.3f, "valid float decode unchanged");

        Check.That(SyncHelper.TryDecodeInt("-15", out var intValue) && intValue == -15,
            "try-decode int parses valid value");
        Check.That(!SyncHelper.TryDecodeInt("bad", out _) && !SyncHelper.TryDecodeInt(null, out _),
            "try-decode int rejects invalid inputs");
    }

    /// <summary>入站路径丢弃含空字段的畸形单条消息且不调用处理器；合法消息照常分发。</summary>
    private static void SyncMalformedMessageDropped()
    {
        SyncHelper.ResetForTests();
        try
        {
            var received = new List<string>();
            SyncHelper.Register("sync:message-shape", (_, data) => received.Add(data));

            SyncHelper.Dispatch("sync:message-shape", "a|", null);
            SyncHelper.Dispatch("sync:message-shape", "|a", null);
            SyncHelper.Dispatch("sync:message-shape", "ok", null);
            SyncHelper.Dispatch("sync:message-shape", "use|a", null);
            Check.That(received.Count == 2 && received[0] == "ok" && received[1] == "use|a",
                "malformed direct dispatch is dropped and valid messages still arrive");

            SyncHelper.DispatchPayload("sync:message-shape", "x||a|", null);
            Check.That(received.Count == 3 && received[2] == "x",
                "malformed batch segment is dropped and valid segment arrives");

            var queued = 0;
            SyncHelper.Register("sync:message-shape-q", (_, _) => queued++);
            SyncHelper.EnqueuePayload("sync:message-shape-q", "ok|||a|", null);
            SyncHelper.DispatchInbox();
            Check.That(queued == 1, "malformed queued message is dropped before dispatch");
        }
        finally
        {
            SyncHelper.Unregister("sync:message-shape");
            SyncHelper.Unregister("sync:message-shape-q");
            SyncHelper.ResetForTests();
        }
    }

    /// <summary>原生创建路径的 0 句柄防护：UI 输入、事件桥、同步初始化、预置枚举、计时器均存在跳过/降级/抛异常分支。</summary>
    private static void NativeZeroHandleCreationPaths()
    {
        var ui = CompilationTest.Read("War3Frame/Src/Core/UI/UIInput.cs");
        Check.That(ui.Contains("private static JTrigger? TryCreateTrigger(string label)")
            && ui.Contains("if (trigger.Handle != 0)")
            && ui.Contains("trigger 失败（0 句柄），已跳过"),
            "UIInput skips input trigger registration when CreateTrigger returns 0");

        var bridge = CompilationTest.Read("War3Frame/initialization/War3Init/NativePlayerEventBridge.cs");
        Check.That(bridge.Contains("if (trigger.Handle == 0)")
            && bridge.Contains("if (condition.Handle == 0)")
            && bridge.Contains("JassApi.DestroyTrigger(trigger)"),
            "event bridge skips registration when trigger or condition handle is 0");

        var sync = CompilationTest.Read("War3Frame/Src/Core/Sync/SyncHelper.cs");
        Check.That(sync.Contains("if (_syncTrigger.Handle == 0)")
            && sync.Contains("if (UIRuntime.NativeReady && !_initialized)"),
            "sync initialize degrades to local handlers when trigger handle is 0");

        var adoption = CompilationTest.Read("War3Frame/Src/Systems/Native/PresetEntityAdoption.cs");
        Check.That(adoption.Contains("if (world.Handle == 0)")
            && adoption.Contains("if (group.Handle != 0)")
            && adoption.Contains("Console.WriteLine(\"[War3Frame] 获取世界边界失败（0 句柄）"),
            "preset adoption skips world/group enumeration and destruction for 0 handles");

        var bootstrap = CompilationTest.Read("War3Frame/Src/Systems/Native/War3NativeBootstrap.cs");
        Check.That(bootstrap.Contains("if (syncTimer == 0)")
            && bootstrap.Contains("if (asyncTimer == 0)")
            && bootstrap.Contains("if (timer == 0)"),
            "timer bootstrap rejects 0 handles instead of calling TimerStart");
    }

    /// <summary>同步 trigger 创建失败并降级后，Register 仍可登记本地处理器并 Dispatch。</summary>
    private static void SyncRegisterAfterTriggerFailure()
    {
        var triggerField = typeof(SyncHelper).GetField("_syncTrigger", BindingFlags.NonPublic | BindingFlags.Static)!;
        var initializedField = typeof(SyncHelper).GetField("_initialized", BindingFlags.NonPublic | BindingFlags.Static)!;
        var originalTrigger = triggerField.GetValue(null);
        var originalInitialized = (bool)initializedField.GetValue(null)!;
        var previousNative = UIRuntime.NativeReady;
        try
        {
            triggerField.SetValue(null, null);
            initializedField.SetValue(null, true);
            UIRuntime.NativeReady = true;

            var called = false;
            SyncHelper.Register("sync:zero-trigger", (_, _) => called = true);
            SyncHelper.Dispatch("sync:zero-trigger", "ok", null);
            Check.That(called, "local handler still registers and dispatches when sync trigger is unavailable");
        }
        finally
        {
            SyncHelper.Unregister("sync:zero-trigger");
            triggerField.SetValue(null, originalTrigger);
            initializedField.SetValue(null, originalInitialized);
            UIRuntime.NativeReady = previousNative;
            SyncHelper.ResetForTests();
        }
    }

    /// <summary>范围查询的施法者规则在所有参数组合下一致：默认/自定义筛选排除，仅 Self 保留。</summary>
    private static void TargetCasterExcludedUnlessSelf()
    {
        GroupHelper.Grid.Clear();
        const string custom = "target-caster-custom";
        try
        {
            var store = new EntityStore();
            var source = store.CreateEntity(new Position(0, 0, 0));
            var near = store.CreateEntity(new Position(10, 0, 0));
            var root = new SystemRoot(store);
            root.Add(new SpatialGridSystem());
            root.Update(new UpdateTick(.04f, .04f));
            TargetFilterRegistry.Register(custom, (_, _) => true);

            var defaults = GroupHelper.FindInCircle(source, 0, 0, 20);
            Check.That(defaults.Count == 1 && defaults.Contains(near) && !defaults.Contains(source),
                "default query excludes the caster");

            var customResult = GroupHelper.FindInCircle(source, 0, 0, 20, TargetFilter.None, custom);
            Check.That(customResult.Count == 1 && customResult.Contains(near) && !customResult.Contains(source),
                "custom filter keeps the same caster rule");

            var selfResult = GroupHelper.FindInCircle(source, 0, 0, 20, TargetFilter.Self);
            Check.That(selfResult.Count == 1 && selfResult.Contains(source),
                "TargetFilter.Self keeps the caster");
        }
        finally
        {
            TargetFilterRegistry.Unregister(custom);
            GroupHelper.Grid.Clear();
        }
    }

    private static Entity Caster(EntityStore store, float x = 0, float y = 0)
        => store.CreateEntity(new Position(x, y, 0),
            new UnitLifeState { isAlive = true, lifePhase = UnitLifecyclePhase.Alive });

    /// <summary>创建无归属的基础技能实体。</summary>
    private static Entity Ability(EntityStore store, string name, float range, float castPoint)
    {
        var ability = store.CreateEntity();
        AbilitySpecBuilder.Create(name)
            .BaseValue(AbilityHelper.Range, range)
            .CastPoint(castPoint)
            .BuildTo(ability, 1);
        return ability;
    }
}
