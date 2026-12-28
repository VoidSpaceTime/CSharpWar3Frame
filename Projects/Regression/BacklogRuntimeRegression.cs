using System.Reflection;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Src.Systems;
using War3Frame.Src.Systems.Time;
using War3Frame.Src.Systems.Unit;
using War3Frame.Systems;
using War3Frame.Systems.Native;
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
