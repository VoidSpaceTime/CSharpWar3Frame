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
    }

    /// <summary>超距施法覆盖待决移动任务时，旧任务必须得到取消终态，新施法状态保留。</summary>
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
