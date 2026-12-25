using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>
/// 触发器匹配系统。
/// 扫描事件实体（TriggerEventMarker）与规则实体（TriggerSpec），按 eventTypeId 索引匹配：
/// 条件判定（单根 All/Any + 叶子 not）→ 策略消耗（Once/Cooldown/Count，写 TriggerRuntime）
/// → 动作注册表生成已有 XxxRequest。
/// </summary>
/// <remarks>
/// order 131：严格晚于事件创建（46/125/126/127/129）与 GroundArea/EffectLifecycle（128-130）；
/// 事件"滞后一拍"语义（129 产出的 Request 下一轮才变事件）符合同步确定性。
/// 只消费 processed == false 的事件并标记本批为已处理；动作期间新建的事件保持未处理，留到下一 tick 交付。
/// 事件实体由 EventCleanupSystem（132）清理，本系统不删除事件实体。
/// </remarks>
[SystemRegister(SystemKind.Interval, 131)]
[EventListenerSystem]
public class TriggerSystem : QuerySystem<TriggerEventMarker>
{
    /// <summary>规则索引：eventTypeId → 规则实体列表（每 tick 重建，规则数小）。</summary>
    private readonly Dictionary<int, List<Entity>> _rulesByType = new();

    /// <summary>通用规则（eventTypeId=0，匹配全部事件）。</summary>
    private readonly List<Entity> _universalRules = new();

    /// <summary>策略 Once 命中的规则实体（迭代外统一删除）。</summary>
    private readonly List<Entity> _expiredRules = new();

    /// <summary>本 tick 的事件实体（收集后统一匹配，避免嵌套查询迭代）。</summary>
    private readonly List<Entity> _events = new();
    private bool _ranActions;

    /// <summary>绑定的 EntityStore（首次从事件实体缓存，本地验证场景可独立驱动）。</summary>
    private EntityStore? _store;

    protected override void OnUpdate()
    {
        _rulesByType.Clear();
        _universalRules.Clear();
        _expiredRules.Clear();
        _events.Clear();
        _store = null;
        _ranActions = false;

        // 1. 事件收集：只取未处理事件，同时刷新 store，避免跨 tick 沿用已失效的缓存。
        Query.ForEachEntity((ref TriggerEventMarker marker, Entity eventEntity) =>
        {
            if (marker.processed)
                return;

            // 先关闭本批事件的分发窗口；动作执行期间新建的事件不会进入这个快照。
            marker.processed = true;
            _store = eventEntity.Store;
            _events.Add(eventEntity);
        });

        // 2. 规则索引。
        if (_store != null)
        {
            _store.Query<TriggerSpec>().ForEachEntity((ref TriggerSpec spec, Entity ruleEntity) =>
            {
                if (spec.eventTypeId == 0)
                {
                    _universalRules.Add(ruleEntity);
                }
                else
                {
                    if (!_rulesByType.TryGetValue(spec.eventTypeId, out var list))
                    {
                        list = new List<Entity>();
                        _rulesByType.Add(spec.eventTypeId, list);
                    }

                    list.Add(ruleEntity);
                }
            });
        }

        // 3. 事件扫描与匹配。
        foreach (var eventEntity in _events)
        {
            var marker = eventEntity.GetComponent<TriggerEventMarker>();
            // 链深超限：只等 EventCleanupSystem 清理，不再匹配任何规则，避免连锁无限扩散。
            if (marker.chainDepth > TriggerChainRules.MaxDepth)
                continue;

            EvaluateRules(eventEntity, marker.eventTypeId, _universalRules);
            if (_rulesByType.TryGetValue(marker.eventTypeId, out var typedRules))
                EvaluateRules(eventEntity, marker.eventTypeId, typedRules);
        }

        if (_ranActions)
        {
            // 快照外的新事件跳过这一次清理；独立运行清理器时仍能回收普通事件。
            Query.ForEachEntity((ref TriggerEventMarker marker, Entity _) =>
            {
                if (!marker.processed)
                    marker.skipCurrentCleanup = true;
            });
        }

        // 4. 一次性规则实体统一删除（避免迭代中结构变更）。
        foreach (var ruleEntity in _expiredRules)
        {
            if (!ruleEntity.IsNull)
                ruleEntity.DeleteEntity();
        }
    }

    /// <summary>对一组规则执行匹配：策略门禁 → 条件判定 → 动作执行 → 策略消耗。</summary>
    private void EvaluateRules(Entity eventEntity, int eventTypeId, List<Entity> rules)
    {
        foreach (var ruleEntity in rules)
        {
            if (!ruleEntity.TryGetComponent<TriggerSpec>(out var spec))
                continue;

            if (!ruleEntity.TryGetComponent<TriggerRuntime>(out var runtime))
            {
                runtime = new TriggerRuntime();
                ruleEntity.AddComponent(runtime);
            }

            // 优化：策略门禁前移（冷却中/次数耗尽直接跳过，避免白判定条件）
            if (!CanTrigger(spec.policy, ref runtime))
                continue;

            if (!EvaluateConditions(spec, eventEntity, ruleEntity))
                continue;

            ConsumePolicy(spec.policy, ref runtime, ruleEntity);
            ruleEntity.AddComponent(runtime);
            _ranActions |= spec.actions is { Length: > 0 };
            ExecuteActions(spec, eventEntity, ruleEntity);
        }
    }

