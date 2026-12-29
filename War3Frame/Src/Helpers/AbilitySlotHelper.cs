using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.TemplateInit;

namespace War3Frame;

/// <summary>
///     技能槽辅助类 - 提供技能槽位的创建、移除、交换等操作
/// </summary>
public static class AbilitySlotHelper
{
    #region 添加技能

    /// <summary>
    ///     为单位添加技能到指定槽位
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="templateName">技能模板名称</param>
    /// <param name="slotIndex">目标槽位索引</param>
    /// <param name="level">技能初始等级</param>
    /// <param name="configure">可选的额外配置</param>
    /// <returns>创建的技能 Entity</returns>
    /// <exception cref="InvalidOperationException">槽位已被占用或超出范围</exception>
    public static Entity AddAbilityToSlot(
        Entity unit,
        string templateName,
        int slotIndex,
        int level = 1,
        Action<Entity>? configure = null)
    {
        GameContext.RequireSync();
        var ability = Helpers.AbilityHelper.CreateAbility(templateName, level, store: unit.Store);

        // 应用技能模板（自动添加效果组件：伤害、弹道、AOE 等）
        if (AbilityTemplate.HasTemplate(templateName))
        {
            AbilityTemplate.Apply(templateName, ability, level);
        }
        // 应用额外配置（可覆盖模板默认值）
        configure?.Invoke(ability);

        return AttachAbilityToSlot(unit, ability, slotIndex);
    }

    /// <summary>
    ///     将已存在的技能实体装配到指定槽位
    /// </summary>
    public static Entity AttachAbilityToSlot(Entity unit, Entity ability, int slotIndex)
    {
        GameContext.RequireSync();
        if (!TryAttachCore(unit, ability, slotIndex, out var error))
            throw new InvalidOperationException(error);
        return ability;
    }

    /// <summary>
    ///     技能挂载的共享实现：校验 → 写归属/槽位 → 触发 OnGranted。
    ///     同步入口与请求工作流都走这里，避免两条路径行为分叉。
    /// </summary>
    internal static bool TryAttachCore(Entity unit, Entity ability, int slotIndex, out string? error)
    {
        error = null;

        if (!unit.TryGetComponent<AbilitySlotContainer>(out var container))
        {
            error = $"单位 {unit.Id} 没有 AbilitySlotContainer 组件";
            return false;
        }

        if (ability.IsNull || !ability.TryGetComponent<AbilityBase>(out _))
        {
            error = "技能实体无效";
            return false;
        }

        if (slotIndex < 0 || slotIndex >= container.maxSlots)
        {
            error = $"槽位索引 {slotIndex} 超出范围 [0, {container.maxSlots})";
            return false;
        }

        if (IsSlotOccupied(unit, slotIndex))
        {
            error = $"槽位 {slotIndex} 已被占用";
            return false;
        }

        if (ability.TryGetComponent<AbilityOwner>(out var owner) && !owner.owner.IsNull)
        {
            error = $"技能 {ability.Id} 已经装配到单位 {owner.owner.Id}";
            return false;
        }

        ability.AddComponent(new AbilitySlotIndex { slotIndex = slotIndex });
        ability.AddComponent(new AbilityOwner(unit));
        ability.AddComponent(new AbilityMountInfo
        {
            mountType = AbilityMountType.Slot
        });

        if (ability.TryGetComponent<AttributeContributionEntry>(out _))
        {
            ability.AddComponent(new AttributeContributionSource
            {
                kind = Components.ModifierSourceType.Ability
            });
            ability.AddComponent(new AbilityAttrApplyRequest());
            ability.RemoveComponent<AbilityAttrRemoveRequest>();
        }

        container.currentCount++;
        unit.AddComponent(container);

        GameplayEvents.Emit(unit.Store, new AbilityGrantedEvent
        {
            unit = unit,
            ability = ability
        }, unit, unit);
        AbilityEffectHelper.TriggerBehaviorEffect(unit, ability, AbilityBehaviorTrigger.OnGranted, unit);
        return true;
    }

