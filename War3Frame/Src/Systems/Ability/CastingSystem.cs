using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>
/// 施法请求处理系统，负责处理玩家或 AI 的施法意图。
/// </summary>
[SystemRegister(SystemKind.Immediate, 3)]
public class CastRequestSystem : QuerySystem<CastRequest, Position>
{
    private readonly List<(Entity unit, CastRequest request, Position position)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref CastRequest request, ref Position pos, Entity unit) =>
        {
            _pending.Add((unit, request, pos));
        });

        foreach (var pending in _pending)
            Process(pending.unit, pending.request, pending.position);
    }

    /// <summary>
    /// 在请求查询结束后校验并启动施法，避免查询期间执行结构变更。
    /// </summary>
    private static void Process(Entity unit, CastRequest request, Position pos)
    {
        var ability = request.ability;
        if (ability.IsNull || !ability.TryGetComponent<AbilityBase>(out var abilityBase)
            || UnitHelper.IsDead(unit)
            || !IsValidItemCast(unit, request)
            || !IsAbilityOwnedBy(unit, request)
            || abilityBase.state != AbilityState.Ready
            || !AbilityCostHelper.CheckCost(unit, ability)
            || !ControlHelper.CanCast(unit))
        {
            // 无效请求直接丢弃，不影响当前施法。
            unit.RemoveComponent<CastRequest>();
            return;
        }

        // 新的有效请求打断当前施法（War3 新命令语义），避免旧技能卡在非 Ready 状态。
        // 先清除空闲期残留的打断意图，避免旧标签立即打断本次新施法。
        unit.RemoveTag<CastInterruptedTag>();
        // 无施法时残留的移动链深不属于本次施法，避免污染后续走位取消事件。
        if (!unit.HasComponent<CastState>())
            unit.RemoveComponent<MoveChainDepth>();

        if (unit.TryGetComponent<CastState>(out var current))
        {
            // 替换打断继承新请求链深，同时消费同帧挂起的触发打断链深。
            CastInterruption.End(unit, current, CastingSystem.ConsumeInterruptDepth(unit, request.chainDepth));
            abilityBase = ability.GetComponent<AbilityBase>();
        }
        else
        {
            unit.RemoveComponent<CastInterruptDepth>();
            unit.RemoveComponent<PendingCastInterrupt>();
            unit.RemoveComponent<MoveChainDepth>();
        }

        // 自身目标技能（Self）始终以施法者为目标（忽略调用方传入的其他单位），且原地施放不走位。
        if (abilityBase.targetType == AbilityTargetType.Self)
            request.targetUnit = unit;

        var targetX = request.targetX;
        var targetY = request.targetY;
        if (!request.targetUnit.IsNull && request.targetUnit.TryGetComponent<Position>(out var targetPos))
        {
            targetX = targetPos.x;
            targetY = targetPos.y;
        }

        var castRange = AbilityHelper.GetCastRange(ability);
        if (IsInRange(pos.x, pos.y, targetX, targetY, castRange))
        {
            ability.AddComponent(new AbilityTriggerInfo { triggerType = AbilityTriggerType.ActiveCast });
            StartCasting(unit, request, abilityBase, targetX, targetY);
        }
        else
        {
            UnitHelper.CancelPendingMoveTask(unit);
            var commandToken = War3Frame.Src.Systems.Unit.MoveSystem.NextCommandToken();
            unit.AddComponent(new CastState
            {
                phase = CastPhase.MovingToCast,
                ability = ability,
                targetUnit = request.targetUnit,
                targetX = targetX,
                targetY = targetY,
                timer = 0f,
                effectCommitted = false,
                itemOrigin = request.itemOrigin,
                hasUnitTarget = !request.targetUnit.IsNull,
                chainDepth = request.chainDepth
            });
            unit.AddComponent(new MoveCommand
            {
                targetX = targetX,
                targetY = targetY,
                arrivalDistance = castRange * 0.9f,
                reason = MoveReason.CastingAbility,
                orderType = MoveOrderType.Move,
                commandToken = commandToken,
                issued = false
            });
            unit.AddComponent(new MoveContinuation
            {
                kind = MoveContinuationKind.CastAbility,
                ability = ability,
                targetUnit = request.targetUnit,
                targetX = request.targetX,
                targetY = request.targetY,
                commandToken = commandToken
            });
        }

        GameplayEvents.Emit(unit.Store, new CastStartedEvent
        {
            caster = unit,
            ability = request.ability,
            targetUnit = request.targetUnit,
            targetX = targetX,
            targetY = targetY
        }, unit, request.targetUnit.IsNull ? unit : request.targetUnit, request.chainDepth);
        unit.RemoveComponent<CastRequest>();
    }

    /// <summary>
    /// 开始施法流程，只进入前摇状态，不扣除资源。
    /// </summary>
    private static void StartCasting(Entity unit, CastRequest request, AbilityBase abilityBase, float targetX, float targetY)
    {
        var castTime = AbilityHelper.GetCastTime(request.ability);

        unit.AddComponent(new CastState
        {
            phase = CastPhase.Casting,
            ability = request.ability,
            targetUnit = request.targetUnit,
            targetX = targetX,
            targetY = targetY,
            timer = castTime,
            effectCommitted = false,
            itemOrigin = request.itemOrigin,
            hasUnitTarget = !request.targetUnit.IsNull,
            chainDepth = request.chainDepth
        });

        request.ability.AddComponent(new AbilityFlowNodeInfo
        {
            nodeType = AbilityFlowNodeType.Cast
        });

        abilityBase.state = AbilityState.Casting;
        request.ability.AddComponent(abilityBase);
    }

    /// <summary>
    /// 非物品技能若登记了 owner，则只能由 owner 发起施法；无 owner 的共享技能保持可施放。
    /// </summary>
    private static bool IsAbilityOwnedBy(Entity unit, CastRequest request)
    {
        return !request.ability.TryGetComponent<AbilityOwner>(out var owner) || owner.owner == unit;
    }

    /// <summary>
    /// Item 来源请求在消费时重新校验 owner、Item Link 和删除等待状态。
    /// </summary>
    private static bool IsValidItemCast(Entity unit, CastRequest request)
    {
        var origin = request.itemOrigin;
        if (origin.item.IsNull)
        {
            return !request.ability.TryGetComponent<AbilityMountInfo>(out var mount)
                   || mount.mountType != AbilityMountType.ItemGranted;
        }
        if (origin.user != unit
            || !ReferenceEquals(unit.Store, origin.item.Store)
            || !ReferenceEquals(unit.Store, request.ability.Store)
            || origin.item.Tags.Has<ItemDestroyPendingTag>())
            return false;
        if (!origin.item.TryGetComponent<ItemActiveAbility>(out var active) || active.ability != request.ability)
            return false;
        return request.ability.TryGetComponent<AbilityMountInfo>(out var companionMount)
               && companionMount.mountType == AbilityMountType.ItemGranted
               && !request.ability.HasComponent<AbilitySlotIndex>()
               && request.ability.TryGetComponent<AbilityOwner>(out var owner)
               && owner.owner == unit;
    }

    /// <summary>
    /// 判断两点是否在范围内，用平方距离比较避免 sqrt。
    /// </summary>
    private static bool IsInRange(float x1, float y1, float x2, float y2, float range)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        return dx * dx + dy * dy <= range * range;
    }
}

