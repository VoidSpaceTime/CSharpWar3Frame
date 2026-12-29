using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>
/// 变形形态来源生命周期清理：不依赖 UnitNative，来源实体失效时移除 UnitFormState；
/// Native 投影系统随后负责恢复模型（无原生单位仅清理 ECS 状态）。
/// </summary>
[SystemRegister(SystemKind.Interval, 48)]
public class UnitFormLifecycleSystem : QuerySystem<UnitFormState>
{
    private readonly List<Entity> _stale = new();

    protected override void OnUpdate()
    {
        _stale.Clear();
        Query.ForEachEntity((ref UnitFormState form, Entity unit) =>
        {
            if (form.tiedToSource && form.source.IsNull)
                _stale.Add(unit);
        });

        foreach (var unit in _stale)
        {
            if (unit.IsNull)
                continue;
            if (unit.TryGetComponent<UnitFormState>(out var form) && form.tiedToSource && form.source.IsNull)
                unit.RemoveComponent<UnitFormState>();
        }
    }
}
