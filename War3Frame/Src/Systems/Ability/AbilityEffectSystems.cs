using System.Numerics;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Components.AbilityEffectExtend;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Systems;
using War3Frame.TemplateInit;

namespace War3Frame;

/// <summary>
/// 弹道推进系统。
/// 只推进运行时位置与弹道阶段，到达/过期通过请求标记交给后续系统处理。
/// </summary>
[SystemRegister(SystemKind.Interval, 100)]
public class ProjectileSystem : QuerySystem<ProjectileData, EffectSource, EffectTargetInfo, Position, ProjectileRuntimeState>
{
    private readonly List<Entity> _arriveRequests = new();

    // 过期请求管线：当前无写入方，为后续超距 / 超时能力保留（见 openspec
    // remove-dead-projectile-template-hooks 的「预留」章节）。不是死代码，勿清理。
    private readonly List<Entity> _expireRequests = new();

    public ProjectileSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        _arriveRequests.Clear();
        _expireRequests.Clear();
        // EffectHelper.SetPosition 会 AddComponent（结构变更），不能在 Query 迭代内执行：先收集，循环外写回。
        var positionUpdates = new List<(Entity effectEntity, float x, float y, float z)>();
        // 配了 model 但没手动传 effectEntity 时，按起点自动创建弹道视觉（结构变更同样留到循环外）。
        var visualCreates = new List<(Entity projectile, string model, float x, float y, float z)>();

        Query.ForEachEntity((ref ProjectileData projectile, ref EffectSource source,
            ref EffectTargetInfo target, ref Position position,
            ref ProjectileRuntimeState runtimeState, Entity effectEntity) =>
        {
            if (!ProjectileFlowHelper.ShouldProcess(runtimeState))
                return;

            // 攻击弹道没有技能。运行时数值已在创建时写好，跳过会读取 ability 属性的归一化。
            if (!source.ability.IsNull)
                NormalizeProjectileDefaults(ref projectile, ref source, ref target, effectEntity);

            // 非有限 maxDistance 视为无效配置，优先进入过期回收（不推进轨迹，也不触发同帧到达）。
            if (projectile.maxDistanceInvalid)
            {
                _expireRequests.Add(effectEntity);
                return;
            }

            var startedThisFrame = false;
            if (runtimeState.phase == ProjectileLifecyclePhase.PendingStart)
            {
                InitializeProjectileRuntime(ref projectile, ref target, ref position, ref runtimeState);
                runtimeState.phase = ProjectileLifecyclePhase.InFlight;
                startedThisFrame = true;
            }

            var beforeX = position.x;
            var beforeY = position.y;
            var arrived = projectile.trajectoryType switch
            {
                ProjectileTrajectoryType.Linear => UpdateLinear(ref projectile, ref position, ref runtimeState, Tick.deltaTime),
                ProjectileTrajectoryType.Bezier => UpdateBezier(ref projectile, ref target, ref position, ref runtimeState, Tick.deltaTime),
                ProjectileTrajectoryType.Parabolic => UpdateParabolic(ref projectile, ref target, ref position, ref runtimeState, Tick.deltaTime),
                ProjectileTrajectoryType.Sinusoidal => UpdateSinusoidal(ref projectile, ref target, ref position, ref runtimeState, Tick.deltaTime),
                ProjectileTrajectoryType.Spiral => UpdateSpiral(ref projectile, ref target, ref position, ref runtimeState, Tick.deltaTime),
                _ => UpdateTracking(ref projectile, ref target, ref position, Tick.deltaTime)
            };

            if (projectile.trajectoryType != ProjectileTrajectoryType.Linear)
                runtimeState.traveled += HorizontalDistance(beforeX, beforeY, position.x, position.y);
            if (!startedThisFrame)
                runtimeState.elapsedTime += Tick.deltaTime;

            var ownsVisual = !projectile.effectEntity.IsNull
                && projectile.effectEntity.TryGetComponent<ProjectileVisualOwner>(out var visualOwner)
                && visualOwner.projectile == effectEntity;

            if (ownsVisual)
                positionUpdates.Add((projectile.effectEntity, position.x, position.y, position.z));
            else if (startedThisFrame)
                visualCreates.Add((effectEntity, projectile.model, beforeX, beforeY, position.z));

            if (arrived)
            {
                runtimeState.phase = ProjectileLifecyclePhase.ArriveRequested;
                _arriveRequests.Add(effectEntity);
            }
            else if (ShouldExpire(effectEntity, projectile, runtimeState))
            {
                _expireRequests.Add(effectEntity);
            }
        });

        foreach (var (owner, model, x, y, z) in visualCreates)
        {
            if (owner.IsNull || !owner.TryGetComponent<ProjectileData>(out var projectile)
                || !projectile.effectEntity.IsNull
                   && projectile.effectEntity.TryGetComponent<ProjectileVisualOwner>(out var existingOwner)
                   && existingOwner.projectile == owner)
                continue;

            var template = projectile.effectEntity;
            EffectBase templateBase = default;
            var hasTemplate = !template.IsNull && template.TryGetComponent<EffectBase>(out templateBase);
            var visualModel = string.IsNullOrEmpty(projectile.model)
                ? (hasTemplate ? templateBase.model : string.Empty)
                : projectile.model;
            if (string.IsNullOrEmpty(visualModel))
                continue;

            var effectBase = hasTemplate
                ? templateBase
                : new EffectBase
                {
                    model = visualModel,
                    sizeScale = 1f,
                    speed = 1f,
                    visible = true,
                    alpha = 255,
                    red = 255,
                    green = 255,
                    blue = 255,
                    effectType = EffectType.Position
                };
            effectBase.model = visualModel;
            effectBase.effectType = EffectType.Position;

            var visual = owner.Store.CreateEntity(
                effectBase,
                new Position { x = x, y = y, z = z },
                new ProjectileVisualOwner { projectile = owner });

            // 可选缩放：发射器上的 ProjectileModel.scale 优先，未配置时沿用模板/默认值。
            if (owner.TryGetComponent<ProjectileModel>(out var modelData)
                && float.IsFinite(modelData.scale) && modelData.scale > 0f)
            {
                var scaled = visual.GetComponent<EffectBase>();
                scaled.sizeScale = modelData.scale;
                visual.AddComponent(scaled);
            }

            projectile.effectEntity = visual;
            owner.AddComponent(projectile);
        }

        foreach (var (effectEntity, x, y, z) in positionUpdates)
        {
            if (!effectEntity.IsNull)
                EffectHelper.SetPosition(effectEntity, x, y, z);
        }

