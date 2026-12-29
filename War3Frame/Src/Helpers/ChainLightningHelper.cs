using System.Collections.Generic;
using Friflo.Engine.ECS;
using War3Frame.Components;

namespace War3Frame;

/// <summary>链式选敌共享逻辑：从主目标开始选取范围内最近、未命中的敌对单位。</summary>
public static class ChainLightningHelper
{
    /// <summary>按跳数上限收集目标序列，首项始终为 firstTarget（若有效）。</summary>
    public static List<Entity> CollectTargets(Entity attacker, Entity firstTarget, int maxJumps, float range)
    {
        var result = new List<Entity>();
        if (firstTarget.IsNull)
            return result;
        maxJumps = maxJumps < 1 ? 1 : maxJumps;

        var hit = new HashSet<Entity>();
        var current = firstTarget;
        for (var jump = 0; jump < maxJumps; jump++)
        {
            if (current.IsNull)
                break;

            result.Add(current);
            hit.Add(current);

            if (jump + 1 >= maxJumps || range <= 0f
                || !current.TryGetComponent<Position>(out var pos))
                break;

            current = FindNextTarget(attacker, hit, pos.x, pos.y, range);
        }
        return result;
    }

    /// <summary>在圆心射程内选取尚未命中的最近敌对单位；无候选返回空实体。</summary>
    public static Entity FindNextTarget(Entity attacker, HashSet<Entity> hit, float x, float y, float radius)
    {
        var candidates = GroupHelper.FindInCircle(attacker, x, y, radius, TargetFilter.EnemyAlive);
        Entity nearest = default;
        var nearestDistSq = float.MaxValue;
        foreach (var candidate in candidates)
        {
            if (candidate.IsNull || candidate == attacker || hit.Contains(candidate))
                continue;
            if (!candidate.TryGetComponent<Position>(out var pos))
                continue;

            var dx = pos.x - x;
            var dy = pos.y - y;
            var distSq = dx * dx + dy * dy;
            if (distSq < nearestDistSq)
            {
                nearestDistSq = distSq;
                nearest = candidate;
            }
        }
        return nearest;
    }

    /// <summary>链式衰减统一边界：负值或非有限值归零，保证攻击链与技能链逐跳一致。</summary>
    public static float NormalizeDecay(float decay)
        => float.IsFinite(decay) && decay >= 0f ? decay : 0f;

    /// <summary>闪电持续时间边界：非有限值/非正数归一到默认 0.2 秒，避免永生句柄。</summary>
    public static float NormalizeDuration(float duration)
        => float.IsFinite(duration) && duration > 0f ? duration : 0.2f;

    /// <summary>创建一条闪电连线请求；位置取实体当前位置，模型代码为空时不创建。</summary>
    public static Entity CreateVisual(EntityStore store, Entity from, Entity to, string codeName,
        float duration, float red = 1f, float green = 1f, float blue = 1f, float alpha = 1f)
    {
        GameContext.RequireSync();
        if (store == null || from.IsNull || to.IsNull || string.IsNullOrWhiteSpace(codeName))
            return default;

        from.TryGetComponent<Position>(out var fromPos);
        to.TryGetComponent<Position>(out var toPos);
        var normalizedDuration = NormalizeDuration(duration);
        return store.CreateEntity(new LightningVisualRequest
        {
            from = from,
            to = to,
            fromX = fromPos.x,
            fromY = fromPos.y,
            fromZ = fromPos.z,
            toX = toPos.x,
            toY = toPos.y,
            toZ = toPos.z,
            codeName = codeName,
            duration = normalizedDuration,
            red = red,
            green = green,
            blue = blue,
            alpha = alpha,
            remaining = normalizedDuration
        });
    }
}
