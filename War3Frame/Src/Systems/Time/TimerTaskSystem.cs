using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Systems;

namespace War3Frame.Src.Systems.Time;

/// <summary>
/// 通用计时任务推进系统
/// </summary>
[SystemRegister(SystemKind.Interval, 0)]
public class TimerTaskSystem : QuerySystem<TimerTask>, ITimedSystem
{
    /// <summary>
    /// 计时任务推进间隔。
    /// </summary>
    public float Interval => 0.05f;

    protected override void OnUpdate()
    {
        // Friflo 禁止在 Query 迭代内增删组件/Tag（结构变更）：先收集，循环外统一应用。
        var toMarkBuffExpired = new List<Entity>();
        var toRemoveTimer = new List<Entity>();
        var ownerStateUpdates = new List<(Entity owner, UnitLifeState state)>();
        var rebornActivations = new List<Entity>();

        Query.ForEachEntity((ref TimerTask timer, Entity entity) =>
        {
            if (timer.paused)
            {
                return;
            }

            if (timer.owner.IsNull)
            {
                // owner 已失效时计时任务不再推进；只回收计时组件，不删除承载实体。
                toRemoveTimer.Add(entity);
                return;
            }

            timer.remaining -= Tick.deltaTime;
            if (timer.remaining > 0)
            {
                return; // ref 原地写已持久化
            }

            timer.triggerCount++;

            switch (timer.kind)
            {
                case TimerTaskKind.CorpseCleanup:
                    // 计时器只把尸体标记为可清理，具体生命周期推进由 UnitLifecycleTransitionSystem 完成。
                    if (!timer.owner.IsNull && timer.owner.TryGetComponent<UnitLifeState>(out UnitLifeState state)
                        && state.lifePhase == UnitLifecyclePhase.Corpse)
                    {
                        state.lifePhase = UnitLifecyclePhase.ClearCorpse;
                        ownerStateUpdates.Add((timer.owner, state));
                    }
                    break;
                case TimerTaskKind.BuffExpire:
                    // Buff 到期用标签表达结果，实际移除逻辑由 Buff 系统消费。
                    toMarkBuffExpired.Add(entity);
                    break;
                case TimerTaskKind.RebornWait:
                    // 复活等待到期：只把 owner 从 RebornPending 推回 Alive 并写一次性原生请求，不调用原生 API。
                    if (!timer.owner.IsNull && timer.owner.TryGetComponent<UnitLifeState>(out UnitLifeState rebornState)
                        && rebornState.lifePhase == UnitLifecyclePhase.RebornPending)
                    {
                        rebornActivations.Add(timer.owner);
                    }
                    break;
            }

            var reachedMax = timer.maxTriggerCount > 0 && timer.triggerCount >= timer.maxTriggerCount;
            if (timer.mode == TimerTaskMode.Once || reachedMax)
            {
                toRemoveTimer.Add(entity);
                return;
            }

            timer.remaining += timer.interval;
            // 周期任务保留同一个实体并刷新剩余时间，便于外部通过 source/owner 继续追踪（ref 已持久化）。
        });

        // ---- 循环外应用结构变更 ----
        foreach (var entity in toMarkBuffExpired)
        {
            if (!entity.IsNull)
                entity.AddTag<BuffExpired>();
        }

        foreach (var (owner, state) in ownerStateUpdates)
        {
            if (!owner.IsNull)
                owner.AddComponent(state);
        }

        foreach (var owner in rebornActivations)
        {
            if (owner.IsNull)
                continue;

            var reborn = false;
            if (owner.TryGetComponent<UnitLifeState>(out var aliveState))
            {
                aliveState.isAlive = true;
                aliveState.lifePhase = UnitLifecyclePhase.Alive;
                aliveState.rebornTime = 0f;
                owner.AddComponent(aliveState);
                // 复活后清除针对该单位的目标死亡链深，避免后续死亡/丢失串用旧深度。
                UnitHelper.ResetTargetDeathDepthFor(owner);
                // ECS 生命回满，与原生层复活回满保持一致，避免复活后第一次受击即死。
                UnitHelper.RestoreHealth(owner);
                reborn = true;
            }

            // 复活回满与显示由 Native 层消费该请求执行；这里只写意图。
            owner.AddComponent(new UnitRebornNativeRequest { show = true });
            if (reborn)
                GameplayEvents.Emit(owner.Store, new UnitRebornEvent { unit = owner }, owner, owner);
        }

        foreach (var entity in toRemoveTimer)
        {
            if (!entity.IsNull)
                entity.RemoveComponent<TimerTask>();
        }
    }
}
