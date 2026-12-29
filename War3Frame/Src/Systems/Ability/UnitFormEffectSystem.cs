using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Helpers;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

/// <summary>
/// 单位形态覆盖效果结算系统（order 129，位于 BuffApplyResolve 127 之后）：
/// 消费独立的 UnitFormEffectData，以指定 buffId 的 Buff 实体为来源写 UnitFormState；
/// 若当前形态已绑定到同一个 Buff 实体（如 ReplaceIfLonger 拒绝或刷新），不重复覆盖模型。
/// </summary>
[SystemRegister(SystemKind.Interval, 129)]
public class UnitFormEffectSystem : QuerySystem<UnitFormEffectData, EffectSource, EffectTargetInfo>
{
    public UnitFormEffectSystem()
    {
        Filter.AnyTags(Tags.Get<EffectPendingTag>());
    }

    protected override void OnUpdate()
    {
        var pending = new List<Entity>();
        Query.ForEachEntity((ref UnitFormEffectData data, ref EffectSource source,
            ref EffectTargetInfo target, Entity effectEntity) =>
        {
            if (EffectSettlementHelper.CanSettle(effectEntity))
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
        if (!effectEntity.TryGetComponent<UnitFormEffectData>(out var data)
            || !effectEntity.TryGetComponent<EffectTargetInfo>(out var target))
            return;

        if (target.targetUnit.IsNull
            || string.IsNullOrWhiteSpace(data.buffId)
            || string.IsNullOrWhiteSpace(data.model)
            || string.IsNullOrWhiteSpace(data.restoreModel))
        {
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(UnitFormEffectData));
            return;
        }

        var buff = BuffHelper.FindBuffOnAttr(target.targetUnit, data.buffId, data.attrTypeId);
        if (buff.IsNull || !buff.TryGetComponent<BuffEffectOrigin>(out var origin) || origin.effect != effectEntity)
        {
            // 本次效果没有新建/替换对应 (buffId, attrTypeId) Buff（被 ReplaceIfLonger/刷新拒绝或未生效）：不覆盖当前形态。
            EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(UnitFormEffectData));
            return;
        }

        UnitFormHelper.Apply(target.targetUnit, data.model, data.restoreModel, buff);
        EffectSettlementHelper.MarkSettlementDone(effectEntity, typeof(UnitFormEffectData));
    }
}