    /// <summary>
    ///     添加技能到第一个空闲槽位
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="templateName">技能模板名称</param>
    /// <param name="level">技能初始等级</param>
    /// <param name="configure">可选的额外配置</param>
    /// <returns>创建的技能 Entity</returns>
    /// <exception cref="InvalidOperationException">没有空闲槽位</exception>
    public static Entity AddAbility(
        Entity unit,
        string templateName,
        int level = 1,
        Action<Entity>? configure = null)
    {
        GameContext.RequireSync();
        var freeSlot = GetFirstFreeSlot(unit);
        if (freeSlot < 0)
            throw new InvalidOperationException($"单位 {unit.Id} 没有空闲的技能槽位");
        return AddAbilityToSlot(unit, templateName, freeSlot, level, configure);
    }

    #endregion

    #region 移除技能

    /// <summary>
    ///     从槽位移除技能
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="slotIndex">要移除的槽位索引</param>
    /// <returns>是否成功移除</returns>
    public static bool RemoveAbilityFromSlot(Entity unit, int slotIndex)
    {
        GameContext.RequireSync();
        return TryRemoveCore(unit, slotIndex, destroyAbility: true);
    }

    /// <summary>
    ///     技能移除的共享实现：扣计数 → 触发 OnRemoved → 解除归属/槽位 → 按需销毁。
    ///     同步入口与请求工作流都走这里。
    /// </summary>
    internal static bool TryRemoveCore(Entity unit, int slotIndex, bool destroyAbility)
    {
        var ability = GetAbilityAtSlot(unit, slotIndex);
        if (ability == null) return false;

        if (unit.TryGetComponent<AbilitySlotContainer>(out var container))
        {
            container.currentCount = Math.Max(0, container.currentCount - 1);
            unit.AddComponent(container);
        }

        GameplayEvents.Emit(unit.Store, new AbilityRemovedEvent
        {
            unit = unit,
            ability = ability.Value
        }, unit, unit);
        AbilityEffectHelper.TriggerBehaviorEffect(unit, ability.Value, AbilityBehaviorTrigger.OnRemoved, unit);

        DetachRuntime(ability.Value);
        ability.Value.RemoveComponent<AbilityOwner>();
        ability.Value.RemoveComponent<AbilitySlotIndex>();
        ability.Value.AddComponent(new AbilityMountInfo
        {
            mountType = AbilityMountType.NonSlot
        });

        if (destroyAbility)
            Helpers.AbilityHelper.RemoveAbility(ability.Value);

        return true;
    }

    /// <summary>
    /// 解除归属前清理技能的运行时痕迹：结束引用它的请求、施法、引导与走位（按技能身份，与物品无关），
    /// 并直接回收以它为来源的属性修改器。不能依赖 AbilityAttrRemoveRequest：
    /// 该请求需要 AbilityOwner 才能被消费，而 AbilityOwner 随后就被移除。
    /// </summary>
    internal static void DetachRuntime(Entity ability)
    {
        ItemCompanionCastCleanup.Cleanup(ability);
        ability.RemoveComponent<AbilityAttrApplyRequest>();
        ModifyHelper.RemoveModifiersFromSource(ability);
    }

    /// <summary>
    /// 移除单位拥有的所有技能（含无槽位的伴生技能）。
    /// 带槽位者走槽位移除流程；无槽位者直接走 AbilityHelper.RemoveAbility，避免遗留悬挂 AbilityOwner。
    /// </summary>
    public static void RemoveAllAbilities(Entity unit)
    {
        GameContext.RequireSync();
        var abilities = GetAllAbilities(unit);
        foreach (var ability in abilities)
        {
            if (ability.IsNull)
                continue;

            if (ability.TryGetComponent<AbilitySlotIndex>(out var slotIndex))
            {
                RemoveAbilityFromSlot(unit, slotIndex.slotIndex);
            }
            else
            {
                Helpers.AbilityHelper.RemoveAbility(ability);
            }
        }
    }

    #endregion

    #region 槽位操作

