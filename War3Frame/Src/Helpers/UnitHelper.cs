using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Src.Components;
using War3Frame.TemplateInit;

namespace War3Frame;

/// <summary>
///     单位辅助类 - 提供单位的创建和操作
/// </summary>
public static class UnitHelper
{
    #region 创建单位

    /// <summary>
    ///     从模板创建单位
    /// </summary>
    public static Entity CreateUnit(
        string templateName,
        JPlayer player,
        float x, float y,
        float facing = 270)
    {
        GameContext.RequireSync();
        // 模板创建负责填充单位基础组件，这里只补充生命周期入口状态。
        var entity = UnitTemplate.Create(templateName, player, x, y, facing);
        entity.AddComponent(new UnitLifeState()
        {
            isAlive =  true,
            lifePhase = UnitLifecyclePhase.Alive,
        });

        return entity;
    }

    /// <summary>
    ///     从模板创建单位 + 额外配置
    /// </summary>
    public static Entity CreateUnit(
        string templateName,
        JPlayer player,
        float x, float y,
        Action<Entity> extraConfig)
    {
        var entity = CreateUnit(templateName, player, x, y);
        extraConfig(entity);
        return entity;
    }

    #endregion

    #region 删除单位

    /// <summary>
    /// 移除单位（非死亡删除）。直接跳过尸体停留进入 Remove；移除 ≠ 死亡，不广播 UnitDiedEvent。
    /// 想让单位"死"请用 KillUnit；清理单位请用本方法或 CleanupFinalizeEntityDispose，勿把 KillUnit 当删除手段。
    /// </summary>
    public static void RemoveUnit(Entity unit)
    {
        GameContext.RequireSync();
        if (unit.IsNull) return;

        if (unit.TryGetComponent<UnitLifeState>(out var state))
        {
            if (state.lifePhase != UnitLifecyclePhase.Alive
                && state.lifePhase != UnitLifecyclePhase.Corpse
                && state.lifePhase != UnitLifecyclePhase.RebornPending)
            {
                return;
            }

            // 复活等待中的单位被移除时，先取消未到期的复活计时，随后仍走唯一销毁路径。
            if (state.lifePhase == UnitLifecyclePhase.RebornPending)
                RemoveRebornWaitTimer(unit);

            // 直接移除跳过尸体停留，但仍只修改 ECS 生命周期，不在 helper 中调用 native remove。
            state.isAlive = false;
            state.lifePhase = UnitLifecyclePhase.Remove;
            unit.AddComponent(state);
        }

    }