        ProjectileFlowHelper.ApplyRequests(_arriveRequests, _expireRequests);
    }

    private static void NormalizeProjectileDefaults(ref ProjectileData projectile, ref EffectSource source,
        ref EffectTargetInfo target, Entity effectEntity)
    {
        // speedValue 未配置时回退到 ProjectileSpeed stat；不再读运行时 speed 字段作为 legacy 初值。
        var speedFallback = AbilityHelper.GetFinalValue(source.ability, AbilityHelper.ProjectileSpeed);
        if (!float.IsFinite(speedFallback))
            speedFallback = 0f;
        projectile.speed = ResolveProjectileValue(source, target, effectEntity, projectile.speedValue, speedFallback);
        projectile.arrivalThreshold = ResolveProjectileValue(source, target, effectEntity,
            projectile.arrivalThresholdValue, 0f);
        projectile.maxDistance = ResolveProjectileValue(source, target, effectEntity,
            projectile.maxDistanceValue, 0f, out var maxDistanceNonFinite);
        projectile.maxDistanceInvalid = projectile.maxDistanceValue.hasValue && maxDistanceNonFinite;
        projectile.hitRadius = ResolveProjectileValue(source, target, effectEntity,
            projectile.hitRadiusValue, 0f);

        if (projectile.arrivalThreshold <= 0f)
            projectile.arrivalThreshold = 30f;

        if (projectile.trajectoryType == default)
            projectile.trajectoryType = ProjectileTrajectoryType.Tracking;
    }

    /// <summary>
    /// 解析弹道数值：仅非有限结果回退安全值，未知公式等配置错误继续抛出（不静默撤掉 maxDistance 等回收条件）。
    /// </summary>
    private static float ResolveProjectileValue(EffectSource source, EffectTargetInfo target, Entity effectEntity,
        EffectValueSpec value, float fallback)
    {
        return EffectFormulaRegistry.ResolveFiniteFallback(
            source.caster, source.ability, target.targetUnit, effectEntity, value, fallback);
    }

    private static float ResolveProjectileValue(EffectSource source, EffectTargetInfo target, Entity effectEntity,
        EffectValueSpec value, float fallback, out bool nonFinite)
    {
        return EffectFormulaRegistry.ResolveFiniteFallback(
            source.caster, source.ability, target.targetUnit, effectEntity, value, fallback, out nonFinite);
    }

    private static void InitializeProjectileRuntime(ref ProjectileData projectile, ref EffectTargetInfo target,
        ref Position position, ref ProjectileRuntimeState runtimeState)
    {
        // Linear 轨迹只在启动时确定方向，后续按该方向飞行直到最大距离。
        if (projectile.trajectoryType == ProjectileTrajectoryType.Linear)
        {
            var dx = target.targetX - position.x;
            var dy = target.targetY - position.y;
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            if (dist > float.Epsilon)
            {
                runtimeState.dirX = dx / dist;
                runtimeState.dirY = dy / dist;
            }
        }
    }

    /// <summary>
    /// 本帧未到达，且超距或超时成立时才收集过期请求。已到达或已过期的实体不再写入。
    /// </summary>
    private static bool ShouldExpire(Entity effectEntity, ProjectileData projectile, ProjectileRuntimeState runtimeState)
    {
        if (effectEntity.HasComponent<ProjectileArriveRequest>()
            || effectEntity.Tags.Has<ProjectileArrived>()
            || effectEntity.Tags.Has<EffectExpired>())
            return false;

        var invalidDistance = projectile.maxDistanceInvalid;
        var outOfRange = projectile.maxDistance > 0f && runtimeState.traveled >= projectile.maxDistance;
        var timedOut = effectEntity.TryGetComponent<ProjectileLifetime>(out var lifetime)
            && lifetime.maxLifetime > 0f
            && runtimeState.elapsedTime >= lifetime.maxLifetime;
        return invalidDistance || outOfRange || timedOut;
    }

    private static float HorizontalDistance(float fromX, float fromY, float toX, float toY)
    {
        var dx = toX - fromX;
        var dy = toY - fromY;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static bool UpdateTracking(ref ProjectileData projectile, ref EffectTargetInfo target, ref Position position,
        float deltaTime)
    {
        var tx = target.targetX;
        var ty = target.targetY;
        if (!target.targetUnit.IsNull && target.targetUnit.TryGetComponent<Position>(out var targetPos))
        {
            tx = targetPos.x;
            ty = targetPos.y;
            target.targetX = tx;
            target.targetY = ty;
        }

        var dx = tx - position.x;
        var dy = ty - position.y;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        // 距离被本帧步长夹到阈值上时仍算到达，避免停在目标点却永不命中。
        if (dist <= projectile.arrivalThreshold)
            return true;

        var move = MathF.Min(projectile.speed * deltaTime, dist);
        position.x += dx / dist * move;
        position.y += dy / dist * move;
        return false;
    }

    private static bool UpdateLinear(ref ProjectileData projectile, ref Position position,
        ref ProjectileRuntimeState runtimeState, float deltaTime)
    {
        if (projectile.maxDistance <= 0f)
        {
            var unlimited = projectile.speed * deltaTime;
            position.x += runtimeState.dirX * unlimited;
            position.y += runtimeState.dirY * unlimited;
            runtimeState.traveled += unlimited;
            return false;
        }

        var remaining = MathF.Max(0f, projectile.maxDistance - runtimeState.traveled);
        var move = MathF.Min(projectile.speed * deltaTime, remaining);
        position.x += runtimeState.dirX * move;
        position.y += runtimeState.dirY * move;
        runtimeState.traveled += move;
        return false;
    }

    private static bool UpdateBezier(ref ProjectileData projectile, ref EffectTargetInfo target,
        ref Position position, ref ProjectileRuntimeState runtimeState, float deltaTime)
    {
        return UpdateCurve(projectile.speed, target.targetX, target.targetY, ref position, ref runtimeState,
            CurveKind.Bezier, deltaTime);
    }

    private static bool UpdateParabolic(ref ProjectileData projectile, ref EffectTargetInfo target,
        ref Position position, ref ProjectileRuntimeState runtimeState, float deltaTime)
    {
        return UpdateCurve(projectile.speed, target.targetX, target.targetY, ref position, ref runtimeState,
            CurveKind.Parabolic, deltaTime);
    }

    private static bool UpdateSinusoidal(ref ProjectileData projectile, ref EffectTargetInfo target,
        ref Position position, ref ProjectileRuntimeState runtimeState, float deltaTime)
    {
        return UpdateCurve(projectile.speed, target.targetX, target.targetY, ref position, ref runtimeState,
            CurveKind.Sinusoidal, deltaTime);
    }

    private static bool UpdateSpiral(ref ProjectileData projectile, ref EffectTargetInfo target,
        ref Position position, ref ProjectileRuntimeState runtimeState, float deltaTime)
    {
        return UpdateCurve(projectile.speed, target.targetX, target.targetY, ref position, ref runtimeState,
            CurveKind.Spiral, deltaTime);
    }

    private enum CurveKind
    {
        Bezier,
        Parabolic,
        Sinusoidal,
        Spiral
    }

    private static bool UpdateCurve(float speed, float targetX, float targetY,
        ref Position position, ref ProjectileRuntimeState runtimeState, CurveKind kind, float deltaTime)
    {
        // 曲线类轨迹使用统一进度推进，避免每种曲线重复生命周期逻辑。
        // 起点在首帧锁定：进度 t 是相对整段路程的累计值，必须配固定起点插值，否则每帧按剩余距离再插值会越飞越快。
        if (!runtimeState.startInitialized)
        {
            runtimeState.startX = position.x;
            runtimeState.startY = position.y;
            runtimeState.startZ = position.z;
            runtimeState.startInitialized = true;
        }

        var start = new Vector3(runtimeState.startX, runtimeState.startY, runtimeState.startZ);
        var end = new Vector3(targetX, targetY, runtimeState.startZ);
        var totalDist = MathF.Max(Vector3.Distance(start, end), 1f);
        runtimeState.normalizedProgress = MathF.Min(1f, runtimeState.normalizedProgress + speed * deltaTime / totalDist);
        var t = runtimeState.normalizedProgress;

        var linear = Vector3.Lerp(start, end, t);
        var direction = Vector3.Normalize(end - start);
        if (float.IsNaN(direction.X) || float.IsNaN(direction.Y))
            direction = Vector3.UnitX;
        var perpendicular = new Vector3(-direction.Y, direction.X, 0f);
        var offset = Vector3.Zero;

        switch (kind)
        {
            case CurveKind.Bezier:
                if (runtimeState.controlPoint1 == default && runtimeState.controlPoint2 == default)
                {
                    var mid = (start + end) * 0.5f;
                    var arc = totalDist * 0.3f;
                    runtimeState.controlPoint1 = Vector3.Lerp(start, mid, 0.5f) + perpendicular * arc;
                    runtimeState.controlPoint2 = Vector3.Lerp(mid, end, 0.5f) + perpendicular * arc;
                }

                var oneMinusT = 1f - t;
                linear = oneMinusT * oneMinusT * oneMinusT * start +
                         3f * oneMinusT * oneMinusT * t * runtimeState.controlPoint1 +
                         3f * oneMinusT * t * t * runtimeState.controlPoint2 +
                         t * t * t * end;
                break;
            case CurveKind.Parabolic:
                offset = new Vector3(0f, 0f, 4f * totalDist * 0.4f * t * (1f - t));
                break;
            case CurveKind.Sinusoidal:
                offset = perpendicular * (MathF.Sin(t * MathF.PI * 3f) * totalDist * 0.15f);
                break;
            case CurveKind.Spiral:
                var radius = totalDist * 0.2f * (1f - t);
                var angle = t * MathF.PI * 6f;
                offset = perpendicular * (MathF.Cos(angle) * radius) + new Vector3(0f, 0f, MathF.Sin(angle) * radius);
                break;
        }

        var final = linear + offset;
        position.x = final.X;
        position.y = final.Y;
        position.z = final.Z;
        return t >= 1f;
    }
}

