using Friflo.Engine.ECS;
using War3Frame.Src.Components;

namespace War3Frame;

/// <summary>核心玩法事件广播辅助：创建独立事件实体并挂统一 TriggerEventMarker。</summary>
public static class GameplayEvents
{
    /// <summary>创建事件实体并附带事件类型/来源/目标/链深标记。</summary>
    public static Entity Emit<T>(EntityStore store, T eventComponent, Entity source, Entity target, int chainDepth = 0)
        where T : struct, IComponent
    {
        GameContext.RequireSync();
        var typeId = EventTypeRegistry.Get<T>();
        if (typeId == 0)
            typeId = EventTypeRegistry.Register<T>();

        var entity = store.CreateEntity(eventComponent);
        entity.AddComponent(new TriggerEventMarker
        {
            eventTypeId = typeId,
            source = source,
            target = target,
            chainDepth = chainDepth
        });
        return entity;
    }
}