/// <summary>
/// 移动后施法桥接系统。
/// </summary>
[SystemRegister(SystemKind.Immediate, 4)]
public class MoveToCastSystem : QuerySystem<CastState>
{
    private readonly List<Entity> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref CastState cast, Entity unit) =>
        {
            // 走位阶段的施法，以及仍挂着施法后续的单位（施法已推进时清理残留）。
            if (cast.phase == CastPhase.MovingToCast
                || unit.TryGetComponent<MoveContinuation>(out var continuation)
                   && continuation.kind == MoveContinuationKind.CastAbility)
            {
                _pending.Add(unit);
            }
        });

        foreach (var unit in _pending)
            Process(unit);
    }

    /// <summary>
    /// 在查询结束后推进走位施法：取消条件优先；只消费本次移动 token 的结果；
    /// 本次移动命令已不存在或已被替换时取消；仍在移动时跟随移动的目标。
    /// </summary>
    private static void Process(Entity unit)
    {
        if (!unit.TryGetComponent<CastState>(out var cast))
            return;

        var hasOwnContinuation = unit.TryGetComponent<MoveContinuation>(out var continuation)
            && continuation.kind == MoveContinuationKind.CastAbility
            && continuation.ability == cast.ability;

        if (cast.phase != CastPhase.MovingToCast)
        {
            // 施法已推进：只清理遗留的施法后续与移动残留。
            if (continuation.kind == MoveContinuationKind.CastAbility)
                CastMovement.Clear(unit, continuation.ability);
            return;
        }

        // 走位阶段却没有本技能的后续：后续已被其他移动工作流（如移动任务）或其他技能替换，施法随之取消。
        if (!hasOwnContinuation)
        {
            CancelCastMovement(unit, cast);
            return;
        }

        var ability = cast.ability;
        if (ability.IsNull || !ability.TryGetComponent<AbilityBase>(out var abilityBase)
            || UnitHelper.IsDead(unit) || IsControlled(unit))
        {
            // 走位阶段被眩晕/击飞打断时同样继承控制 Buff 链深。
            if (IsControlled(unit))
                cast.chainDepth = Math.Max(cast.chainDepth, ControlHelper.GetCastInterruptChainDepth(unit));
            CancelCastMovement(unit, cast);
            return;
        }

        if (unit.Tags.Has<CastInterruptedTag>())
        {
            CancelCastMovement(unit, cast);
            return;
        }

        if (unit.TryGetComponent<MoveOutcome>(out var outcome))
        {
            if (continuation.commandToken != 0 && outcome.commandToken != continuation.commandToken)
            {
                // 更早命令的结果：丢弃，继续等待本次移动。
                unit.RemoveComponent<MoveOutcome>();
            }
            else if (outcome.outcome == MoveOutcomeType.Arrived)
            {
                cast.phase = CastPhase.Casting;
                cast.timer = AbilityHelper.GetCastTime(ability);
                cast.effectCommitted = false;
                unit.AddComponent(cast);

                abilityBase.state = AbilityState.Casting;
                ability.AddComponent(abilityBase);

                // 走位完成即消费移动链深，避免后续施法误继承。
                unit.RemoveComponent<MoveChainDepth>();
                CastMovement.Clear(unit, ability);
                return;
            }
            else
            {
                CancelCastMovement(unit, cast);
                return;
            }
        }

        // 本次移动命令已被移除或被其他 token 替换，且没有可消费的结果：再等也不会到达，取消施法。
        // MoveSystem 移除本命令时一定写入同 token 结果，会先被上面的分支处理，因此这里不会误判；跟随目标重下发时 token 不变。
        if (continuation.commandToken != 0
            && (!unit.TryGetComponent<MoveCommand>(out var command) || command.commandToken != continuation.commandToken))
        {
            CancelCastMovement(unit, cast);
            return;
        }

        FollowTarget(unit, cast, continuation);
    }

    /// <summary>
    /// 目标单位移动超过阈值时同步更新移动、后续与施法目标；token 不变，只重新下发原生移动。
    /// </summary>
    private static void FollowTarget(Entity unit, CastState cast, MoveContinuation continuation)
    {
        if (cast.targetUnit.IsNull || !cast.targetUnit.TryGetComponent<Position>(out var targetPos)
            || !unit.TryGetComponent<MoveCommand>(out var cmd) || cmd.reason != MoveReason.CastingAbility)
        {
            return;
        }

        var dx = targetPos.x - cmd.targetX;
        var dy = targetPos.y - cmd.targetY;
        if (dx * dx + dy * dy <= 100 * 100)
            return;

        cmd.targetX = targetPos.x;
        cmd.targetY = targetPos.y;
        cmd.issued = false;
        unit.AddComponent(cmd);
        continuation.targetX = targetPos.x;
        continuation.targetY = targetPos.y;
        unit.AddComponent(continuation);
        cast.targetX = targetPos.x;
        cast.targetY = targetPos.y;
        unit.AddComponent(cast);
    }

    /// <summary>
    /// 检查单位是否处于控制效果中。
    /// </summary>
    private static bool IsControlled(Entity unit)
    {
        return ControlHelper.IsIncapacitated(unit);
    }

    /// <summary>
    /// 取消走位施法：清理施法状态、打断标记与本次移动残留，技能回到 Ready（不触发 OnInterrupted，与既有取消语义一致）。
    /// </summary>
    internal static void CancelCastMovement(Entity unit, CastState cast)
    {
        // Move 动作替换走位施法：ConsumeInterruptDepth 同时合并移动命令携带的链深并清理。
        cast.chainDepth = CastingSystem.ConsumeInterruptDepth(unit, cast.chainDepth);
        CastingSystem.EmitCastInterrupted(unit, cast);
        unit.RemoveComponent<CastState>();
        unit.RemoveTag<CastInterruptedTag>();
        CastMovement.Clear(unit, cast.ability);

        if (!cast.ability.IsNull && cast.ability.TryGetComponent<AbilityBase>(out var abilityBase))
        {
            abilityBase.state = AbilityState.Ready;
            cast.ability.AddComponent(abilityBase);
        }
    }
}