/// <summary>
/// 弹道生命周期应用系统。
/// 将 ProjectileSystem 产生的请求标记转换为 Arrived / Expired 状态并执行到达结算。
/// </summary>
[SystemRegister(SystemKind.Interval, 102)]
public class ProjectileLifecycleApplySystem : QuerySystem<ProjectileRuntimeState, EffectSource, EffectTargetInfo, Position>
{
    public ProjectileLifecycleApplySystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        var toArrive = new List<Entity>();
        var toExpire = new List<Entity>();

        Query.ForEachEntity((ref ProjectileRuntimeState runtimeState, ref EffectSource source,
            ref EffectTargetInfo target, ref Position pos, Entity effectEntity) =>
        {
            if (effectEntity.HasComponent<ProjectileArriveRequest>())
                toArrive.Add(effectEntity);

            if (effectEntity.HasComponent<ProjectileExpireRequest>())
                toExpire.Add(effectEntity);
        });

        foreach (var effectEntity in toArrive)
        {
            if (!effectEntity.TryGetComponent<ProjectileRuntimeState>(out var runtimeState) ||
                !effectEntity.TryGetComponent<EffectSource>(out var source) ||
                !effectEntity.TryGetComponent<EffectTargetInfo>(out var target) ||
                !effectEntity.TryGetComponent<Position>(out var pos))
            {
                continue;
            }

            runtimeState.phase = ProjectileLifecyclePhase.Arrived;
            effectEntity.AddComponent(runtimeState);
            effectEntity.RemoveComponent<ProjectileArriveRequest>();
            if (!effectEntity.Tags.Has<ProjectileArrived>())
                effectEntity.AddTag<ProjectileArrived>();

            ProjectileFlowHelper.DestroyProjectileVisual(effectEntity);
            if (effectEntity.TryGetComponent<ProjectileData>(out var projectile) && projectile.arriveEffect != null)
                AbilityEffectHelper.CreateArriveEffect(effectEntity, projectile.arriveEffect, pos);
            if (!EffectSettlementHelper.HasSettlementPayload(effectEntity))
                effectEntity.AddTag<EffectCompleted>();
            effectEntity.AddComponent(runtimeState);
        }

        // 过期结算分支：当前无写入方（ProjectileExpireRequest 暂无来源），
        // 为后续超距 / 超时能力保留。不是死代码，勿清理。
        foreach (var effectEntity in toExpire)
        {
            if (effectEntity.Tags.Has<ProjectileArrived>() || toArrive.Contains(effectEntity))
                continue;

            if (effectEntity.TryGetComponent<ProjectileRuntimeState>(out var runtimeState))
            {
                runtimeState.phase = ProjectileLifecyclePhase.Expired;
                effectEntity.AddComponent(runtimeState);
            }

            effectEntity.RemoveComponent<ProjectileExpireRequest>();
            ProjectileFlowHelper.DestroyProjectileVisual(effectEntity);
            effectEntity.AddTag<EffectExpired>();
            EmitProjectileExpired(effectEntity);
        }
    }

    /// <summary>
    /// 发出独立过期事实。监听者不得删除该实体，由事件清理系统回收。
    /// </summary>
    private static void EmitProjectileExpired(Entity effectEntity)
    {
        var source = effectEntity.TryGetComponent<EffectSource>(out var effectSource)
            ? effectSource.caster
            : default;
        var target = effectEntity.TryGetComponent<EffectTargetInfo>(out var effectTarget)
            ? effectTarget.targetUnit
            : default;
        var expiredEvent = effectEntity.Store.CreateEntity(new ProjectileExpiredEvent
        {
            projectile = effectEntity,
            source = source,
            target = target
        });
        expiredEvent.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<ProjectileExpiredEvent>(),
            source = source,
            target = target,
            chainDepth = TriggerChainRules.DepthOf(effectEntity)
        });
    }
}

/// <summary>
/// 视觉特效步骤系统。
/// 只把技能效果链中的视觉描述转换为 ECS 特效实体或销毁请求，原生调用仍由 EffectNativeSystem 执行。
/// </summary>
[SystemRegister(SystemKind.Interval, 109)]
public class EffectVisualSystem : QuerySystem<EffectVisualData, EffectSource, EffectTargetInfo>
{
    public EffectVisualSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        // 视觉步骤会创建/销毁实体并增删组件（结构变更）：先收集，循环外处理。
        var pending = new List<Entity>();
        Query.ForEachEntity((ref EffectVisualData visual, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (ProjectileFlowHelper.HasPendingProjectile(effectEntity))
                return;

            pending.Add(effectEntity);
        });

        foreach (var effectEntity in pending)
        {
            if (!effectEntity.IsNull)
                ProcessVisual(effectEntity);
        }
    }

    /// <summary>
    /// 在查询结束后执行单个视觉步骤（读取组件、创建特效实体、标记完成）。
    /// </summary>
    private static void ProcessVisual(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<EffectVisualData>(out var visual)
            || !effectEntity.TryGetComponent<EffectSource>(out var source)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        var current = GetCurrentVisualStep(visual);
        if (effectEntity.HasComponent<AreaSearchData>() && NeedsResolvedTarget(current.kind) && target.targetUnit.IsNull)
            return;

        if (current.kind == EffectVisualKind.RemoveByKey)
        {
            RemoveLinkedEffects(source.caster, current.key);
            CompleteCurrentVisual(effectEntity, visual);
            return;
        }

        var duration = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            current.duration,
            current.fallbackDuration);
        var visualEntity = CreateVisualEntity(current, source, target, duration);
        if (visualEntity.HasValue && !string.IsNullOrEmpty(current.key))
        {
            visualEntity.Value.AddComponent(new EffectVisualLink
            {
                owner = source.caster,
                key = current.key
            });
        }

        CompleteCurrentVisual(effectEntity, visual);
    }

    /// <summary>
    /// 取得当前应执行的视觉步骤；兼容单步 payload 与多步队列两种形态。
    /// </summary>
    private static EffectVisualStepSpec GetCurrentVisualStep(EffectVisualData visual)
    {
        if (visual.steps != null && visual.nextIndex >= 0 && visual.nextIndex < visual.steps.Count)
            return visual.steps[visual.nextIndex];

        return new EffectVisualStepSpec
        {
            kind = visual.kind,
            model = visual.model,
            key = visual.key,
            attachPoint = visual.attachPoint,
            duration = visual.durationValue,
            fallbackDuration = visual.duration,
            hasPoint = visual.hasPoint,
            x = visual.x,
            y = visual.y,
            z = visual.z
        };
    }

    /// <summary>
    /// 标记当前视觉步骤完成；队列未结束时推进索引，结束时完成视觉 payload。
    /// </summary>
    private static void CompleteCurrentVisual(Entity effectEntity, EffectVisualData visual)
    {
        if (visual.steps == null)
        {
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(EffectVisualData));
            return;
        }

        visual.nextIndex++;
        if (visual.nextIndex >= visual.steps.Count)
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(EffectVisualData));
        else
            effectEntity.AddComponent(visual);
    }

    /// <summary>
    /// 判断视觉步骤是否必须等待区域/线形搜索生成具体目标后才能执行。
    /// </summary>
    private static bool NeedsResolvedTarget(EffectVisualKind kind)
    {
        return kind is EffectVisualKind.AttachTarget or EffectVisualKind.AttachEachTarget;
    }

    /// <summary>
    /// 根据视觉步骤创建 ECS 特效实体；不直接执行任何 War3 原生调用。
    /// </summary>
    private static Entity? CreateVisualEntity(EffectVisualStepSpec visual, EffectSource source,
        EffectTargetInfo target, float duration)
    {
        switch (visual.kind)
        {
            case EffectVisualKind.Point:
                var x = visual.hasPoint ? visual.x : target.targetX;
                var y = visual.hasPoint ? visual.y : target.targetY;
                var z = visual.hasPoint ? visual.z : 0f;
                return EffectHelper.CreatePosition(visual.model, x, y, z, duration);
            case EffectVisualKind.TargetPoint:
                return EffectHelper.CreatePosition(visual.model, target.targetX, target.targetY, 0f, duration);
            case EffectVisualKind.AttachCaster:
            case EffectVisualKind.AttachOwner:
                return source.caster.IsNull
                    ? null
                    : EffectHelper.CreateAttached(source.caster, visual.model, visual.attachPoint, duration);
            case EffectVisualKind.AttachTarget:
            case EffectVisualKind.AttachEachTarget:
                return target.targetUnit.IsNull
                    ? null
                    : EffectHelper.CreateAttached(target.targetUnit, visual.model, visual.attachPoint, duration);
            default:
                return null;
        }
    }

    /// <summary>
    /// 按 owner 与 key 请求销毁长期视觉特效，避免同名 key 跨单位误删。
    /// </summary>
    private static void RemoveLinkedEffects(Entity owner, string? key)
    {
        if (owner.IsNull || string.IsNullOrEmpty(key))
            return;

        // Destroy 会 AddComponent（结构变更），不能在查询循环内执行：先收集，循环外销毁。
        var matched = new List<Entity>();
        owner.Store.Query<EffectVisualLink>().ForEachEntity((ref EffectVisualLink link, Entity visualEntity) =>
        {
            if (link.owner == owner && link.key == key)
                matched.Add(visualEntity);
        });

        foreach (var visualEntity in matched)
        {
            if (!visualEntity.IsNull)
                EffectHelper.Destroy(visualEntity, hideFirst: true);
        }
    }
}

