using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>地面物品被拾取并进入单位槽位的事实。</summary>
public struct ItemPickedEvent : IComponent
{
    public Entity unit;
    public Entity item;
    public int slotIndex;
}

/// <summary>物品成功装备到单位槽位的事实。</summary>
public struct ItemEquippedEvent : IComponent
{
    public Entity unit;
    public Entity item;
    public int slotIndex;
}

/// <summary>
/// 物品解除装备或离开单位槽位/归属的事实；dropped=true 表示落地。
/// 覆盖 UnequipToInventory（dropped=false）与 Detach（含转移/销毁/单位回收时 dropped=false）。
/// </summary>
public struct ItemUnequippedEvent : IComponent
{
    public Entity unit;
    public Entity item;
    public int slotIndex;
    public bool dropped;
}

/// <summary>物品使用请求校验通过并转为施法请求的事实。</summary>
public struct ItemUsedEvent : IComponent
{
    public Entity unit;
    public Entity item;
}