/// <summary>
/// 走位施法的移动残留清理：该技能的后续、施法原因的移动命令及其执行状态与移动标记、本次移动结果。
/// </summary>
internal static class CastMovement
{
    internal static void Clear(Entity unit, Entity ability)
    {
        var removedContinuation = false;
        if (unit.TryGetComponent<MoveContinuation>(out var continuation)
            && continuation.kind == MoveContinuationKind.CastAbility
            && continuation.ability == ability)
        {
            unit.RemoveComponent<MoveContinuation>();
            removedContinuation = true;
        }

        if (unit.TryGetComponent<MoveCommand>(out var move) && move.reason == MoveReason.CastingAbility)
        {
            unit.RemoveComponent<MoveCommand>();
            unit.RemoveComponent<MoveExecutionState>();
            unit.RemoveTag<MovingTag>();
        }

        // 其他工作流（如移动任务）仍持有后续时，保留它的移动结果。
        if (removedContinuation || !unit.HasComponent<MoveContinuation>())
            unit.RemoveComponent<MoveOutcome>();
    }
}

/// <summary>
/// 按施法阶段结束单位当前施法，供新施法请求替换当前施法时使用。
/// </summary>
internal static class CastInterruption
{
    internal static void End(Entity unit, CastState cast, int chainDepth = -1)
    {
        if (chainDepth >= 0)
            cast.chainDepth = Math.Max(cast.chainDepth, chainDepth);

        switch (cast.phase)
        {
            case CastPhase.MovingToCast:
                MoveToCastSystem.CancelCastMovement(unit, cast);
                break;
            case CastPhase.Channeling:
                ChannelingSystem.InterruptChannel(unit, cast);
                break;
            default:
                CastingSystem.InterruptCast(unit, cast);
                break;
        }
    }
}

