using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

[SystemRegister(SystemKind.Interval)]
public class HealthSystem : QuerySystem<AttrValue, AttrTypeId, AttrOwner>
{
    protected override void OnUpdate()
    {
        // 死亡判定会改生命周期并建事件实体，属结构变更：先收集，循环外处理。
        var depleted = new List<Entity>();
        Query.ForEachEntity((ref AttrValue val, ref AttrTypeId type, ref AttrOwner owner, Entity attrEntity) =>
        {
            // 只处理 Health 属性
            if (type.typeId != AttributeHelper.Health) return;

            var unit = owner.owner;
            if (unit.IsNull || UnitHelper.IsDead(unit)) return;

            // 获取生命恢复属性（固定值 + 最大生命百分比）
            float flatRegen = AttributeHelper.GetFinalValue(unit, AttributeHelper.HealthRegen);
            float percentRegen = AttributeHelper.GetFinalValue(unit, AttributeHelper.HealthRegenPercent);
            float regen = flatRegen + val.finalValue * percentRegen;

            // 资源恢复只改 ECS current；原生生命同步由 UnitNativeSystem 统一执行。
            val.current += regen * Tick.deltaTime;
            // 最终值被压成负数时按 0 封顶，负恢复同样不能把当前值留在 0 以下。
            val.current = Math.Clamp(val.current, 0f, MathF.Max(0f, val.finalValue));
            if (val.current <= 0f) depleted.Add(unit);
        });

        // 负恢复耗尽生命视同死亡；KillUnit 自带 Alive→Death 守卫，不会重复广播。
        foreach (var unit in depleted)
            if (!unit.IsNull) UnitHelper.KillUnit(unit);
    }
}
