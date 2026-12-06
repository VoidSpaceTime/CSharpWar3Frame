using Friflo.Engine.ECS;

namespace War3Frame.Systems.Native;

/// <summary>
/// 原生生命/法力基线：属性投影按 <c>current/final × 10000</c> 写入，
/// 因此原生上限必须先统一为 10000，否则写入值会被单位自带上限截断。
/// </summary>
public static class UnitNativeState
{
    /// <summary>与属性投影、复活系统共用的满值刻度。</summary>
    public const float FullScale = 10000f;

    /// <summary>框架创建的单位：上限与当前值都置满，随后由属性同步修正当前值。</summary>
    public static void InitializeFull(JUnit unit)
    {
        if (unit.Handle == IntPtr.Zero) return;
        JassApi.SetUnitState(unit, Blizzard.UNIT_STATE_MAX_LIFE, FullScale);
        JassApi.SetUnitState(unit, Blizzard.UNIT_STATE_MAX_MANA, FullScale);
        JassApi.SetUnitState(unit, Blizzard.UNIT_STATE_LIFE, FullScale);
        JassApi.SetUnitState(unit, Blizzard.UNIT_STATE_MANA, FullScale);
    }

    /// <summary>地图预置单位：只统一上限，保留其相对生命/法力比例。</summary>
    public static void NormalizeMax(JUnit unit)
    {
        // 回归里用零句柄驱动纯索引部分，不得触发原生调用。
        if (unit.Handle == IntPtr.Zero) return;
        JassApi.SetUnitState(unit, Blizzard.UNIT_STATE_MAX_LIFE, FullScale);
        JassApi.SetUnitState(unit, Blizzard.UNIT_STATE_MAX_MANA, FullScale);
    }
}
