using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Library.Api;
using War3Frame.Systems;

namespace War3Frame.Systems.Native;

/// <summary>
/// 变形模型原生投影：按 UnitFormState 与 UnitFormNativeState 差异调用 DzSetUnitModel，结束时恢复显式 restoreModel。
/// 只在 Native 层调用模型 API；不处理沉默/减速（由预设组合 Buff）。
/// </summary>
[SystemRegister(SystemKind.Interval, 1)]
public class UnitFormNativeSystem : QuerySystem<UnitNative>
{
    protected override void OnUpdate()
    {
        var updates = new List<(Entity entity, UnitFormNativeState state, bool remove)>();
        var sourceFormRemovals = new List<Entity>();
        Query.ForEachEntity((ref UnitNative native, Entity entity) =>
        {
            if (native.unit is null || native.unit.Handle == IntPtr.Zero)
                return;

            var hasForm = entity.TryGetComponent<UnitFormState>(out var form);
            if (hasForm && form.tiedToSource && form.source.IsNull)
            {
                // 来源实体已到期/驱散/删除：撤销形态并进入恢复流程（Query 外执行结构变更）。
                sourceFormRemovals.Add(entity);
                hasForm = false;
                form = default;
            }
            var hasNative = entity.TryGetComponent<UnitFormNativeState>(out var state);
            if (!hasForm && !hasNative)
                return;

            if (hasForm && !hasNative)
                state = new UnitFormNativeState { restoreModel = form.restoreModel };

            var restoring = !hasForm;
            var desired = hasForm ? form.model : state.restoreModel;
            if (restoring)
            {
                // 没有激活形态时，若从未应用过或已经是恢复模型则不调用原生。
                if (!state.applied || state.lastAppliedModel == desired)
                {
                    if (hasNative)
                        updates.Add((entity, state, true));
                    return;
                }
            }
            else if (state.applied && state.lastAppliedModel == desired)
            {
                return;
            }

            DzApi.DzSetUnitModel(native.unit, desired);
            state.lastAppliedModel = desired;
            state.applied = true;
            updates.Add((entity, state, restoring));
        });

        foreach (var entity in sourceFormRemovals)
        {
            if (!entity.IsNull)
                entity.RemoveComponent<UnitFormState>();
        }

        foreach (var update in updates)
        {
            if (update.entity.IsNull)
                continue;
            if (update.remove)
                update.entity.RemoveComponent<UnitFormNativeState>();
            else
                update.entity.AddComponent(update.state);
        }
    }
}