    /// <summary>
    ///     交换两个槽位的技能
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="slotA">槽位 A 索引</param>
    /// <param name="slotB">槽位 B 索引</param>
    public static void SwapAbilities(Entity unit, int slotA, int slotB)
    {
        GameContext.RequireSync();
        if (slotA == slotB) return;

        var abilityA = GetAbilityAtSlot(unit, slotA);
        var abilityB = GetAbilityAtSlot(unit, slotB);

        // 交换槽位索引
        if (abilityA.HasValue)
        {
            var indexA = abilityA.Value.GetComponent<AbilitySlotIndex>();
            indexA.slotIndex = slotB;
            abilityA.Value.AddComponent(indexA);
        }

        if (abilityB.HasValue)
        {
            var indexB = abilityB.Value.GetComponent<AbilitySlotIndex>();
            indexB.slotIndex = slotA;
            abilityB.Value.AddComponent(indexB);
        }
    }

    /// <summary>
    ///     扩展槽位数量
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="additionalSlots">要增加的槽位数</param>
    public static void ExpandSlots(Entity unit, int additionalSlots)
    {
        GameContext.RequireSync();
        if (additionalSlots <= 0) return;

        if (unit.TryGetComponent<AbilitySlotContainer>(out var container))
        {
            container.maxSlots += additionalSlots;
            unit.AddComponent(container);
        }
    }

    /// <summary>
    ///     设置槽位数量（可增可减，但不能低于当前已使用数量）
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="newMaxSlots">新的最大槽位数</param>
    public static void SetMaxSlots(Entity unit, int newMaxSlots)
    {
        GameContext.RequireSync();
        if (unit.TryGetComponent<AbilitySlotContainer>(out var container))
        {
            if (newMaxSlots < container.currentCount)
                throw new InvalidOperationException(
                    $"无法将槽位数设置为 {newMaxSlots}，当前已使用 {container.currentCount} 个槽位");
            container.maxSlots = newMaxSlots;
            unit.AddComponent(container);
        }
    }

    #endregion

    #region 查询

    /// <summary>
    ///     获取指定槽位的技能
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="slotIndex">槽位索引</param>
    /// <returns>技能 Entity，如果槽位为空则返回 null</returns>
    public static Entity? GetAbilityAtSlot(Entity unit, int slotIndex)
    {
        var links = unit.GetIncomingLinks<AbilityOwner>();
        foreach (var link in links)
        {
            var abilityEntity = link.Entity;
            if (abilityEntity.TryGetComponent<AbilitySlotIndex>(out var index) && index.slotIndex == slotIndex)
                return abilityEntity;
        }

        return null;
    }

    /// <summary>
    ///     检查槽位是否已被占用
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <param name="slotIndex">槽位索引</param>
    /// <returns>是否已被占用</returns>
    public static bool IsSlotOccupied(Entity unit, int slotIndex)
    {
        return GetAbilityAtSlot(unit, slotIndex) != null;
    }

    /// <summary>
    ///     获取单位的所有技能
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <returns>技能 Entity 列表</returns>
    public static List<Entity> GetAllAbilities(Entity unit)
    {
        var abilities = new List<Entity>();
        var links = unit.GetIncomingLinks<AbilityOwner>();
        foreach (var link in links)
            abilities.Add(link.Entity);
        return abilities;
    }

    /// <summary>
    ///     获取第一个空闲槽位索引
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <returns>空闲槽位索引，如果没有空闲槽位则返回 -1</returns>
    public static int GetFirstFreeSlot(Entity unit)
    {
        if (!unit.TryGetComponent<AbilitySlotContainer>(out var container)) return -1;

        for (var i = 0; i < container.maxSlots; i++)
            if (!IsSlotOccupied(unit, i))
                return i;

        return -1;
    }

    /// <summary>
    ///     获取已使用的槽位数
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <returns>已使用的槽位数</returns>
    public static int GetUsedSlotCount(Entity unit)
    {
        if (unit.TryGetComponent<AbilitySlotContainer>(out var container))
            return container.currentCount;
        return 0;
    }

    /// <summary>
    ///     获取最大槽位数
    /// </summary>
    /// <param name="unit">目标单位 Entity</param>
    /// <returns>最大槽位数</returns>
    public static int GetMaxSlots(Entity unit)
    {
        if (unit.TryGetComponent<AbilitySlotContainer>(out var container))
            return container.maxSlots;
        return 0;
    }

    #endregion
}