/// <summary>
/// 区域搜索系统。
/// 只负责选出目标并生成子 effect；具体伤害、治疗和 Buff 仍由结算系统处理。
/// </summary>
[SystemRegister(SystemKind.Interval, 110)]
public class AreaSearchSystem : QuerySystem<AreaSearchData, EffectSource, EffectTargetInfo>
{
    public AreaSearchSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        // 区域搜索会创建子 effect 并打完成标记（结构变更）：先收集，循环外处理。
        var pending = new List<Entity>();
        Query.ForEachEntity((ref AreaSearchData area, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (ProjectileFlowHelper.HasPendingProjectile(effectEntity))
                return;

            pending.Add(effectEntity);
        });

        foreach (var effectEntity in pending)
        {
            if (!effectEntity.IsNull)
                ProcessArea(effectEntity);
        }
    }

    private static void ProcessArea(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<AreaSearchData>(out var area)
            || !effectEntity.TryGetComponent<EffectSource>(out var source)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        // 施法者已删除时没有有效的队伍过滤上下文：本步直接完成，交给清理系统回收。
        if (source.caster.IsNull)
        {
            effectEntity.AddTag<EffectCompleted>();
            return;
        }

        var sourceAbility = source.ability;
        var radius = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            area.radiusValue,
            () => AbilityHelper.GetRadius(sourceAbility));
        var centerX = area.centerX == 0f && area.centerY == 0f ? target.targetX : area.centerX;
        var centerY = area.centerX == 0f && area.centerY == 0f ? target.targetY : area.centerY;

        var targets = GroupHelper.FindInCircle(
            source.caster,
            centerX,
            centerY,
            radius,
            area.filter,
            area.customFilterId,
            area.maxTargets);

        foreach (var targetUnit in targets)
        {
            AbilityEffectHelper.CreateChildEffect(effectEntity, targetUnit);
        }

        effectEntity.AddTag<EffectCompleted>();
    }
}

/// <summary>
/// 线形搜索系统。
/// 复用 GroupHelper.FindInLine 生成子 effect，并把火焰等接触语义转为显式区域反应请求。
/// </summary>
[SystemRegister(SystemKind.Interval, 111)]
public class LineSearchSystem : QuerySystem<LineSearchData, EffectSource, EffectTargetInfo>
{
    public LineSearchSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        // 线形搜索会创建子 effect、发区域反应请求并打完成标记（结构变更）：先收集，循环外处理。
        var pending = new List<Entity>();
        Query.ForEachEntity((ref LineSearchData line, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (ProjectileFlowHelper.HasPendingProjectile(effectEntity))
                return;

            pending.Add(effectEntity);
        });

        foreach (var effectEntity in pending)
        {
            if (!effectEntity.IsNull)
                ProcessLine(effectEntity);
        }
    }

    private static void ProcessLine(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<LineSearchData>(out var line)
            || !effectEntity.TryGetComponent<EffectSource>(out var source)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        // 施法者已删除时没有有效起点与队伍上下文：本步不再生成目标，直接完成。
        if (source.caster.IsNull || !source.caster.TryGetComponent<Position>(out var casterPos))
        {
            effectEntity.AddTag<EffectCompleted>();
            return;
        }

        var legacyRange = line.range;
        var sourceAbility = source.ability;
        var range = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            line.rangeValue,
            () => legacyRange > 0f ? legacyRange : AbilityHelper.GetCastRange(sourceAbility));
        var width = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            line.widthValue,
            line.width);

        var end = ResolveLineEnd(casterPos.x, casterPos.y, target.targetX, target.targetY, range);
        var targets = GroupHelper.FindInLine(
            source.caster,
            casterPos.x,
            casterPos.y,
            end.x,
            end.y,
            width,
            line.filter,
            line.customFilterId,
            line.maxTargets);

        foreach (var targetUnit in targets)
        {
            AbilityEffectHelper.CreateChildEffect(effectEntity, targetUnit);
        }

        if (line.reactionTag != GroundAreaTag.None)
            GroundAreaQueryHelper.EmitLineContactRequests(source.caster, effectEntity, casterPos.x, casterPos.y, end.x, end.y, width, line.reactionTag);

        effectEntity.AddTag<EffectCompleted>();
    }

    private static (float x, float y) ResolveLineEnd(float startX, float startY, float targetX, float targetY, float range)
    {
        var dx = targetX - startX;
        var dy = targetY - startY;
        var dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist <= float.Epsilon)
            return (startX + range, startY);

        return (startX + dx / dist * range, startY + dy / dist * range);
    }
}

/// <summary>
/// 地面区域创建系统。
/// 把一次性效果 payload 转换成独立 ECS 区域实体，区域位置来自目标点。
/// </summary>
[SystemRegister(SystemKind.Interval, 112)]
public class GroundAreaCreateSystem : QuerySystem<GroundAreaCreateData, EffectSource, EffectTargetInfo>
{
    private readonly List<(GroundAreaCreateData create, EffectSource source, EffectTargetInfo target, Entity effect)> _pending = new();

