using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Src.Components;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>
/// 闪电链效果结算系统：ECS 确定跳数/衰减伤害，并为每跳创建 DamageRequest 与 LightningVisualRequest。
/// 不直接调用原生闪电 API；原生连线由 LightningNativeSystem 负责。
/// </summary>
[SystemRegister(SystemKind.Interval, 119)]
public class ChainLightningEffectSystem : QuerySystem<ChainLightningEffectData, EffectSource, EffectTargetInfo>
{
    public ChainLightningEffectSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        var pending = new List<Entity>();
        Query.ForEachEntity((ref ChainLightningEffectData data, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (!EffectSettlementHelper.CanSettle(effectEntity))
                return;
            pending.Add(effectEntity);
        });

        foreach (var effectEntity in pending)
        {
            if (!effectEntity.IsNull)
                Process(effectEntity);
        }
    }

    private static void Process(Entity effectEntity)
    {
        if (!effectEntity.TryGetComponent<ChainLightningEffectData>(out var data)
            || !effectEntity.TryGetComponent<EffectSource>(out var source)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        if (source.caster.IsNull || target.targetUnit.IsNull)
        {
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(ChainLightningEffectData));
            return;
        }

        var fallbackRadius = data.fallbackRadius > 0f
            ? data.fallbackRadius
            : AbilityHelper.GetRadius(source.ability);
        var radius = EffectFormulaRegistry.Resolve(
            source.caster, source.ability, target.targetUnit, effectEntity,
            data.radiusValue, fallbackRadius);

        var targets = ChainLightningHelper.CollectTargets(
            source.caster, target.targetUnit, data.maxJumps, radius);
        var baseAmount = EffectFormulaRegistry.Resolve(
            source.caster, source.ability, target.targetUnit, effectEntity,
            data.damageValue, data.fallbackDamage);
        var depth = TriggerChainRules.DepthOf(effectEntity);
        var decay = ChainLightningHelper.NormalizeDecay(data.decay);

        var previous = source.caster;
        for (var jump = 0; jump < targets.Count; jump++)
        {
            var current = targets[jump];
            var amount = baseAmount * MathF.Pow(decay, jump);
            if (!float.IsFinite(amount) || amount <= 0f)
                break;

            effectEntity.Store.CreateEntity(new DamageRequest
            {
                source = source.caster,
                target = current,
                damage = new DamageBase
                {
                    damage = amount,
                    damageType = data.damageType,
                    damageSrc = data.damageSrc,
                    source = source.caster,
                    target = current
                }
            }, new TriggerChain { depth = depth });

            if (!string.IsNullOrWhiteSpace(data.lightningCode))
            {
                var red = data.hasColor ? data.red : 1f;
                var green = data.hasColor ? data.green : 1f;
                var blue = data.hasColor ? data.blue : 1f;
                var alpha = data.hasColor ? data.alpha : 1f;
                ChainLightningHelper.CreateVisual(effectEntity.Store, previous, current,
                    data.lightningCode, data.lightningDuration, red, green, blue, alpha);
            }
            previous = current;
        }

        EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(ChainLightningEffectData));
    }
}