/// <summary>
/// 施法前摇推进系统。
/// </summary>
[SystemRegister(SystemKind.Interval, 20)]
public class CastingSystem : QuerySystem<CastState>, ITimedSystem
{
    private readonly List<(Entity unit, CastState cast)> _pending = new();

    /// <summary>
    /// 前摇推进间隔。
    /// </summary>
    public float Interval => 0.05f;

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref CastState cast, Entity unit) =>
        {
            _pending.Add((unit, cast));
        });

        foreach (var pending in _pending)
        {
            var unit = pending.unit;
            var cast = pending.cast;
            if (cast.phase is not (CastPhase.Casting or CastPhase.Backswing)) continue;
            RefreshCastSnapshot(unit, ref cast);

            // 技能实体已被删除：只移除施法状态，不再读取技能组件或触发行为效果。
            if (cast.ability.IsNull)
            {
                cast.chainDepth = ConsumeInterruptDepth(unit, cast.chainDepth);
                EmitCastInterrupted(unit, cast);
                unit.RemoveComponent<CastState>();
                unit.RemoveTag<CastInterruptedTag>();
                continue;
            }

            if (UnitHelper.IsDead(unit) || unit.Tags.Has<CastInterruptedTag>())
            {
                InterruptCast(unit, cast);
                continue;
            }

            // 受控打断：眩晕/击飞（禁止行动）期间前摇吟唱应被打断。
            // 仅在 Casting 阶段打断；Backswing（后摇，效果已提交）保持现状推进完成。
            if (cast.phase == CastPhase.Casting && ControlHelper.IsIncapacitated(unit))
            {
                cast.chainDepth = Math.Max(cast.chainDepth, ControlHelper.GetCastInterruptChainDepth(unit));
                InterruptCast(unit, cast);
                continue;
            }

            cast.timer -= Tick.deltaTime;
            if (cast.timer > 0)
            {
                unit.AddComponent(cast);
                continue;
            }

            if (cast.phase == CastPhase.Casting)
                CompleteCastPoint(unit, cast);
            else
                FinishCast(unit, cast);
        }
    }

    /// <summary>
    /// 施法开始时带单位目标，而目标已被删除或不再存活。
    /// 目标实体被删除后 <see cref="CastState.targetUnit"/> 会变成空引用，因此先用快照判定。
    /// </summary>
    internal static bool IsUnitTargetLost(CastState cast)
    {
        return cast.hasUnitTarget && (cast.targetUnit.IsNull || !UnitHelper.IsAlive(cast.targetUnit));
    }

    private static void CompleteCastPoint(Entity unit, CastState cast)
    {
        // 目标合法性复查：单位目标技能在吟唱完成（生效点提交）前若目标已死亡或被删除，取消施法。
        // 点目标/无目标技能（施法开始时就没有单位目标）不受影响。
        if (IsUnitTargetLost(cast))
        {
            cast.chainDepth = Math.Max(cast.chainDepth, cast.targetDeathDepth);
            InterruptCast(unit, cast);
            return;
        }

        if (!TryCommitEffect(unit, cast))
        {
            EmitCastInterrupted(unit, cast);
            ResetAbility(unit, cast);
            return;
        }

        GameplayEvents.Emit(unit.Store, new CastCommittedEvent
        {
            caster = unit,
            ability = cast.ability,
            targetUnit = cast.targetUnit,
            targetX = cast.targetX,
            targetY = cast.targetY
        }, unit, cast.targetUnit.IsNull ? unit : cast.targetUnit, cast.chainDepth);

        var channelDuration = AbilityHelper.GetChannelDuration(cast.ability);
        if (channelDuration > 0f)
        {
            var tickInterval = AbilityHelper.GetChannelTickInterval(cast.ability);
            cast.phase = CastPhase.Channeling;
            cast.timer = channelDuration;
            cast.effectCommitted = true;
            unit.AddComponent(cast);

            unit.AddComponent(new ChannelState
            {
                remaining = channelDuration,
                duration = channelDuration,
                ability = cast.ability,
                tickInterval = tickInterval,
                tickTimer = tickInterval
            });

            SetAbilityState(cast.ability, AbilityState.Channeling);
            return;
        }

        StartBackswingOrFinish(unit, cast);
    }

    private static bool TryCommitEffect(Entity unit, CastState cast)
    {
        if (!AbilityCostHelper.CheckCost(unit, cast.ability))
            return false;

        AbilityCostHelper.ApplyCost(unit, cast.ability, cast.chainDepth);
        // 生效点消耗：被前摇打断时不扣物品；已进入销毁流程或非消耗品时跳过。
        ItemHelper.ConsumeOnCast(cast.itemOrigin.item, cast.chainDepth);
        TriggerBehaviorEffect(unit, cast, AbilityBehaviorTrigger.OnEffect);
        return true;
    }

    internal static void TriggerBehaviorEffect(Entity unit, CastState cast, AbilityBehaviorTrigger trigger)
    {
        AbilityEffectHelper.TriggerBehaviorEffect(
            unit,
            cast.ability,
            trigger,
            cast.targetUnit,
            cast.targetX,
            cast.targetY,
            cast.itemOrigin,
            cast.chainDepth);
    }

    internal static void StartBackswingOrFinish(Entity unit, CastState cast)
    {
        var backswing = AbilityHelper.GetBackswingDuration(cast.ability);
        if (backswing > 0f)
        {
            cast.phase = CastPhase.Backswing;
            cast.timer = backswing;
            cast.effectCommitted = true;
            unit.AddComponent(cast);
            SetAbilityState(cast.ability, AbilityState.Backswing);
            return;
        }

        FinishCast(unit, cast);
    }

    internal static void FinishCast(Entity unit, CastState cast)
    {
        GameplayEvents.Emit(unit.Store, new CastFinishedEvent
        {
            caster = unit,
            ability = cast.ability,
            targetUnit = cast.targetUnit,
            targetX = cast.targetX,
            targetY = cast.targetY
        }, unit, cast.targetUnit.IsNull ? unit : cast.targetUnit, cast.chainDepth);
        TriggerBehaviorEffect(unit, cast, AbilityBehaviorTrigger.OnFinished);
        AbilityHelper.EnterCooldownOrReady(cast.ability);
        unit.RemoveComponent<CastState>();
        // 正常结束的施法不再消费挂起打断；清掉致死消耗或未到达移动等路径遗留的深度组件。
        unit.RemoveComponent<PendingCastInterrupt>();
        unit.RemoveComponent<MoveChainDepth>();
    }

    /// <summary>广播施法打断/取消事实；施法退出路径统一从这里发出，避免重复或漏发。</summary>
    internal static void EmitCastInterrupted(Entity unit, CastState cast)
    {
        var store = unit.Store;
        if (store == null)
            return;
        GameplayEvents.Emit(store, new CastInterruptedEvent
        {
            caster = unit,
            ability = cast.ability.IsNull ? default : cast.ability,
            targetUnit = cast.targetUnit.IsNull ? default : cast.targetUnit,
            targetX = cast.targetX,
            targetY = cast.targetY
        }, unit, cast.targetUnit.IsNull ? unit : cast.targetUnit, cast.chainDepth);
    }

    /// <summary>同帧其他系统可能写入目标死亡链深；处理前用实体最新 CastState 同步快照，避免旧值覆盖。</summary>
    internal static void RefreshCastSnapshot(Entity unit, ref CastState cast)
    {
        if (!unit.TryGetComponent<CastState>(out var latest)
            || latest.ability != cast.ability
            || latest.targetUnit != cast.targetUnit)
            return;

        cast.chainDepth = Math.Max(cast.chainDepth, latest.chainDepth);
        cast.targetDeathDepth = latest.targetDeathDepth;
    }

    /// <summary>消费挂起的触发打断链深（显式打断、死亡与移动替换等来源）并与施法自身链深取较大值；无挂起时保持原值。</summary>
    internal static int ConsumeInterruptDepth(Entity unit, int baseDepth)
    {
        var depth = baseDepth;
        if (unit.TryGetComponent<CastInterruptDepth>(out var request))
        {
            depth = Math.Max(depth, request.chainDepth);
            unit.RemoveComponent<CastInterruptDepth>();
        }
        if (unit.TryGetComponent<PendingCastInterrupt>(out var pending))
        {
            depth = Math.Max(depth, pending.chainDepth);
            unit.RemoveComponent<PendingCastInterrupt>();
        }
        if (unit.TryGetComponent<MoveChainDepth>(out var move))
        {
            depth = Math.Max(depth, move.chainDepth);
            unit.RemoveComponent<MoveChainDepth>();
        }
        return depth;
    }

    /// <summary>
    /// 打断前摇或后摇。效果已提交（后摇）时按冷却值进入冷却；前摇未提交时回到 Ready、不进冷却。
    /// </summary>
    internal static void InterruptCast(Entity unit, CastState cast)
    {
        cast.chainDepth = ConsumeInterruptDepth(unit, cast.chainDepth);
        EmitCastInterrupted(unit, cast);
        if (!cast.ability.IsNull)
            TriggerBehaviorEffect(unit, cast, AbilityBehaviorTrigger.OnInterrupted);

        if (cast.effectCommitted && !cast.ability.IsNull)
        {
            AbilityHelper.EnterCooldownOrReady(cast.ability);
            unit.RemoveComponent<CastState>();
        }
        else
        {
            ResetAbility(unit, cast);
        }

        unit.RemoveTag<CastInterruptedTag>();
    }

    private static void ResetAbility(Entity unit, CastState cast)
    {
        SetAbilityState(cast.ability, AbilityState.Ready);
        unit.RemoveComponent<CastState>();
        // 施法取消/费用复查失败等退出路径不留挂起深度组件。
        unit.RemoveComponent<PendingCastInterrupt>();
        unit.RemoveComponent<MoveChainDepth>();
    }

    private static void SetAbilityState(Entity ability, AbilityState state)
    {
        if (!ability.IsNull && ability.TryGetComponent<AbilityBase>(out var abilityBase))
        {
            abilityBase.state = state;
            ability.AddComponent(abilityBase);
        }
    }
}

