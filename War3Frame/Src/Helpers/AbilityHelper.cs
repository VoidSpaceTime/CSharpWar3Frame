using Friflo.Engine.ECS;

namespace War3Frame.Helpers;

public static partial class AbilityHelper
{
    #region 创建技能

    public static Entity CreateAbility(
        string templateName,
        int level = 1,
        Action<Entity>? configure = null,
        EntityStore? store = null)
    {
        GameContext.RequireSync();
        store ??= Game.Store;

        var entity = store.CreateEntity(new AbilityBase
            {
                templateName = templateName,
                level = level,
                Name = templateName,
                Description = string.Empty,
                state = AbilityState.Ready
            },
            new AbilityMountInfo
            {
                mountType = AbilityMountType.NonSlot
            },
            new AbilityRuntime()
        );

        configure?.Invoke(entity);
        return entity;
    }

    public static void RemoveAbility(Entity ability)
    {
        GameContext.RequireSync();
        if (ability.IsNull) return;

        // 槽位技能统一走槽位移除流程，避免绕过 OnRemoved、槽位计数和 AbilityRemovedEvent。
        if (ability.TryGetComponent<AbilitySlotIndex>(out var slotIndex)
            && ability.TryGetComponent<AbilityOwner>(out var owner)
            && !owner.owner.IsNull
            && owner.owner.HasComponent<AbilitySlotContainer>())
        {
            if (AbilitySlotHelper.RemoveAbilityFromSlot(owner.owner, slotIndex.slotIndex))
                return;
        }

        RemoveAllStats(ability);
        ability.DeleteEntity();
    }

    public static Entity GrantAbilityToSlot(
        Entity unit,
        string templateName,
        int slotIndex,
        int level = 1,
        Action<Entity>? configure = null)
    {
        GameContext.RequireSync();
        return AbilitySlotHelper.AddAbilityToSlot(unit, templateName, slotIndex, level, configure);
    }

    public static Entity GrantAbility(
        Entity unit,
        string templateName,
        int level = 1,
        Action<Entity>? configure = null)
    {
        GameContext.RequireSync();
        return AbilitySlotHelper.AddAbility(unit, templateName, level, configure);
    }

    #endregion

    #region 状态控制

    /// <summary>
    /// 按技能冷却值进入 Cooldown，零或负冷却直接恢复 Ready。
    /// 供 helper 层与施法系统共用，不属于任何单一系统。
    /// </summary>
    public static void EnterCooldownOrReady(Entity ability)
    {
        GameContext.RequireSync();
        var cooldown = GetCooldown(ability);
        if (!ability.TryGetComponent<AbilityBase>(out var abilityBase))
            return;

        if (cooldown <= 0f)
        {
            ability.RemoveComponent<AbilityCooldownState>();
            abilityBase.state = AbilityState.Ready;
            ability.AddComponent(abilityBase);
            return;
        }

        abilityBase.state = AbilityState.Cooldown;
        ability.AddComponent(abilityBase);
        ability.AddComponent(new AbilityCooldownState { remaining = cooldown });
    }

    #endregion
}
