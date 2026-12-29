using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>Buff 移除原因。</summary>
public enum BuffRemoveReason
{
    Expired,
    Removed,
    Replaced,
    Purged,
}

/// <summary>Buff 从单位移除的事实（到期/主动移除/替换/清除）。</summary>
public struct BuffRemovedEvent : IComponent
{
    public Entity unit;
    public string buffId;
    public BuffRemoveReason reason;
}
