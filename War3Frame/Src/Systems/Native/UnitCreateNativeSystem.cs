using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Systems;
using War3Frame.Systems.Native;

namespace War3Frame.Src.Systems;

/// <summary>
/// 原生单位创建系统 - 立即消费创建请求
/// </summary>
[SystemRegister(SystemKind.Immediate)]
public class UnitCreateNativeSystem : QuerySystem<UnitCreateNativeRequest>
{
    // 原生单位创建集中在 Native 层，创建出的句柄回写为 UnitNative。

    protected override void OnUpdate()
    {
        // 循环内 AddComponent/RemoveComponent 属结构变更：原生创建仍在循环内完成，ECS 写回收集到循环外。
        var toAddNative = new List<(Entity entity, UnitNative native)>();
        var toRemoveRequest = new List<Entity>();
        var born = new List<Entity>();

        Query.ForEachEntity((ref UnitCreateNativeRequest request, Entity entity) =>
        {
            if (entity.HasComponent<UnitNative>())
            {
                toRemoveRequest.Add(entity);
                return;
            }

            var junit = JassApi.CreateUnit(request.player, request.unitTypeId, request.x, request.y, request.facing);
            if (junit.Handle == 0)
            {
                // 原生创建失败：保留 ECS 实体但不写 UnitNative，避免后续用 0 句柄驱动原生。
                Console.WriteLine($"[War3Frame] CreateUnit 返回 0，实体 {entity.Id} 未获得原生句柄");
                toRemoveRequest.Add(entity);
                return;
            }

            HandleHelper.HandleAdd(junit);
            // 属性投影按 0..10000 归一化写入，必须先把原生上限拉到同一刻度，否则首帧会被截断。
            UnitNativeState.InitializeFull(junit);
            NativeEntityIndex.Register(entity, junit);

            toAddNative.Add((entity, new UnitNative
            {
                unit = junit,
                player = request.player
            }));
            toRemoveRequest.Add(entity);
        });

        foreach (var (entity, native) in toAddNative)
        {
            if (!entity.IsNull && !entity.HasComponent<UnitNative>())
            {
                entity.AddComponent(native);
                born.Add(entity);
            }
        }

        foreach (var entity in born)
        {
            if (!entity.IsNull)
                GameplayEvents.Emit(entity.Store, new UnitBornEvent { unit = entity }, entity, entity);
        }

        foreach (var entity in toRemoveRequest)
        {
            if (!entity.IsNull)
                entity.RemoveComponent<UnitCreateNativeRequest>();
        }
    }
}
