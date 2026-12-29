using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Systems;

namespace War3Frame.Systems.Native;

/// <summary>
/// 移速原生投影系统（order 47，位于 AttrCalculation 45 与 ControlStateTransition 46 之后）：
/// 控制禁止移动时投影 0，否则投影 ECS MoveSpeed 或首次捕获的默认基线，保证控制跳变当轮生效。
/// </summary>
[SystemRegister(SystemKind.Interval, 47)]
public class UnitMoveSpeedNativeSystem : QuerySystem<UnitNative>, ITimedSystem
{
    public float Interval => 0.03125f;

    private static readonly List<(Entity attr, float baseline)> MoveSpeedSeeds = new();

    protected override void OnUpdate()
    {
        MoveSpeedSeeds.Clear();
        var snapUpdates = new List<(Entity entity, UnitNativeSyncSnapshot snapshot)>();

        Query.ForEachEntity((ref UnitNative native, Entity entity) =>
        {
            if (native.unit is null || native.unit.Handle == IntPtr.Zero)
                return;

            var hasSnapshot = entity.TryGetComponent<UnitNativeSyncSnapshot>(out var snapshot);
            SyncMoveSpeed(entity, native, ref snapshot, ref hasSnapshot);
            if (hasSnapshot)
                snapUpdates.Add((entity, snapshot));
        });

        foreach (var (entity, snapshot) in snapUpdates)
        {
            if (!entity.IsNull)
                entity.AddComponent(snapshot);
        }

        foreach (var (attr, baseline) in MoveSpeedSeeds)
        {
            if (attr.IsNull)
                continue;
            if (attr.TryGetComponent<AttrValue>(out var value))
            {
                value.baseValue = baseline;
                attr.AddComponent(value);
            }
            attr.AddTag<AttrDirty>();
            attr.RemoveTag<AutoCreatedMoveSpeedAttrTag>();
        }
    }

    private static void SyncMoveSpeed(Entity entity, UnitNative native,
        ref UnitNativeSyncSnapshot snapshot, ref bool hasSnapshot)
    {
        var hasAttr = AttributeHelper.TryGetAttr(entity, AttributeHelper.MoveSpeed, out var attr);
        var autoCreated = hasAttr && attr.Tags.Has<AutoCreatedMoveSpeedAttrTag>();
        if (autoCreated)
        {
            if (!snapshot.moveSpeedBaselineCaptured)
            {
                snapshot.moveSpeedBaseline = JassApi.GetUnitDefaultMoveSpeed(native.unit);
                snapshot.moveSpeedBaselineCaptured = true;
            }
            MoveSpeedSeeds.Add((attr, snapshot.moveSpeedBaseline));
            hasSnapshot = true;
        }
        else if (hasAttr && attr.Tags.Has<AttrDirty>())
        {
            return; // 等待本轮 AttrCalculation 更新 finalValue 后再投影。
        }

        if (!hasAttr && !snapshot.moveSpeedBaselineCaptured)
        {
            // 首次同步即被定身/眩晕也必须捕获基线，解除后才能正确恢复。
            snapshot.moveSpeedBaseline = JassApi.GetUnitDefaultMoveSpeed(native.unit);
            snapshot.moveSpeedBaselineCaptured = true;
            hasSnapshot = true;
        }

        var immobilized = ControlHelper.IsImmobilized(entity);
        if (autoCreated && !immobilized)
            return; // 基线回填后等待属性重算；若已定身仍需当轮投影 0。

        float desired;
        if (immobilized)
        {
            desired = 0f;
        }
        else if (hasAttr && attr.TryGetComponent<AttrValue>(out var value))
        {
            desired = MathF.Max(0f, value.finalValue);
        }
        else
        {
            desired = snapshot.moveSpeedBaseline;
        }
        desired = MathF.Max(0f, desired);

        ref var entry = ref snapshot.entry2;
        if (!entry.initialized)
        {
            entry.attrTypeId = AttributeHelper.MoveSpeed;
            entry.initialized = true;
            entry.lastCurrent = desired;
            entry.lastFinal = desired;
            JassApi.SetUnitMoveSpeed(native.unit, desired);
            hasSnapshot = true;
            return;
        }

        if (MathF.Abs(entry.lastFinal - desired) <= 0.0001f)
            return;

        entry.lastCurrent = desired;
        entry.lastFinal = desired;
        JassApi.SetUnitMoveSpeed(native.unit, desired);
        hasSnapshot = true;
    }
}