    public GroundAreaCreateSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref GroundAreaCreateData create, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (!EffectSettlementHelper.CanSettle(effectEntity))
                return;
            _pending.Add((create, source, target, effectEntity));
        });

        foreach (var pending in _pending)
            CreateArea(pending.create, pending.source, pending.target, pending.effect);
    }

    /// <summary>
    /// 在查询结束后创建区域并传播来源，避免查询期间执行结构变更。
    /// </summary>
    private static void CreateArea(GroundAreaCreateData create, EffectSource source,
        EffectTargetInfo target, Entity effectEntity)
    {
        if (effectEntity.IsNull)
            return;

        // 施法者已删除：不再创建依赖其队伍/属性上下文的区域，标记完成交清理系统回收。
        if (source.caster.IsNull)
        {
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(GroundAreaCreateData));
            return;
        }

        var sourceAbility = source.ability;
        var legacyRadius = create.radius;
        var radius = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            create.radiusValue,
            () => legacyRadius > 0f ? legacyRadius : AbilityHelper.GetRadius(sourceAbility));
        var duration = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            create.durationValue,
            create.duration);

        var area = effectEntity.Store.CreateEntity(
new GroundAreaData { tags = create.tags, radius = radius, radiusValue = create.radiusValue },
            new GroundAreaSource { caster = source.caster, ability = source.ability, sourceEffect = effectEntity },
            Duration.Create(duration),
            new Position { x = target.targetX, y = target.targetY, z = 0f });

        if (effectEntity.TryGetComponent<ItemEffectOrigin>(out var itemOrigin))
            area.AddComponent(itemOrigin);
        if (effectEntity.TryGetComponent<TriggerChain>(out var effectChain))
            area.AddComponent(effectChain);
        if (!string.IsNullOrEmpty(create.buff.buffId))
        {
            // 发射器：地面区域以自身 Position 为几何中心，同时把施法者作为关系 owner。
            var auraBuff = create.buff;
            auraBuff.caster = source.caster;
            auraBuff.ability = source.ability;

            area.AddComponent(new AuraAnchor { owner = source.caster, followOwner = false });
            area.AddComponent(new AuraShape { radius = radius });
            area.AddComponent(new AuraFilter { filter = TargetFilter.EnemyAlive });
            area.AddComponent(auraBuff);
            area.AddComponent(new AuraPolicy { updateInterval = 0.05f, timeSinceUpdate = 0.05f });
        }
        if (create.periodicDamage.enabled)
            area.AddComponent(create.periodicDamage);
        if (create.reaction.enabled)
            area.AddComponent(create.reaction);

        EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(GroundAreaCreateData));
    }
}

/// <summary>
/// 伤害效果转请求系统。
/// 这里只产生 DamageRequest，不直接扣血；实际属性修改在 DamageResolveSystem。
/// </summary>
[SystemRegister(SystemKind.Interval, 120)]
public class DamageEffectSystem : QuerySystem<DamageEffectData, EffectSource, EffectTargetInfo>
{
    public DamageEffectSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        // CreateEntity 允许在循环内，但 MarkSettlementDone 的结构变更不允许：统一先收集、循环外结算。
        var pending = new List<Entity>();
        Query.ForEachEntity((ref DamageEffectData damageData, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (!EffectSettlementHelper.CanSettle(effectEntity))
                return;
            pending.Add(effectEntity);
        });

        foreach (var effectEntity in pending)
        {
            if (!effectEntity.IsNull)
                ProcessDamage(effectEntity);
        }
    }

    private static void ProcessDamage(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<DamageEffectData>(out var damageData)
            || !effectEntity.TryGetComponent<EffectSource>(out var source)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        if (target.targetUnit.IsNull)
        {
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(DamageEffectData));
            return;
        }

        var sourceAbility = source.ability;
        // delegate 是高级自定义覆盖；普通技能走 EffectValueSpec 的 formulaId/statId。
        var amount = damageData.damageFunc != null
            ? damageData.damageFunc(source.caster, source.ability, target.targetUnit, damageData)
            : EffectFormulaRegistry.Resolve(
                source.caster,
                source.ability,
                target.targetUnit,
                effectEntity,
                damageData.value,
                () => AbilityHelper.GetDamageAmount(sourceAbility));

        effectEntity.Store.CreateEntity(new DamageRequest
        {
            source = source.caster,
            target = target.targetUnit,
            damage = new DamageBase
            {
                damage = amount,
                damageType = damageData.damageType,
                damageSrc = damageData.damageSrc,
                source = source.caster,
                target = target.targetUnit
            }
        }, new TriggerChain { depth = TriggerChainRules.DepthOf(effectEntity) });

        EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(DamageEffectData));
    }
}

/// <summary>
/// 治疗效果转请求系统。
/// 这里只产生 HealRequest，实际生命值修改在 HealResolveSystem。
/// </summary>
[SystemRegister(SystemKind.Interval, 121)]
public class HealEffectSystem : QuerySystem<HealEffectData, EffectSource, EffectTargetInfo>
{
    public HealEffectSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        // MarkSettlementDone 的结构变更不允许在循环内执行：统一先收集、循环外结算。
        var pending = new List<Entity>();
        Query.ForEachEntity((ref HealEffectData heal, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (!EffectSettlementHelper.CanSettle(effectEntity))
                return;
            pending.Add(effectEntity);
        });

        foreach (var effectEntity in pending)
        {
            if (!effectEntity.IsNull)
                ProcessHeal(effectEntity);
        }
    }

    private static void ProcessHeal(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<HealEffectData>(out var heal)
            || !effectEntity.TryGetComponent<EffectSource>(out var source)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        if (target.targetUnit.IsNull)
        {
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(HealEffectData));
            return;
        }

        var legacyHealAmount = heal.amount;
        var sourceAbility = source.ability;
        var amount = heal.healFunc != null
            ? heal.healFunc(source.caster, source.ability, target.targetUnit, heal)
            : EffectFormulaRegistry.Resolve(
                source.caster,
                source.ability,
                target.targetUnit,
                effectEntity,
                heal.value,
                () => legacyHealAmount > 0f
                    ? legacyHealAmount
                    : AbilityHelper.GetHealAmount(sourceAbility));

        effectEntity.Store.CreateEntity(new HealRequest
        {
            source = source.caster,
            target = target.targetUnit,
            amount = amount
        }, new TriggerChain { depth = TriggerChainRules.DepthOf(effectEntity) });

        EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(HealEffectData));
    }
}

/// <summary>
/// Buff 效果转请求系统。
/// 这里只表达“要施加 Buff”的意图，实际 Buff 实体和属性修改由 resolver/helper 完成。
/// </summary>
[SystemRegister(SystemKind.Interval, 122)]
public class BuffEffectSystem : QuerySystem<ApplyBuffData, EffectSource, EffectTargetInfo>
{
    public BuffEffectSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        // MarkSettlementDone 的结构变更不允许在循环内执行：统一先收集、循环外结算。
        var pending = new List<Entity>();
        Query.ForEachEntity((ref ApplyBuffData buffData, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (!EffectSettlementHelper.CanSettle(effectEntity))
                return;
            pending.Add(effectEntity);
        });

        foreach (var effectEntity in pending)
        {
            if (!effectEntity.IsNull)
                ProcessBuff(effectEntity);
        }
    }

    private static void ProcessBuff(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<ApplyBuffData>(out var buffData)
            || !effectEntity.TryGetComponent<EffectSource>(out var source)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        if (target.targetUnit.IsNull)
        {
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(ApplyBuffData));
            return;
        }

        if (buffData.buffSteps is { Count: > 0 })
        {
            foreach (var step in buffData.buffSteps)
                CreateBuffRequest(effectEntity, source, target, step, 0f, 0f);
        }
        else
        {
            CreateBuffRequest(effectEntity, source, target, new BuffEffectStepSpec
            {
                buffId = buffData.buffId,
                duration = buffData.durationValue,
                attrTypeId = buffData.attrTypeId,
                modifyType = buffData.modifyType,
                value = buffData.modifyValue,
                refreshBehavior = buffData.refreshBehavior,
                icon = buffData.icon,
                tickInterval = buffData.tickInterval,
                tickActionId = buffData.tickActionId,
                tickValue = buffData.tickValue,
                tags = buffData.tags,
                kind = buffData.kind
            }, buffData.duration, buffData.value);
        }

        EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(ApplyBuffData));
    }

    /// <summary>按单个 Buff 步骤解析时长/数值并生成 BuffApplyRequest；fallback 保留直接挂 ApplyBuffData 时的旧兜底语义。</summary>
    private static void CreateBuffRequest(Entity effectEntity, EffectSource source, EffectTargetInfo target,
        BuffEffectStepSpec step, float fallbackDuration, float fallbackValue)
    {
        var duration = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            step.duration,
            fallbackDuration);

        var value = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            target.targetUnit,
            effectEntity,
            step.value,
            fallbackValue);

        effectEntity.Store.CreateEntity(new BuffApplyRequest
        {
            source = source.caster,
            target = target.targetUnit,
            effectEntity = effectEntity,
            buffId = step.buffId,
            attrTypeId = step.attrTypeId,
            modifyType = step.modifyType,
            value = value,
            duration = duration,
            refreshBehavior = step.refreshBehavior,
            icon = step.icon,
            tickInterval = step.tickInterval,
            tickActionId = step.tickActionId,
            tickValue = step.tickValue,
            tags = step.tags,
            kind = step.kind
        }, new TriggerChain { depth = TriggerChainRules.DepthOf(effectEntity) });
    }
}