/// <summary>
/// 持续施法系统。
/// </summary>
[SystemRegister(SystemKind.Interval, 21)]
public class ChannelingSystem : QuerySystem<ChannelState, CastState>, ITimedSystem
{
    private readonly List<(Entity unit, ChannelState channel, CastState cast)> _pending = new();

    /// <summary>
    /// 持续施法推进间隔。
    /// </summary>
    public float Interval => 0.05f;

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref ChannelState channel, ref CastState cast, Entity unit) =>
        {
            _pending.Add((unit, channel, cast));
        });

        foreach (var pending in _pending)
        {
            var unit = pending.unit;
            var channel = pending.channel;
            var cast = pending.cast;
            if (cast.phase != CastPhase.Channeling) continue;
            CastingSystem.RefreshCastSnapshot(unit, ref cast);

            // 技能实体已被删除：只移除施法与引导状态。
            if (cast.ability.IsNull)
            {
                cast.chainDepth = CastingSystem.ConsumeInterruptDepth(unit, cast.chainDepth);
                CastingSystem.EmitCastInterrupted(unit, cast);
                unit.RemoveComponent<ChannelState>();
                unit.RemoveComponent<CastState>();
                unit.RemoveTag<CastInterruptedTag>();
                continue;
            }

            if (UnitHelper.IsDead(unit) || unit.Tags.Has<CastInterruptedTag>())
            {
                InterruptChannel(unit, cast);
                continue;
            }

            // 目标死亡或被删除：与施法点复查同语义，引导不得继续。
            if (CastingSystem.IsUnitTargetLost(cast))
            {
                cast.chainDepth = Math.Max(cast.chainDepth, cast.targetDeathDepth);
                InterruptChannel(unit, cast);
                continue;
            }

            // 受控打断引导：眩晕/沉默/击飞期间持续引导应被打断（沉默可打断引导，语义区别于前摇吟唱）。
            if (!ControlHelper.CanCast(unit))
            {
                cast.chainDepth = Math.Max(cast.chainDepth, ControlHelper.GetCastInterruptChainDepth(unit, includeSilence: true));
                InterruptChannel(unit, cast);
                continue;
            }

            channel.remaining -= Tick.deltaTime;
            cast.timer -= Tick.deltaTime;
            AdvanceChannelTick(unit, cast, ref channel, Tick.deltaTime);

            if (channel.remaining <= 0)
            {
                FinishChannel(unit, cast);
                continue;
            }

            unit.AddComponent(channel);
            unit.AddComponent(cast);
        }
    }

    /// <summary>浮点累计误差容差，避免整数倍边界上的 tick 因舍入被提前或推迟。</summary>
    private const float TickEpsilon = 0.0001f;

    /// <summary>
    /// 推进引导 tick：按“下一跳时刻不超过引导总时长”判定，使 tick 次数等于 floor(总时长 / 间隔)，末跳不被边界吞掉。
    /// </summary>
    private static void AdvanceChannelTick(Entity unit, CastState cast, ref ChannelState channel, float deltaTime)
    {
        if (channel.tickInterval <= 0f)
            return;

        channel.tickTimer -= deltaTime;
        while (channel.tickTimer <= TickEpsilon)
        {
            // 下一跳距引导开始的时刻 = 已经过时长 + 剩余等待（tickTimer ≤ 0 时即本跳时刻）。
            var tickAt = channel.duration - channel.remaining + channel.tickTimer;
            if (tickAt > channel.duration + TickEpsilon)
                break;

            CastingSystem.TriggerBehaviorEffect(unit, cast, AbilityBehaviorTrigger.OnChannelTick);
            channel.tickTimer += channel.tickInterval;
        }
    }

    private static void FinishChannel(Entity unit, CastState cast)
    {
        unit.RemoveComponent<ChannelState>();
        CastingSystem.StartBackswingOrFinish(unit, cast);
    }

    /// <summary>
    /// 打断引导。进入引导前效果已提交，按冷却值进入冷却（冷却为 0 时回到 Ready）。
    /// </summary>
    internal static void InterruptChannel(Entity unit, CastState cast)
    {
        cast.chainDepth = CastingSystem.ConsumeInterruptDepth(unit, cast.chainDepth);
        CastingSystem.EmitCastInterrupted(unit, cast);
        if (!cast.ability.IsNull)
        {
            CastingSystem.TriggerBehaviorEffect(unit, cast, AbilityBehaviorTrigger.OnInterrupted);
            AbilityHelper.EnterCooldownOrReady(cast.ability);
        }

        unit.RemoveComponent<ChannelState>();
        unit.RemoveComponent<CastState>();
        unit.RemoveTag<CastInterruptedTag>();
    }
}
