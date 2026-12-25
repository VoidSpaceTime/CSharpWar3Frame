using System;
using Friflo.Engine.ECS;
using War3Frame.Src.Components;

namespace War3Frame.Helpers;

/// <summary>
/// 触发器规则注册入口。
/// 创建独立触发器实体（TriggerSpec 配置 + TriggerRuntime 状态），由 TriggerSystem 统一匹配。
/// 注销 = 删除返回的实体。
/// </summary>
public static class TriggerHelper
{
    /// <summary>按 Builder 配置创建触发器规则实体。</summary>
    public static Entity Register(EntityStore store, Func<TriggerSpecBuilder, TriggerSpecBuilder> configure)
    {
        GameContext.RequireSync();
        ArgumentNullException.ThrowIfNull(configure);
        var builder = configure(new TriggerSpecBuilder())
                      ?? throw new InvalidOperationException("触发器配置必须返回 TriggerSpecBuilder");
        return Register(store, builder.Build());
    }

    /// <summary>按已构建的 TriggerSpec 创建触发器规则实体。</summary>
    public static Entity Register(EntityStore store, TriggerSpec spec)
    {
        GameContext.RequireSync();
        Validate(spec);
        return store.CreateEntity(spec, new TriggerRuntime());
    }

    /// <summary>
    /// 注册时校验策略参数、条件/动作 id 与内置参数长度，尽早暴露规则配置错误。
    /// 自定义条件/动作（id ≥ 100）只校验是否已注册，参数含义由注册方负责。
    /// </summary>
    private static void Validate(TriggerSpec spec)
    {
        if (spec.policy.kind == TriggerPolicyKind.Cooldown && spec.policy.cooldown < 0f)
            throw new ArgumentException("Cooldown 策略的冷却时间不能为负", nameof(spec));
        if (spec.policy.kind == TriggerPolicyKind.Count && spec.policy.maxCount <= 0)
            throw new ArgumentException("Count 策略的最大次数必须为正", nameof(spec));

        if (spec.conditions != null)
            foreach (var condition in spec.conditions)
                ValidateCondition(condition);

        if (spec.actions != null)
            foreach (var action in spec.actions)
                ValidateAction(action);
    }

    private static void ValidateCondition(TriggerCondition condition)
    {
        if (condition.conditionId == 0)
            return; // 恒真

        if (!TriggerConditionRegistry.TryGet(condition.conditionId, out _))
            throw new ArgumentException($"未注册的触发器条件 id: {condition.conditionId}");

        switch (condition.conditionId)
        {
            case 1 when (condition.paramF?.Length ?? 0) < 1:
                throw new ArgumentException("DamageGreater 需要 paramF[0]=伤害阈值");
            case 2 or 3 when (condition.paramE?.Length ?? 0) < 1:
                throw new ArgumentException("TargetIs / SourceIs 需要 paramE[0]=单位");
            case 4 when (condition.paramS?.Length ?? 0) < 1:
                throw new ArgumentException("HasBuff 需要 paramS[0]=buffId");
            case 5 or 6 when (condition.paramF?.Length ?? 0) < 1:
                throw new ArgumentException("HealthBelow / HealthAbove 需要 paramF[0]=生命百分比");
        }
    }

    private static void ValidateAction(TriggerAction action)
    {
        if (!TriggerActionRegistry.TryGet(action.actionId, out _))
            throw new ArgumentException($"未注册的触发器动作 id: {action.actionId}");

        switch (action.actionId)
        {
            case 1 or 2 when (action.paramF?.Length ?? 0) < 1:
                throw new ArgumentException("Damage / Heal 需要 paramF[0]=数值");
            case 3 when (action.paramS?.Length ?? 0) < 1 || (action.paramF?.Length ?? 0) < 4:
                throw new ArgumentException("BuffApply 需要 paramS[0]=buffId 与 paramF[0..3]=属性/修改方式/数值/时长");
            case 4 when (action.paramF?.Length ?? 0) < 2:
                throw new ArgumentException("Move 需要 paramF[0..1]=目标坐标");
            case 6 when (action.paramS?.Length ?? 0) < 1:
                throw new ArgumentException("RemoveBuff 需要 paramS[0]=buffId");
            case 5 when (action.paramE?.Length ?? 0) < 1:
                throw new ArgumentException("Cast 需要 paramE[0]=技能实体");
        }
    }
}