/// <summary>
/// 伤害结算系统（结算管线入口）。
/// 统一结算点：PreCheck（空目标/无敌免疫拦截）→ 伤害计算器（暴击+减免）→ 护盾吸收 → 扣血 → DamageEvent → PostProcess（吸血/反射）→ 死亡判定。
/// 分层：除 War3Random（Native 同步随机例外，见 Helpers/War3Random.cs）外不直接调原生 API；
/// 护盾/吸血/反射均为注册表内置处理器，本系统不内联其业务分支。
/// Friflo 约束：Query 迭代内禁止结构变更（AddComponent/CreateEntity/DeleteEntity 均会触发 StructuralChangeException），
/// 故本系统先收集 request 快照，循环结束后统一执行结算与删除。
/// </summary>
[SystemRegister(SystemKind.Interval, 125)]
public class DamageResolveSystem : QuerySystem<DamageRequest>
{
    protected override void OnUpdate()
    {
        // 1. 收集待结算请求（含快照），避免在 Query 迭代内做任何结构变更。
        var pending = new List<(DamageRequest request, Entity requestEntity)>();
        Query.ForEachEntity((ref DamageRequest request, Entity requestEntity) =>
        {
            pending.Add((request, requestEntity));
        });

        // 2. 统一结算（循环外：ModifyCurrent 的 AddComponent、CreateEntity、DeleteEntity 均为结构变更）。
        foreach (var (request, requestEntity) in pending)
        {
            if (request.target.IsNull)
            {
                requestEntity.DeleteEntity();
                continue;
            }

            // ---------- 1. PreCheck ----------
            var ctx = new DamageContext
            {
                source = request.source,
                target = request.target,
                damageType = request.damage.damageType,
                damageSrc = request.damage.damageSrc,
                baseDamage = request.damage.damage,
                preMitigation = request.damage.damage,
                chainDepth = TriggerChainRules.DepthOf(requestEntity)
            };

            // 无敌拦截（Invulnerable 叠加态 >0）：伤害为 0、不扣血、仍发事件，供 UI/触发器感知"免疫"。
            var invulnerable = AttributeHelper.GetFinalValue(request.target, AttributeHelper.Invulnerable);
            if (invulnerable > 0f)
            {
                ctx.isImmune = true;
                ctx.finalDamage = 0f;
                ctx.preMitigation = 0f;
            }
            else
            {
                // ---------- 2. Calculator（ExecCalc）：暴击 + 减免内聚 ----------
                var calcKey = request.damage.calcKey > 0
                    ? request.damage.calcKey
                    : DamageCalculatorRegistry.GetDefaultKey(request.damage.damageType);
                var calculator = DamageCalculatorRegistry.TryGet(calcKey);
                if (calculator != null)
                {
                    calculator(ref ctx, request.target.Store);
                }
                else
                {
                    // 未注册计算器：兜底为历史裸扣语义（无减免），保证不因缺注册而异常。
                    ctx.mitigation = 0f;
                    ctx.finalDamage = MathF.Max(0f, ctx.preMitigation);
                }
            }

            // ---------- 3. 护盾吸收（Apply 前）：仅非免疫路径；唯一允许改 absorbed / finalDamage 的内置段 ----------
            if (!ctx.isImmune)
                DamagePostProcessRegistry.RunAbsorb(ref ctx, request.target.Store);

            // ---------- 4. Apply ----------
            var finalDamage = ctx.isImmune ? 0f : ctx.finalDamage;
            // ModifyCurrent 对缺失属性返回 0，必须先区分"没有生命属性"与"生命归零"。
            var hasHealth = AttributeHelper.TryGetAttr(request.target, AttributeHelper.Health, out _);
            var remaining = AttributeHelper.ModifyCurrent(request.target, AttributeHelper.Health, -finalDamage);

            // ---------- 5. DamageEvent ----------
            var damageEvent = request.target.Store.CreateEntity(new DamageEvent
            {
                source = request.source,
                target = request.target,
                damage = request.damage,
                finalDamage = finalDamage,
                remainingHealth = remaining,
                isCrit = ctx.isCrit,
                mitigatedAmount = ctx.isImmune ? ctx.preMitigation : ctx.mitigation,
                isImmune = ctx.isImmune,
                absorbed = ctx.absorbed,
            });
            damageEvent.AddComponent(new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<DamageEvent>(),
                source = request.source,
                target = request.target,
                chainDepth = TriggerChainRules.DepthOf(requestEntity)
            });

            // ---------- 6. PostProcess 钩子位（Event 后、死亡判定前）：吸血/反射及外部扩展 ----------
            // 语义约束见 Helpers/DamagePostProcessRegistry.cs；反射请求 skipPostProcess 在此被跳过，避免二次吸血/反射。
            if (!ctx.isImmune && !request.skipPostProcess)
                DamagePostProcessRegistry.RunPost(ref ctx, request.target.Store);

            // ---------- 7. 死亡判定 ----------
            // 仅致死当次（KillUnit 真正发生 Alive→Death）会广播 UnitDiedEvent，由 KillRewardSystem 等消费方处理；
            // 同帧超杀与死后伤害不再触发。死亡分支自身不再内联任何死后业务。
            if (!ctx.isImmune && hasHealth && remaining <= 0f)
                UnitHelper.KillUnit(request.target, request.source, TriggerChainRules.DepthOf(requestEntity));

            requestEntity.DeleteEntity();
        }
    }
}

/// <summary>
/// 治疗结算系统。
/// 统一修改 Health，并发出 HealEvent 供 UI、日志或后续系统监听。
/// Friflo 约束：Query 迭代内禁止结构变更，故先收集后统一结算。
/// </summary>
[SystemRegister(SystemKind.Interval, 126)]
public class HealResolveSystem : QuerySystem<HealRequest>
{
    protected override void OnUpdate()
    {
        var pending = new List<(HealRequest request, Entity requestEntity)>();
        Query.ForEachEntity((ref HealRequest request, Entity requestEntity) =>
        {
            pending.Add((request, requestEntity));
        });

        foreach (var (request, requestEntity) in pending)
        {
            // 死亡目标不被治疗，也不广播治疗事实。
            if (request.target.IsNull || UnitHelper.IsDead(request.target))
            {
                requestEntity.DeleteEntity();
                continue;
            }

            var finalHeal = MathF.Max(0f, request.amount);
            var remaining = AttributeHelper.ModifyCurrent(request.target, AttributeHelper.Health, finalHeal);

            var healEvent = request.target.Store.CreateEntity(new HealEvent
            {
                source = request.source,
                target = request.target,
                baseHeal = request.amount,
                finalHeal = finalHeal,
                remainingHealth = remaining
            });
            healEvent.AddComponent(new TriggerEventMarker
            {
                eventTypeId = EventTypeRegistry.Get<HealEvent>(),
                source = request.source,
                target = request.target,
                chainDepth = TriggerChainRules.DepthOf(requestEntity)
            });

            requestEntity.DeleteEntity();
        }
    }
}

/// <summary>
/// Buff 应用结算系统。
/// 消费 BuffApplyRequest，并通过 BuffHelper 创建或刷新 Buff。
/// </summary>
[SystemRegister(SystemKind.Interval, 127)]
public class BuffApplyResolveSystem : QuerySystem<BuffApplyRequest>
{
    protected override void OnUpdate()
    {
        // BuffHelper.ApplyBuff 会创建实体并增删组件（结构变更），事件实体也需 AddComponent：先收集，循环外结算。
        var pending = new List<(BuffApplyRequest request, Entity requestEntity)>();
        Query.ForEachEntity((ref BuffApplyRequest request, Entity requestEntity) =>
        {
            pending.Add((request, requestEntity));
        });

        foreach (var (request, requestEntity) in pending)
        {
            if (!request.target.IsNull)
            {
                ApplyBuff(request, TriggerChainRules.DepthOf(requestEntity));
            }

            if (!requestEntity.IsNull)
                requestEntity.DeleteEntity();
        }
    }

