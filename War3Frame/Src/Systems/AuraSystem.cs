using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

[SystemRegister(SystemKind.Interval, 42)]
public class AuraSystem : QuerySystem<AuraPolicy, AuraPayload, AuraAnchor>, ITimedSystem
{
    public float Interval => 0.1f;

    private readonly List<Entity> _due = new();
    private readonly List<Entity> _stopped = new();
    private readonly List<Entity> _orphaned = new();

    protected override void OnUpdate()
    {
        _due.Clear();
        _stopped.Clear();
        _orphaned.Clear();

        // 光环与地面区域共用发射器组件；本系统只驱动跟随 owner 的单位光环。
        Query.ForEachEntity((ref AuraPolicy policy, ref AuraPayload payload, ref AuraAnchor anchor, Entity aura) =>
        {
            if (!anchor.followOwner)
                return;

            if (anchor.owner.IsNull)
            {
                _orphaned.Add(aura);
                return;
            }

            if (policy.updateInterval > 0f)
            {
                policy.timeSinceUpdate += Tick.deltaTime;
                if (policy.timeSinceUpdate < policy.updateInterval)
                    return;
                policy.timeSinceUpdate = 0f;
            }

            // 死亡持有者不发光环：释放成员与 Buff，光环实体保留，复活后下一轮重建。
            if (UnitHelper.IsDead(anchor.owner))
                _stopped.Add(aura);
            else
                _due.Add(aura);
        });

        foreach (var aura in _orphaned)
        {
            if (aura.IsNull) continue;
            AuraBinder.Release(aura);
            aura.DeleteEntity();
        }

        foreach (var aura in _stopped)
        {
            if (!aura.IsNull)
                AuraBinder.Release(aura);
        }

        foreach (var aura in _due)
        {
            if (!aura.IsNull)
                AuraBinder.Update(aura);
        }
    }
}
public struct AuraOwner : ILinkComponent
{
    public Entity GetIndexedValue() => owner;
    public Entity owner;

    public AuraOwner(Entity owner) => this.owner = owner;
}
