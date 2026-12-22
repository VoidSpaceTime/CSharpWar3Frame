using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Systems;

namespace War3Frame.Src.Systems;

[SystemRegister(SystemKind.Interval)]
public class ManaSystem : QuerySystem<AttrValue, AttrTypeId, AttrOwner>
{
    protected override void OnUpdate()
    {
        Query.ForEachEntity((ref AttrValue val, ref AttrTypeId type, ref AttrOwner owner, Entity attrEntity) =>
        {
            // 只处理 Mana 属性
            if (type.typeId != AttributeHelper.Mana) return;

            var unit = owner.owner;
            if (unit.IsNull || UnitHelper.IsDead(unit)) return;

            // 获取魔法恢复属性（固定值 + 最大魔法百分比）
            float flatRegen = AttributeHelper.GetFinalValue(unit, AttributeHelper.ManaRegen);
            float percentRegen = AttributeHelper.GetFinalValue(unit, AttributeHelper.ManaRegenPercent);
            float regen = flatRegen + val.finalValue * percentRegen;

            // 资源恢复只改 ECS current；原生魔法同步由 UnitNativeSystem 统一执行。
            // final 为负时按 0 封顶，负回复同样不能把当前法力留在 0 以下。
            val.current += regen * Tick.deltaTime;
            val.current = Math.Clamp(val.current, 0f, MathF.Max(0f, val.finalValue));
        });
    }
}