    private static void ApplyBuff(BuffApplyRequest request, int chainDepth)
    {
        // kind 显式判定：request.kind 优先；旧触发器路径（无 kind 时）按 tick 参数推断。
        // DoT 型不贡献属性，attrTypeId 作为载体属性；非 DoT 型 attrTypeId 是目标属性
        var isDot = request.kind == BuffKind.Tick ||
                    (request.kind == BuffKind.Attribute && request.tickValue > 0f &&
                     !string.IsNullOrEmpty(request.tickActionId));
        var effectiveKind = isDot ? BuffKind.Tick : request.kind;

        var spec = new BuffSpec(
            buffId: request.buffId,
            icon: request.icon,
            attrTypeId: request.attrTypeId,
            modifyType: request.modifyType,
            value: isDot ? 0f : request.value,
            duration: request.duration,
            maxStacks: 1,
            onDuplicate: request.refreshBehavior,
            tickInterval: request.tickInterval,
            tickActionId: request.tickActionId,
            tags: request.tags,
            tickValue: isDot ? request.tickValue : 0f,
            kind: effectiveKind);

        // 记录请求前同身份 Buff 实体，用于判断本次请求是否新建/替换了 Buff（ReplaceIfLonger 拒绝返回旧实例）。
        var previousBuff = BuffHelper.FindBuffOnAttr(request.target, request.buffId, request.attrTypeId);

        // Buff 与事件属于目标所在 Store（多 Store/独立测试下不写到全局 Store）。
        var store = request.target.Store;
        var buff = BuffHelper.ApplyBuff(
            store,
            request.target,
            request.source,
            spec,
            chainDepth);

        // 只有本次请求实际新建/替换的 Buff 才写归属标记，供 UnitForm 等效果步骤判断是否被接受。
        if (!buff.IsNull && !request.effectEntity.IsNull && (previousBuff.IsNull || buff != previousBuff))
            buff.AddComponent(new BuffEffectOrigin { effect = request.effectEntity });

        var buffAppliedEvent = store.CreateEntity(new BuffAppliedEvent
        {
            source = request.source,
            target = request.target,
            buff = buff,
            buffId = request.buffId
        });
        buffAppliedEvent.AddComponent(new TriggerEventMarker
        {
            eventTypeId = EventTypeRegistry.Get<BuffAppliedEvent>(),
            source = request.source,
            target = request.target,
            chainDepth = chainDepth
        });
    }
}

/// <summary>
/// 地面区域生命周期系统。
/// 监听统一 DurationExpired 到期标记：删除区域实体，并清理由该区域创建的 Buff。
/// </summary>
[SystemRegister(SystemKind.Interval, 128)]
public class GroundAreaLifetimeSystem : QuerySystem<GroundAreaData>
{
    public GroundAreaLifetimeSystem()
    {
        Filter.AnyTags(Tags.Get<DurationExpired>());
    }

    protected override void OnUpdate()
    {
        var expired = new List<Entity>();

        Query.ForEachEntity((ref GroundAreaData area, Entity areaEntity) =>
        {
            expired.Add(areaEntity);
        });

        foreach (var areaEntity in expired)
        {
            AuraBinder.Release(areaEntity);
            areaEntity.DeleteEntity();
        }
    }
}

/// <summary>
/// 地面区域 Buff 系统。
/// 地面区域作为 Aura 发射器（自身 Position 为锚）驱动 <see cref="AuraBinder"/>：
/// 进入时施加、区域内按刷新节奏重算数值、离开按 duration 语义处理。
/// </summary>
[SystemRegister(SystemKind.Interval, 128)]
public class GroundAreaBuffSystem : QuerySystem<AuraPayload, AuraPolicy>
{
    private readonly List<Entity> _due = new();

    protected override void OnUpdate()
    {
        _due.Clear();
        Query.ForEachEntity((ref AuraPayload payload, ref AuraPolicy policy, Entity emitter) =>
        {
            // 只驱动地面区域发射器；单位光环由 AuraSystem 驱动。
            if (string.IsNullOrEmpty(payload.buffId) || !emitter.HasComponent<GroundAreaData>())
                return;

            if (policy.updateInterval > 0f)
            {
                policy.timeSinceUpdate += Tick.deltaTime;
                if (policy.timeSinceUpdate < policy.updateInterval)
                    return;
                policy.timeSinceUpdate = 0f;
            }

            _due.Add(emitter);
        });

        foreach (var emitter in _due)
        {
            if (!emitter.IsNull)
                AuraBinder.Update(emitter);
        }
    }
}

/// <summary>
/// 地面区域周期伤害系统。
/// 按 tick 对范围内目标发 DamageRequest，保持真实扣血在 DamageResolveSystem。
/// </summary>
[SystemRegister(SystemKind.Interval, 129)]
public class GroundAreaPeriodicDamageSystem : QuerySystem<GroundAreaData, GroundAreaSource, GroundAreaPeriodicDamageData, Position>
{
    protected override void OnUpdate()
    {
        Query.ForEachEntity((ref GroundAreaData area, ref GroundAreaSource source,
            ref GroundAreaPeriodicDamageData damage, ref Position position, Entity areaEntity) =>
        {
            if (!damage.enabled)
                return;

            // 施法者已删除：区域保留到 Duration 结束，但不再结算周期伤害。
            if (source.caster.IsNull)
                return;

            damage.timeSinceTick += Tick.deltaTime;
            var interval = damage.tickInterval > 0f ? damage.tickInterval : 1f;
            if (damage.timeSinceTick < interval)
                return;

            // 保留超出间隔的余数，避免每次结算都把周期拉长（每次更新最多结算一跳，节奏不变）。
            damage.timeSinceTick -= interval;
            var targets = GroupHelper.FindInCircle(
                source.caster,
                position.x,
                position.y,
                area.radius,
                damage.filter,
                damage.customFilterId);

            var areaChainDepth = TriggerChainRules.DepthOf(areaEntity);
            foreach (var target in targets)
            {
                var amount = EffectFormulaRegistry.Resolve(
                    source.caster,
                    source.ability,
                    target,
                    areaEntity,
                    damage.damageValue,
                    damage.fallbackDamage);
                areaEntity.Store.CreateEntity(new DamageRequest
                {
                    source = source.caster,
                    target = target,
                    damage = new DamageBase
                    {
                        damage = amount,
                        damageType = damage.damageType,
                        damageSrc = damage.damageSrc,
                        source = source.caster,
                        target = target
                    }
                }, new TriggerChain { depth = areaChainDepth });
            }
        });
    }
}