    /// <summary>策略门禁：冷却未到/次数已满则不触发。</summary>
    private static bool CanTrigger(TriggerPolicy policy, ref TriggerRuntime runtime)
    {
        if (runtime.cooldownRemain > 0f)
            return false;

        return policy.kind switch
        {
            TriggerPolicyKind.Count => runtime.triggerCount < policy.maxCount,
            TriggerPolicyKind.Once => runtime.triggerCount == 0,
            _ => true,
        };
    }

    /// <summary>条件判定：单根 All/Any + 叶子 not（短路优化）。</summary>
    private static bool EvaluateConditions(TriggerSpec spec, Entity eventEntity, Entity ruleEntity)
    {
        if (spec.conditions == null || spec.conditions.Length == 0)
            return true;

        var ctx = new TriggerContext(eventEntity.Store, eventEntity, ruleEntity);

        // 优化：短路判定（All 遇 false 立即返回 / Any 遇 true 立即返回）
        if (spec.combine == ConditionCombine.All)
        {
            foreach (var condition in spec.conditions)
            {
                if (!EvaluateCondition(ctx, condition))
                    return false; // 短路
            }
            return true;
        }
        else // Any
        {
            foreach (var condition in spec.conditions)
            {
                if (EvaluateCondition(ctx, condition))
                    return true; // 短路
            }
            return false;
        }
    }

    /// <summary>单个条件评估：0=恒真，其余走注册表。</summary>
    private static bool EvaluateCondition(TriggerContext ctx, TriggerCondition condition)
    {
        if (condition.conditionId == 0)
            return !condition.not;

        var result = TriggerConditionRegistry.TryGet(condition.conditionId, out var handler)
                     && handler(ctx, condition);
        return condition.not ? !result : result;
    }

    /// <summary>执行动作：注册表生成 Request；禁止 War3 原生调用。</summary>
    private static void ExecuteActions(TriggerSpec spec, Entity eventEntity, Entity ruleEntity)
    {
        if (spec.actions == null || spec.actions.Length == 0)
            return;

        var ctx = new TriggerContext(eventEntity.Store, eventEntity, ruleEntity);
        foreach (var action in spec.actions)
        {
            if (TriggerActionRegistry.TryGet(action.actionId, out var handler))
                handler(ctx, action);
        }
    }

    /// <summary>策略消耗：Cooldown 记冷却、Count 计数、Once 标记删除。</summary>
    private void ConsumePolicy(TriggerPolicy policy, ref TriggerRuntime runtime, Entity ruleEntity)
    {
        switch (policy.kind)
        {
            case TriggerPolicyKind.Once:
                runtime.triggerCount = 1;
                _expiredRules.Add(ruleEntity);
                break;
            case TriggerPolicyKind.Cooldown:
                runtime.cooldownRemain = policy.cooldown;
                break;
            case TriggerPolicyKind.Count:
                runtime.triggerCount++;
                break;
        }
    }
}

/// <summary>
/// 触发器冷却递减系统。
/// 把 Cooldown 策略规则的 cooldownRemain 随时间递减，冷却归零后规则可再次触发。
/// 仅对 ref 字段原地写，符合 Query 循环结构安全规则。
/// </summary>
/// <remarks>order 44：早于 TriggerSystem(131)，保证同帧匹配读取到已递减的冷却值。</remarks>
[SystemRegister(SystemKind.Interval, 44)]
public class TriggerCooldownSystem : QuerySystem<TriggerSpec, TriggerRuntime>
{
    protected override void OnUpdate()
    {
        var deltaTime = Tick.deltaTime;

        Query.ForEachEntity((ref TriggerSpec spec, ref TriggerRuntime runtime, Entity ruleEntity) =>
        {
            if (spec.policy.kind != TriggerPolicyKind.Cooldown)
                return;

            if (runtime.cooldownRemain > 0f)
            {
                runtime.cooldownRemain -= deltaTime;
                if (runtime.cooldownRemain < 0f)
                    runtime.cooldownRemain = 0f;
            }
        });
    }
}

/// <summary>
/// 事件实体清理系统。
/// 普通事件在本轮清理；动作在 131 扫描期间产生的新事件跳过一次清理，下一轮交给监听者。
/// </summary>
/// <remarks>
/// order 132：严格晚于 TriggerSystem 与全部事件监听系统；新增事件监听系统必须 order &lt; 132，否则在清理后读不到普通事件实体。
/// </remarks>
[SystemRegister(SystemKind.Interval, 132)]
public class EventCleanupSystem : QuerySystem<TriggerEventMarker>
{
    private readonly List<Entity> _expired = new();

    protected override void OnUpdate()
    {
        _expired.Clear();
        Query.ForEachEntity((ref TriggerEventMarker marker, Entity eventEntity) =>
        {
            if (marker.skipCurrentCleanup)
            {
                marker.skipCurrentCleanup = false;
                return;
            }

            _expired.Add(eventEntity);
        });

        foreach (var entity in _expired)
        {
            if (!entity.IsNull)
                entity.DeleteEntity();
        }
    }
}
