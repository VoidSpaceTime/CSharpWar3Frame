using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Components.Item;
using War3Frame.Helpers;
using War3Frame.Src.Systems;
using War3Frame.Systems.Native;

namespace War3Frame.Regression;

/// <summary>验证地面物品的创建、拾取与视觉清理闭环。</summary>
internal static class ItemGroundRegression
{
    /// <summary>注册地面物品回归场景。</summary>
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("item-ground", "创建", Create));
        tests.Add(new("item-ground", "拾取成功", PickupSuccess));
        tests.Add(new("item-ground", "同帧 Create+Pickup", SameFrameCreateAndPickup));
        tests.Add(new("item-ground", "超距失败", OutOfRange));
        tests.Add(new("item-ground", "无空槽失败", NoEmptySlot));
        tests.Add(new("item-ground", "地面直接 Attach", GroundDirectAttach));
        tests.Add(new("item-ground", "越界槽位拒绝装备", EquipRejectsOutOfRangeSlot));
        tests.Add(new("item-ground", "已占槽位拒绝装备", EquipRejectsOccupiedSlot));
        tests.Add(new("item-ground", "失败挂载不中断同批", FailedAttachDoesNotStopBatch));
    }

    private static void Create()
    {
        var item = ItemHelper.CreateOnGround(new ItemBase { name = "ground" }, "ground.mdl", 10, 20);
        var root = new SystemRoot(Game.Store);
        root.Add(new ItemCreateNativeSystem());
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(item.Tags.Has<ItemGroundTag>(), "ground tag is set");
        Check.That(item.GetComponent<Position>().x == 10 && item.GetComponent<Position>().y == 20,
            "ground position is stored");
        Check.That(item.GetComponent<ItemGroundVisual>().model == "ground.mdl",
            "visual model is stored");
        Check.That(item.GetComponent<ItemGroundPickRange>().radius == 160,
            "default pick radius is 160");
        Check.That(!item.HasComponent<ItemCreateNativeRequest>(), "create request is consumed");
        Check.That(!item.GetComponent<ItemGroundVisual>().effect.IsNull,
            "native consumer writes an independent visual entity");
    }

    private static void PickupSuccess()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 }, new Position { x = 0, y = 0 });
        var item = GroundItem(store, 0, 0, withEffect: true);
        var root = PickupRoot(store);

        ItemHelper.RequestPickup(owner, item, 0);
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(item.Tags.Has<ItemInventoryTag>() && item.Tags.Has<ItemEquippedTag>(),
            "pickup attaches item to inventory state");
        Check.That(!item.Tags.Has<ItemGroundTag>(), "pickup removes ground tag");
        Check.That(item.GetComponent<ItemGroundVisual>().effect.IsNull, "pickup clears visual reference");
        Check.That(item.HasComponent<ItemOwner>() && item.GetComponent<ItemSlotIndex>().index == 0,
            "pickup uses caller slot");
    }

    private static void SameFrameCreateAndPickup()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 }, new Position { x = 0, y = 0 });
        var item = GroundItem(store, 0, 0, withEffect: false);
        item.AddComponent(new ItemCreateNativeRequest
        {
            item = item,
            model = "ground.mdl",
            x = 0,
            y = 0,
            z = 0
        });
        var root = PickupRoot(store);

        ItemHelper.RequestPickup(owner, item, 0);
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(item.Tags.Has<ItemInventoryTag>() && !item.Tags.Has<ItemGroundTag>(),
            "same-frame pickup attaches item");
        Check.That(!item.HasComponent<ItemCreateNativeRequest>(),
            "same-frame pickup removes unconsumed create request");
        Check.That(item.GetComponent<ItemGroundVisual>().effect.IsNull,
            "same-frame pickup has no orphan visual reference");
    }

    private static void OutOfRange()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 }, new Position { x = 0, y = 0 });
        var item = GroundItem(store, 161, 0, withEffect: true);
        var visual = item.GetComponent<ItemGroundVisual>();
        var root = PickupRoot(store);

        ItemHelper.RequestPickup(owner, item, 0);
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(item.Tags.Has<ItemGroundTag>(), "out-of-range item remains on ground");
        Check.That(item.GetComponent<ItemGroundVisual>().effect == visual.effect,
            "out-of-range pickup preserves visual");
        Check.That(!item.HasComponent<ItemOwner>() && !item.HasComponent<ItemAttachRequest>(),
            "out-of-range pickup does not attach");
    }

    private static void NoEmptySlot()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 }, new Position { x = 0, y = 0 });
        store.CreateEntity(new ItemBase(), new ItemOwner(owner), new ItemSlotIndex { index = 0 });
        var item = GroundItem(store, 0, 0, withEffect: true);
        var visual = item.GetComponent<ItemGroundVisual>();
        var root = PickupRoot(store);

        ItemHelper.RequestPickup(owner, item, 0);
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(item.Tags.Has<ItemGroundTag>(), "occupied slot rejects pickup");
        Check.That(item.GetComponent<ItemGroundVisual>().effect == visual.effect,
            "occupied slot preserves visual");
    }

    private static void GroundDirectAttach()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 });
        var item = GroundItem(store, 0, 0, withEffect: true);
        var visual = item.GetComponent<ItemGroundVisual>();
        var root = new SystemRoot(store);
        root.Add(new ItemAttachWorkflowSystem());

        ItemHelper.EquipToUnit(item, owner, 0);
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(item.Tags.Has<ItemEquippedTag>() && !item.Tags.Has<ItemGroundTag>(),
            "direct attach enters equipped state");
        Check.That(item.GetComponent<ItemGroundVisual>().effect.IsNull,
            "direct attach clears visual reference");
        Check.That(visual.effect.HasComponent<EffectDestroyRequest>(),
            "direct attach sends visual destroy request");
    }

    /// <summary>越界槽位在改动物品前就被拒绝，视觉与挂载请求都不受影响。</summary>
    private static void EquipRejectsOutOfRangeSlot()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 });
        var item = GroundItem(store, 0, 0, withEffect: false);
        item.AddComponent(new ItemCreateNativeRequest
        {
            item = item,
            model = "ground.mdl",
            x = 0,
            y = 0,
            z = 0
        });

        var applied = ItemHelper.EquipToUnit(item, owner, 5);

        Check.That(!applied, "out-of-range slot is rejected");
        Check.That(item.Tags.Has<ItemGroundTag>(), "rejected equip keeps ground tag");
        Check.That(item.HasComponent<ItemCreateNativeRequest>(), "rejected equip keeps pending visual");
        Check.That(store.Query<ItemAttachRequest>().Count == 0, "rejected equip writes no attach request");
    }

    /// <summary>已占槽位同样是先拒绝后变更，占位物品与地面物品都不被改动。</summary>
    private static void EquipRejectsOccupiedSlot()
    {
        var store = new EntityStore();
        var owner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 });
        var sitting = store.CreateEntity(new ItemBase(), new ItemOwner(owner), new ItemSlotIndex { index = 0 });
        var item = GroundItem(store, 0, 0, withEffect: false);
        item.AddComponent(new ItemCreateNativeRequest
        {
            item = item,
            model = "ground.mdl",
            x = 0,
            y = 0,
            z = 0
        });

        var applied = ItemHelper.EquipToUnit(item, owner, 0);

        Check.That(!applied, "occupied slot is rejected");
        Check.That(item.Tags.Has<ItemGroundTag>() && item.HasComponent<ItemCreateNativeRequest>(),
            "occupied slot leaves item on ground");
        Check.That(!item.HasComponent<ItemOwner>(), "rejected equip does not take ownership");
        Check.That(sitting.GetComponent<ItemSlotIndex>().index == 0, "sitting item keeps its slot");
        Check.That(store.Query<ItemAttachRequest>().Count == 0, "occupied slot writes no attach request");
    }

    /// <summary>一条挂载请求失败不抛出、不中断同批，后面的有效请求照常生效。</summary>
    private static void FailedAttachDoesNotStopBatch()
    {
        var store = new EntityStore();
        var blockedOwner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 });
        store.CreateEntity(new ItemBase(), new ItemOwner(blockedOwner), new ItemSlotIndex { index = 0 });
        var rejected = GroundItem(store, 0, 0, withEffect: false);

        var freeOwner = store.CreateEntity(new ItemSlotContainer { maxSlots = 1 });
        var accepted = GroundItem(store, 0, 0, withEffect: false);

        store.CreateEntity(new ItemAttachRequest { owner = blockedOwner, item = rejected, slotIndex = 0 });
        store.CreateEntity(new ItemAttachRequest { owner = freeOwner, item = accepted, slotIndex = 0 });

        var root = new SystemRoot(store);
        root.Add(new ItemAttachWorkflowSystem());
        root.Update(new UpdateTick(.01f, .01f));

        Check.That(rejected.Tags.Has<ItemGroundTag>(), "failed request keeps item on ground");
        Check.That(accepted.Tags.Has<ItemEquippedTag>(), "later request in the same round still applies");
        Check.That(store.Query<ItemAttachRequest>().Count == 0, "both requests are consumed");
    }

    private static Entity GroundItem(EntityStore store, float x, float y, bool withEffect)
    {
        var item = store.CreateEntity(new ItemBase { name = "ground" });
        item.AddTag<ItemGroundTag>();
        item.AddComponent(new Position { x = x, y = y });
        var effect = withEffect
            ? store.CreateEntity(new EffectBase(), new Position { x = x, y = y })
            : default;
        item.AddComponent(new ItemGroundVisual { model = "ground.mdl", effect = effect });
        item.AddComponent(new ItemGroundPickRange { radius = 160 });
        return item;
    }

    private static SystemRoot PickupRoot(EntityStore store)
    {
        var root = new SystemRoot(store);
        root.Add(new ItemPickupWorkflowSystem());
        root.Add(new ItemAttachWorkflowSystem());
        return root;
    }
}