/// <summary>
/// 地面区域反应系统。
/// 消费显式反应请求，将油污等区域替换成燃烧地面。
/// </summary>
[SystemRegister(SystemKind.Interval, 129)]
public class GroundAreaReactionSystem : QuerySystem<GroundAreaReactionRequest>
{
    private readonly List<(Entity entity, GroundAreaReactionRequest request)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref GroundAreaReactionRequest request, Entity requestEntity) =>
        {
            _pending.Add((requestEntity, request));
        });

        foreach (var pending in _pending)
        {
            try
            {
                Process(pending.entity, pending.request);
            }
            finally
            {
                if (!pending.entity.IsNull)
                    pending.entity.DeleteEntity();
            }
        }
    }

    /// <summary>
    /// 在请求查询结束后替换区域并保留物品来源。
    /// </summary>
    private static void Process(Entity requestEntity, GroundAreaReactionRequest request)
    {
        var areaEntity = request.groundArea;
        if (areaEntity.IsNull
            || !ReferenceEquals(requestEntity.Store, areaEntity.Store)
            || !areaEntity.TryGetComponent<GroundAreaReactionData>(out var reaction) ||
            !areaEntity.TryGetComponent<GroundAreaData>(out var area) ||
            !areaEntity.TryGetComponent<GroundAreaSource>(out var source) ||
            !areaEntity.TryGetComponent<Position>(out var position))
        {
            return;
        }

        if (!reaction.enabled || (reaction.triggerTag & request.incomingTag) == GroundAreaTag.None)
            return;

        var duration = EffectFormulaRegistry.Resolve(
            source.caster,
            source.ability,
            default,
            areaEntity,
            reaction.resultDuration,
            reaction.fallbackDuration);

        var hasItemOrigin = areaEntity.TryGetComponent<ItemEffectOrigin>(out var itemOrigin);
        var chainDepth = Math.Max(TriggerChainRules.DepthOf(areaEntity), TriggerChainRules.DepthOf(requestEntity));
        var store = areaEntity.Store;

        AuraBinder.Release(areaEntity, chainDepth);
        areaEntity.DeleteEntity();

        var burning = store.CreateEntity(
            new GroundAreaData { tags = reaction.resultTags, radius = area.radius, radiusValue = area.radiusValue },
            source,
            Duration.Create(duration),
            position);
        if (hasItemOrigin)
            burning.AddComponent(itemOrigin);
        if (chainDepth > 0)
            burning.AddComponent(new TriggerChain { depth = chainDepth });
        if (reaction.resultPeriodicDamage.enabled)
            burning.AddComponent(reaction.resultPeriodicDamage);
    }
}

/// <summary>
/// 技能效果实体清理系统。
/// 只清理完成或过期的运行时 effect entity，不处理业务结算。
/// </summary>
[SystemRegister(SystemKind.Interval, 130)]
public class EffectLifecycleSystem : QuerySystem<EffectSource>
{
    public EffectLifecycleSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        var toDelete = new List<Entity>();

        Query.ForEachEntity((ref EffectSource source, Entity effectEntity) =>
        {
            if (effectEntity.Tags.Has<EffectExpired>() || effectEntity.Tags.Has<EffectCompleted>())
                toDelete.Add(effectEntity);
        });

        foreach (var entity in toDelete)
            entity.DeleteEntity();
    }
}

internal static class EffectSettlementHelper
{
    /// <summary>
    /// 判断当前 effect 是否可以结算。
    /// 弹道未到达、区域搜索未展开时，伤害/治疗/Buff 必须等待。
    /// </summary>
    public static bool CanSettle(Entity effectEntity)
    {
        if (ProjectileFlowHelper.HasPendingProjectile(effectEntity))
            return false;

        // 区域/线形搜索的父效果只负责生成子效果，payload 由子效果逐目标结算。
        return !effectEntity.HasComponent<AreaSearchData>() && !effectEntity.HasComponent<LineSearchData>();
    }

    /// <summary>
    /// 移除已完成的结算 payload；当所有 payload 都完成后标记 effect 完成。
    /// </summary>
    public static void MarkSettlementDone(Entity effectEntity, Type settlementType)
    {
        if (settlementType == typeof(DamageEffectData))
            effectEntity.RemoveComponent<DamageEffectData>();
        else if (settlementType == typeof(HealEffectData))
            effectEntity.RemoveComponent<HealEffectData>();
        else if (settlementType == typeof(ApplyBuffData))
            effectEntity.RemoveComponent<ApplyBuffData>();
        else if (settlementType == typeof(ChainLightningEffectData))
            effectEntity.RemoveComponent<ChainLightningEffectData>();
        else if (settlementType == typeof(GroundAreaCreateData))
            effectEntity.RemoveComponent<GroundAreaCreateData>();
        else if (settlementType == typeof(EffectVisualData))
            effectEntity.RemoveComponent<EffectVisualData>();
        else if (settlementType == typeof(UnitFormEffectData))
            effectEntity.RemoveComponent<UnitFormEffectData>();

        if (!HasSettlementPayload(effectEntity))
        {
            effectEntity.AddTag<EffectCompleted>();
        }
    }

    public static bool HasSettlementPayload(Entity effectEntity)
    {
        return effectEntity.HasComponent<DamageEffectData>() ||
               effectEntity.HasComponent<HealEffectData>() ||
               effectEntity.HasComponent<ApplyBuffData>() ||
               effectEntity.HasComponent<ChainLightningEffectData>() ||
               effectEntity.HasComponent<GroundAreaCreateData>() ||
               effectEntity.HasComponent<EffectVisualData>() ||
               effectEntity.HasComponent<UnitFormEffectData>() ||
               effectEntity.HasComponent<AreaSearchData>() ||
               effectEntity.HasComponent<LineSearchData>();
    }
}

internal static class GroundAreaQueryHelper
{
    /// <summary>按线段接触检测地面区域，并为命中的区域发反应请求。</summary>
    public static void EmitLineContactRequests(Entity source, Entity effectEntity, float startX, float startY,
        float endX, float endY, float width, GroundAreaTag incomingTag)
    {
        var store = effectEntity.Store;
        var query = store.Query<GroundAreaData, Position>();
        query.ForEachEntity((ref GroundAreaData area, ref Position position, Entity areaEntity) =>
        {
            if (!LineIntersectsCircle(startX, startY, endX, endY, position.x, position.y, area.radius + width * 0.5f))
                return;

            store.CreateEntity(new GroundAreaReactionRequest
            {
                source = source,
                groundArea = areaEntity,
                incomingTag = incomingTag
            }, new TriggerChain { depth = TriggerChainRules.DepthOf(effectEntity) });
        });
    }

    private static bool LineIntersectsCircle(float startX, float startY, float endX, float endY,
        float centerX, float centerY, float radius)
    {
        var dx = endX - startX;
        var dy = endY - startY;
        var lenSq = dx * dx + dy * dy;
        if (lenSq <= float.Epsilon)
            return DistanceSq(startX, startY, centerX, centerY) <= radius * radius;

        var t = ((centerX - startX) * dx + (centerY - startY) * dy) / lenSq;
        t = Math.Clamp(t, 0f, 1f);
        var nearestX = startX + dx * t;
        var nearestY = startY + dy * t;
        return DistanceSq(nearestX, nearestY, centerX, centerY) <= radius * radius;
    }

    private static float DistanceSq(float ax, float ay, float bx, float by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return dx * dx + dy * dy;
    }
}

internal static class ProjectileFlowHelper
{
    public static bool ShouldProcess(ProjectileRuntimeState state)
    {
        return state.phase is ProjectileLifecyclePhase.PendingStart or ProjectileLifecyclePhase.InFlight;
    }

    public static bool HasPendingProjectile(Entity effectEntity)
    {
        return effectEntity.HasComponent<ProjectileData>() && !effectEntity.Tags.Has<ProjectileArrived>();
    }

    /// <summary>
    /// 将弹道系统收集的到达/过期实体批量打标，避免查询遍历中直接执行复杂副作用。
    /// expireRequests 当前恒为空，为后续超距 / 超时能力保留。
    /// </summary>
    public static void ApplyRequests(List<Entity> arriveRequests, List<Entity> expireRequests)
    {
        foreach (var effectEntity in arriveRequests)
        {
            if (!effectEntity.HasComponent<ProjectileArriveRequest>())
                effectEntity.AddComponent(new ProjectileArriveRequest());
        }

        foreach (var effectEntity in expireRequests)
        {
            if (!effectEntity.HasComponent<ProjectileExpireRequest>())
                effectEntity.AddComponent(new ProjectileExpireRequest());
        }
    }

    /// <summary>
    /// 销毁弹道视觉实体；只销毁 ProjectileVisualOwner 指向当前弹道的克隆视觉，不误删共享模板。
    /// </summary>
    public static void DestroyProjectileVisual(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<ProjectileData>(out var projectile)
            || projectile.effectEntity.IsNull)
            return;

        if (projectile.effectEntity.TryGetComponent<ProjectileVisualOwner>(out var owner)
            && owner.projectile == effectEntity)
        {
            EffectHelper.Destroy(projectile.effectEntity, hideFirst: true);
        }
    }
}
