using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;

namespace War3Frame.Systems;

/// <summary>
/// 技能挂载工作流系统。
/// </summary>
[SystemRegister(SystemKind.Immediate)]
public class AbilityAttachWorkflowSystem : QuerySystem<AbilityAttachRequest>
{
    // Friflo 约束：Query 迭代内禁止结构变更，先收集请求，循环外挂载。
    private readonly List<(Entity requestEntity, AbilityAttachRequest request)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref AbilityAttachRequest request, Entity requestEntity) =>
        {
            _pending.Add((requestEntity, request));
        });

        foreach (var (requestEntity, request) in _pending)
        {
            try
            {
                if (!request.unit.IsNull && !request.ability.IsNull)
                    AbilitySlotHelper.TryAttachCore(request.unit, request.ability, request.slotIndex, out _);
            }
            finally
            {
                if (!requestEntity.IsNull)
                    requestEntity.DeleteEntity();
            }
        }
    }
}

/// <summary>
/// 技能移除工作流系统。
/// </summary>
[SystemRegister(SystemKind.Immediate)]
public class AbilityRemoveWorkflowSystem : QuerySystem<AbilityRemoveRequest>
{
    // Friflo 约束：Query 迭代内禁止结构变更，先收集请求，循环外移除。
    private readonly List<(Entity requestEntity, AbilityRemoveRequest request)> _pending = new();

    protected override void OnUpdate()
    {
        _pending.Clear();
        Query.ForEachEntity((ref AbilityRemoveRequest request, Entity requestEntity) =>
        {
            _pending.Add((requestEntity, request));
        });

        foreach (var (requestEntity, request) in _pending)
        {
            try
            {
                if (!request.unit.IsNull)
                    AbilitySlotHelper.TryRemoveCore(request.unit, request.slotIndex, request.destroyAbility);
            }
            finally
            {
                if (!requestEntity.IsNull)
                    requestEntity.DeleteEntity();
            }
        }
    }
}
