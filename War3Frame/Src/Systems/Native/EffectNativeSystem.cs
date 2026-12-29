using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Systems;
using War3Frame.Library.Api;

namespace War3Frame;

/// <summary>
/// 特效原生执行系统。
/// 这是 EffectBase 到 War3 原生特效句柄的边界层；业务系统只写 ECS 意图和脏标记。
/// </summary>
[SystemRegister(SystemKind.Interval, 0)]
public class EffectNativeSystem : QuerySystem<EffectBase>, ITimedSystem
{
    public float Interval => 0.02f;

    private const EffectDirtyFlags AllDirty = EffectDirtyFlags.Color | EffectDirtyFlags.Scale |
        EffectDirtyFlags.Speed | EffectDirtyFlags.Visible | EffectDirtyFlags.Alpha |
        EffectDirtyFlags.TeamColor | EffectDirtyFlags.Transform;
    private readonly List<Entity> _toCreate = new();
    private readonly List<Entity> _toClearDirty = new();
    private readonly List<Entity> _toClearAnim = new();
    private readonly List<Entity> _toDelete = new();
    private ForEachEntity<EffectBase>? _syncEffect;
    private ForEachEntity<EffectBase>? _collectEffect;

    protected override void OnUpdate()
    {
        // 阶段 1：先收集缺失原生句柄的视觉实体（不做结构变更）。
        _toCreate.Clear();
        _toDelete.Clear();
        Query.ForEachEntity(_collectEffect ??= (ref EffectBase _, Entity entity) =>
        {
            if (entity.HasComponent<EffectNative>())
                return;
            // 创建前已挂销毁请求：不创建原生句柄，直接回收。
            if (entity.HasComponent<EffectDestroyRequest>())
                _toDelete.Add(entity);
            else
                _toCreate.Add(entity);
        });

        // 阶段 2：循环外创建句柄并立即写回 ECS。
        // 先写回再同步：即使后续原生调用抛异常，已创建的句柄也不会丢失。
        foreach (var entity in _toCreate)
        {
            if (entity.IsNull || entity.HasComponent<EffectNative>())
                continue;
            if (!entity.TryGetComponent<EffectBase>(out var effect))
                continue;

            var handle = CreateNativeEffect(entity, effect);
            if (handle.Handle == 0)
            {
                _toDelete.Add(entity);
                continue;
            }

            entity.AddComponent(new EffectNative { effect = handle });
            entity.AddComponent(new EffectDirty { flags = AllDirty });
        }

        // 阶段 3：同步位置、外观与销毁请求。此时所有视觉实体都已有句柄。
        _toClearDirty.Clear();
        _toClearAnim.Clear();

        Query.ForEachEntity(_syncEffect ??= (ref EffectBase effect, Entity entity) =>
        {
            if (!entity.TryGetComponent<EffectNative>(out var native))
                return;

            // 更新位置
            if (entity.TryGetComponent<Position>(out var position))
            {
                if (!native.positionSynced || native.syncedPosition.x != position.x || native.syncedPosition.y != position.y)
                    YDApi.EXSetEffectXY(native.effect, position.x, position.y);
                if (!native.positionSynced || native.syncedPosition.z != position.z)
                    YDApi.EXSetEffectZ(native.effect, position.z);
                native.syncedPosition = position;
                native.positionSynced = true;
            }
            else native.positionSynced = false;

            entity.GetComponent<EffectNative>() = native;

            var hasDirty = entity.TryGetComponent<EffectDirty>(out var dirty);
            var flags = hasDirty ? dirty.flags : default;
            if (hasDirty)
            {
                if (flags.HasFlag(EffectDirtyFlags.Alpha))
                    KKApi.DzSetEffectVertexAlpha(native.effect, effect.alpha);

                if (flags.HasFlag(EffectDirtyFlags.Color))
                    KKApi.DzSetEffectVertexColor(native.effect,
                        DzApi.DzGetColor(effect.red, effect.green, effect.blue, effect.alpha));

                if (flags.HasFlag(EffectDirtyFlags.Speed))
                    YDApi.EXSetEffectSpeed(native.effect, effect.speed);

                if (flags.HasFlag(EffectDirtyFlags.TeamColor))
                    KKApi.DzSetEffectTeamColor(native.effect, effect.teamColor);

                if (flags.HasFlag(EffectDirtyFlags.Visible))
                    KKApi.DzSetEffectVisible(native.effect, effect.visible);

                // 同步累积变换
                if (flags.HasFlag(EffectDirtyFlags.Transform)
                    && entity.TryGetComponent<EffectTransform>(out var transform))
                {
                    // 原生旋转是增量操作，ECS 保存累计角度：每次重建，不能重复叠加旧角度。
                    YDApi.EXEffectMatReset(native.effect);
                    YDApi.EXEffectMatRotateX(native.effect, transform.rotateX);
                    YDApi.EXEffectMatRotateY(native.effect, transform.rotateY);
                    YDApi.EXEffectMatRotateZ(native.effect, transform.rotateZ);
                }

                // Reset 会清除缩放，变换后重放 ECS 的绝对缩放值。
                if ((flags & (EffectDirtyFlags.Scale | EffectDirtyFlags.Transform)) != 0)
                    YDApi.EXSetEffectSize(native.effect, effect.sizeScale);

                _toClearDirty.Add(entity);
            }

            // 播放动画
            if (entity.TryGetComponent<EffectAnimationRequest>(out var animation))
            {
                KKApi.DzPlayEffectAnimation(native.effect, animation.animation, animation.link);
                _toClearAnim.Add(entity);
            }

            if (entity.TryGetComponent<EffectDestroyRequest>(out var destroy))
            {
                // 销毁请求是一次性 native 副作用，执行后删除 ECS 特效实体（删除收集到循环外）。
                if (destroy.hideFirst)
                    KKApi.DzSetEffectVisible(native.effect, false);

                HandleHelper.HandleRemove(native.effect);
                JassApi.DestroyEffect(native.effect);
                _toDelete.Add(entity);
            }
        });

        foreach (var entity in _toClearDirty)
        {
            if (!entity.IsNull && entity.HasComponent<EffectDirty>())
                entity.RemoveComponent<EffectDirty>();
        }

        foreach (var entity in _toClearAnim)
        {
            if (!entity.IsNull && entity.HasComponent<EffectAnimationRequest>())
                entity.RemoveComponent<EffectAnimationRequest>();
        }

        foreach (var entity in _toDelete)
        {
            if (!entity.IsNull)
                entity.DeleteEntity();
        }
    }
    private static JEffect CreateNativeEffect(Entity entity, EffectBase effect)
    {
        if (string.IsNullOrWhiteSpace(effect.model))
            return new JEffect();

        JEffect handle;
        // 强制附着表现（如眩晕特效）：目标无 UnitNative 或零句柄时不回退为原点特效，也不调用原生。
        if (entity.Tags.Has<RequireUnitAttachmentTag>())
        {
            if (effect.effectType != EffectType.Attach
                || !entity.TryGetComponent<EffectAttachment>(out var requiredAttachment)
                || requiredAttachment.target.IsNull
                || !requiredAttachment.target.TryGetComponent<UnitNative>(out var requiredNative)
                || requiredNative.unit is null
                || requiredNative.unit.Handle == System.IntPtr.Zero)
                return new JEffect();

            handle = JassApi.AddSpecialEffectTarget(effect.model, requiredNative.unit,
                GetAttachPointString(requiredAttachment.attachType));
            if (handle.Handle == 0)
                return new JEffect();
            HandleHelper.HandleAdd(handle);
            return handle;
        }

        // 附着目标可能已在首次同步前被删除：不访问已删实体，按点特效创建。
        if (effect.effectType == EffectType.Attach &&
            entity.TryGetComponent<EffectAttachment>(out var attachment) &&
            !attachment.target.IsNull &&
            attachment.target.TryGetComponent<UnitNative>(out var unitNative))
        {
            if (unitNative.unit is null || unitNative.unit.Handle == System.IntPtr.Zero)
                return new JEffect();
            handle = JassApi.AddSpecialEffectTarget(effect.model, unitNative.unit,
                GetAttachPointString(attachment.attachType));
            HandleHelper.HandleAdd(handle);
        }
        else if (entity.TryGetComponent<Position>(out var position))
        {
            handle = JassApi.AddSpecialEffect(effect.model, position.x, position.y);
            HandleHelper.HandleAdd(handle);
        }
        else
        {
            handle = JassApi.AddSpecialEffect(effect.model, 0, 0);
            HandleHelper.HandleAdd(handle);
        }

        return handle;
    }

    private static string GetAttachPointString(EffectAttachType attachType)
    {
        return attachType switch
        {
            EffectAttachType.Head => "head",
            EffectAttachType.Overhead => "overhead",
            EffectAttachType.Origin => "origin",
            EffectAttachType.Weapon => "weapon",
            EffectAttachType.Chest => "chest",
            _ => "origin"
        };
    }
}