    /// <summary>
    /// 让单位进入死亡流程。仅 Alive → Death 转移时返回 true（致死当次）并广播 UnitDiedEvent。
    /// source 为击杀者（无击杀者的环境/脚本死亡传 default）；已死或无生命周期返回 false 且不广播。
    /// 移除单位请用 RemoveUnit（不广播死亡事件），勿用本方法当删除手段。
    /// </summary>
    public static bool KillUnit(Entity unit, Entity source = default, int chainDepth = 0)
    {
        GameContext.RequireSync();
        if (unit.IsNull)
            return false;

        if (!unit.TryGetComponent<UnitLifeState>(out var state)
            || state.lifePhase != UnitLifecyclePhase.Alive)
        {
            return false;
        }

        // 死亡入口只写生命周期和尸体清理计时器；原生表现由对应系统消费状态后执行。
        state.isAlive = false;
        state.lifePhase = UnitLifecyclePhase.Death;
        unit.AddComponent(state);
        unit.AddComponent(new TimerTask
        {
            mode = TimerTaskMode.Once,
            interval = Game.DefaultCorpseDuration,
            remaining = Game.DefaultCorpseDuration,
            paused = false,
            owner = unit,
            kind = TimerTaskKind.CorpseCleanup,
            triggerCount = 0,
            maxTriggerCount = 1
        });

        // 死亡事实广播：仅在 Alive→Death 当次创建，事件条数 = 死亡次数；source 透传击杀者。
        var diedEvent = unit.Store.CreateEntity(new UnitDiedEvent { unit = unit, source = source });
        diedEvent.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<UnitDiedEvent>(),
            source = source,
            target = unit,
            chainDepth = chainDepth
        });
        // 死亡会打断当前施法/引导：死者自身正在施法时挂起打断深度。
        if (chainDepth > 0 && unit.HasComponent<CastState>())
            MergePendingCastInterrupt(unit, chainDepth);

        // 以死者为目标的施法：把该次死亡链深记录到施法者 CastState（覆盖写入，最新死亡为准），
        // 即使尸体先被回收也能在目标丢失时读取；复活会重置该字段。
        var targetCasts = new List<(Entity caster, CastState cast)>();
        unit.Store.Query<CastState>().ForEachEntity((ref CastState cast, Entity caster) =>
        {
            if (cast.targetUnit == unit)
                targetCasts.Add((caster, cast));
        });
        foreach (var entry in targetCasts)
        {
            var caster = entry.caster;
            if (caster.IsNull)
                continue;
            var cast = entry.cast;
            cast.targetDeathDepth = chainDepth;
            caster.AddComponent(cast);
        }
        return true;
    }

    #endregion

    /// <summary>目标复活时重置以其为目标的施法者目标死亡链深，避免后续目标丢失串用旧深度。</summary>
    internal static void ResetTargetDeathDepthFor(Entity target)
    {
        if (target.IsNull)
            return;

        var targetCasts = new List<(Entity caster, CastState cast)>();
        target.Store.Query<CastState>().ForEachEntity((ref CastState cast, Entity caster) =>
        {
            if (cast.targetUnit == target && cast.targetDeathDepth != 0)
                targetCasts.Add((caster, cast));
        });
        foreach (var entry in targetCasts)
        {
            var caster = entry.caster;
            if (caster.IsNull)
                continue;
            var cast = entry.cast;
            cast.targetDeathDepth = 0;
            caster.AddComponent(cast);
        }
    }

    /// <summary>向施法者合并挂起打断链深，保留较大值。</summary>
    private static void MergePendingCastInterrupt(Entity caster, int chainDepth)
    {
        if (caster.TryGetComponent<PendingCastInterrupt>(out var pending))
        {
            if (chainDepth > pending.chainDepth)
            {
                pending.chainDepth = chainDepth;
                caster.AddComponent(pending);
            }
            return;
        }
        caster.AddComponent(new PendingCastInterrupt { chainDepth = chainDepth });
    }

    #region 单位池

    /// <summary>
    /// 把仍存活或处于复活等待的单位挂起进单位池以便复用。不广播死亡、不执行原生移除；
    /// 仅 Alive / RebornPending 可入池，其它阶段返回 false 并保持原阶段。
    /// </summary>
    public static bool RequestPool(Entity unit)
    {
        GameContext.RequireSync();
        if (unit.IsNull)
            return false;

        if (!unit.TryGetComponent<UnitLifeState>(out var state)
            || (state.lifePhase != UnitLifecyclePhase.Alive && state.lifePhase != UnitLifecyclePhase.RebornPending))
        {
            return false;
        }

        // 入池即取消复活语义；池内单位由 Native 层隐藏，实体与原生句柄保留。
        RemoveRebornWaitTimer(unit);

        // 临时状态不跨池：清有时长的 Buff 与自身光环；永久 Buff、装备、技能保留。
        BuffHelper.RemoveTimedBuffs(unit);
        AuraHelper.RemoveAllAuras(unit);

        state.isAlive = false;
        state.rebornTime = 0f;
        state.lifePhase = UnitLifecyclePhase.Pooled;
        unit.AddComponent(state);
        unit.AddComponent(new UnitRebornNativeRequest { show = false });
        GameplayEvents.Emit(unit.Store, new UnitPooledEvent { unit = unit }, unit, unit);
        return true;
    }

    /// <summary>
    /// 从单位池取出并复用同一实体与原生句柄，回到存活。rebornTime 保持调用前的值供下次死亡使用；
    /// 仅 Pooled 可出池，其它阶段返回 false。
    /// </summary>
    public static bool AcquirePooled(Entity unit)
    {
        GameContext.RequireSync();
        if (unit.IsNull)
            return false;

        if (!unit.TryGetComponent<UnitLifeState>(out var state)
            || state.lifePhase != UnitLifecyclePhase.Pooled)
        {
            return false;
        }

        state.isAlive = true;
        state.lifePhase = UnitLifecyclePhase.Alive;
        unit.AddComponent(state);
        ResetTargetDeathDepthFor(unit);
        RestoreHealth(unit);
        unit.AddComponent(new UnitRebornNativeRequest { show = true });
        GameplayEvents.Emit(unit.Store, new UnitUnpooledEvent { unit = unit }, unit, unit);
        return true;
    }

    /// <summary>
    /// 回到存活时把 ECS 生命当前值拉到上限，与 UnitRebornNativeSystem 的原生满血保持一致；无 Health 属性时不处理。
    /// </summary>
    internal static void RestoreHealth(Entity unit)
    {
        if (AttributeHelper.TryGetAttr(unit, AttributeHelper.Health, out var attr)
            && attr.TryGetComponent<AttrValue>(out var value)
            && value.finalValue > 0f)
        {
            AttributeHelper.SetCurrent(unit, AttributeHelper.Health, value.finalValue);
        }
    }

    /// <summary>
    /// 放弃池内单位，转入唯一原生销毁路径（UnitRemoveNativeSystem）；仅 Pooled 可放弃。
    /// </summary>
    public static bool DiscardPooled(Entity unit)
    {
        GameContext.RequireSync();
        if (unit.IsNull)
            return false;

        if (!unit.TryGetComponent<UnitLifeState>(out var state)
            || state.lifePhase != UnitLifecyclePhase.Pooled)
        {
            return false;
        }

        state.isAlive = false;
        state.lifePhase = UnitLifecyclePhase.Remove;
        unit.AddComponent(state);
        return true;
    }

    /// <summary>
    /// 移除单位上未到期的复活等待计时；只清理 RebornWait，避免误删其它计时任务。
    /// </summary>
    private static void RemoveRebornWaitTimer(Entity unit)
    {
        if (unit.TryGetComponent<TimerTask>(out var timer) && timer.kind == TimerTaskKind.RebornWait)
            unit.RemoveComponent<TimerTask>();
    }

    #endregion

    #region 查询

    /// <summary>
    ///     检查单位是否存活
    /// </summary>
    public static bool IsAlive(Entity unit)
    {
        if (unit.IsNull) return false;
        if (unit.TryGetComponent<UnitLifeState>(out var state))
            return state.isAlive;
        return false;
    }

    /// <summary>
    /// 有生命周期且已不存活（死亡、尸体、复活等待、池内）。没有生命周期的实体不算死亡，
    /// 供施法、移动、回复等系统排除死者而不误伤无生命周期的实体。
    /// </summary>
    internal static bool IsDead(Entity unit)
        => !unit.IsNull && unit.TryGetComponent<UnitLifeState>(out var state) && !state.isAlive;

    /// <summary>
    ///     检查两个单位是否敌对；未知归属不当敌人。
    /// </summary>
    public static bool IsEnemy(Entity unit, Entity other)
    {
        return TryGetRelation(unit, other, out var relation)
            && relation == PlayerTeamState.Enemy;
    }

    /// <summary>
    ///     检查两个单位是否友方；未知归属不当友军。
    /// </summary>
    public static bool IsAlly(Entity unit, Entity other)
    {
        return TryGetRelation(unit, other, out var relation)
            && relation == PlayerTeamState.Allie;
    }

    /// <summary>
    ///     解析单位所属玩家：优先读 UnitOwner，其次用 UnitNative 的玩家句柄在玩家镜像中定位。
    ///     只读 ECS 与玩家镜像，不查询原生状态。
    /// </summary>
    public static bool TryGetPlayer(Entity unit, out PlayerNative player)
    {
        player = default;
        if (unit.IsNull) return false;
        if (unit.TryGetComponent<UnitOwner>(out var owner) && !owner.player.IsNull
            && owner.player.TryGetComponent(out player))
            return true;
        // 已创建原生单位的缓存只用于定位玩家，不进行原生状态查询。
        if (unit.TryGetComponent<UnitNative>(out var native) && native.player != null)
            foreach (var known in PlayerHelper.Players)
                if (!known.getentity.IsNull && ReferenceEquals(unit.Store, known.getentity.Store)
                    && known.player != null && known.player.Handle == native.player.Handle)
                {
                    player = known;
                    return true;
                }
        return false;
    }

    /// <summary>
    ///     查询两单位的阵营关系；同一单位视为友方，未知归属返回 false（不推断为敌或友）。
    /// </summary>
    public static bool TryGetRelation(Entity source, Entity target, out PlayerTeamState relation)
    {
        relation = default;
        if (source.IsNull || target.IsNull || !ReferenceEquals(source.Store, target.Store)) return false;
        if (source == target) { relation = PlayerTeamState.Allie; return true; }
        if (!TryGetPlayer(source, out var playerA) || !TryGetPlayer(target, out var playerB)) return false;
        relation = PlayerHelper.GetRelation(playerA, playerB);
        return true;
    }

    #endregion

    #region 移动

    /// <summary>
    /// 让单位移动到指定位置，并在到达后交由上层任务流继续处理。
    /// </summary>
    public static void MoveToTask(Entity unit, float targetX, float targetY, float arrivalDistance, MoveReason reason = MoveReason.PlayerCommand)
    {
        GameContext.RequireSync();
        if (unit.IsNull) return;

        var commandToken = War3Frame.Src.Systems.Unit.MoveSystem.NextCommandToken();
        if (unit.HasComponent<MoveTaskState>())
            unit.RemoveComponent<MoveTaskState>();

        // 移动任务写入规则层命令；Native 层负责真正下发 IssuePointOrder。
        unit.AddComponent(new MoveCommand
        {
            targetX = targetX,
            targetY = targetY,
            arrivalDistance = arrivalDistance,
            reason = reason,
            orderType = MoveOrderType.Move,
            commandToken = commandToken,
            issued = false
        });

        unit.AddComponent(new MoveContinuation
        {
            kind = MoveContinuationKind.ExecuteTask,
            ability = default,
            targetUnit = default,
            targetX = targetX,
            targetY = targetY,
            commandToken = commandToken
        });
    }

    /// <summary>取消待决的移动任务后续，写入终态供任务等待方消费。</summary>
    internal static void CancelPendingMoveTask(Entity unit)
    {
        if (unit.IsNull || !unit.TryGetComponent<MoveContinuation>(out var continuation)
            || continuation.kind != MoveContinuationKind.ExecuteTask)
            return;

        unit.AddComponent(new MoveTaskState { completed = false, cancelled = true });
    }

    /// <summary>
    /// 执行原生移动命令
    /// </summary>
    public static void RequestMoveCommand(Entity unit, MoveOrderType orderType, float targetX, float targetY, int commandToken = 0)
    {
        GameContext.RequireSync();
        if (!unit.HasComponent<UnitNative>())
        {
            return;
        }

        // 这是薄入口：只产生一次性 native 请求，不持有长期移动语义。
        unit.AddComponent(new MoveNativeRequest
        {
            commandToken = commandToken,
            orderType = orderType,
            targetX = targetX,
            targetY = targetY
        });
    }

    #endregion

    /// <summary>
    /// 执行单位的 ECS 终态收尾（非死亡清理，不广播 UnitDiedEvent）。
    /// 只允许在 Disposing 阶段调用（原生已移除之后），否则抛异常，避免绕过原生销毁链。
    /// </summary>
    public static void CleanupFinalizeEntityDispose(Entity entity)
    {
        GameContext.RequireSync();
        if (entity.IsNull)
            return;

        if (!entity.TryGetComponent<UnitLifeState>(out var state)
            || state.lifePhase != UnitLifecyclePhase.Disposing)
        {
            throw new InvalidOperationException(
                "CleanupFinalizeEntityDispose 只能在 Disposing 阶段调用（原生移除之后）");
        }

        // ECS 终态清理顺序：先移除外围状态，再回收附属实体（光环/物品/技能/属性），最后删除单位本体。
        ControlPresentationRegistry.ReleaseVisual(entity);
        AuraHelper.RemoveAllAuras(entity);
        DetachAndRecycleItems(entity);
        AbilitySlotHelper.RemoveAllAbilities(entity);
        AttributeHelper.RemoveAllAttrs(entity);
        entity.DeleteEntity();
    }

    /// <summary>
    /// 解绑并回收单位身上的物品：先 Detach 撤销归属/伴生技能/属性贡献，再标记待销毁，
    /// 由 ItemCompanionDeferredDeleteSystem(order 131) 在 companion 引用释放后删除物品实体。
    /// 死亡路径不使物品落地；若需掉落请在此前显式调用 ItemHelper.DropToGround。
    /// </summary>
    private static void DetachAndRecycleItems(Entity unit)
    {
        var items = new List<Entity>();
        foreach (var link in unit.GetIncomingLinks<War3Frame.Components.ItemOwner>())
        {
            items.Add(link.Entity);
        }

        foreach (var item in items)
        {
            if (item.IsNull)
                continue;

            War3Frame.Src.Systems.ItemLifecycleOperations.Detach(item, false, 0f, 0f, 0f);

            if (!item.IsNull
                && item.HasComponent<War3Frame.Components.ItemBase>()
                && !item.Tags.Has<War3Frame.Components.ItemDestroyPendingTag>())
            {
                item.AddTag<War3Frame.Components.ItemDestroyPendingTag>();
            }
        }
    }
}
