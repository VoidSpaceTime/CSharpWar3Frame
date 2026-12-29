using System.Collections.Generic;
using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Src.Components;

namespace War3Frame;

/// <summary>控制进入时挂到单位上的可选原生视觉配置；模型路径由地图显式配置，不内置资源。</summary>
public readonly record struct ControlVisualSpec(string Model, EffectAttachType AttachPoint);

/// <summary>
/// 控制状态的表现配置与附着特效生命周期入口。
/// 只创建/销毁 ECS 特效实体，原生 AddSpecialEffectTarget / 句柄配对仍由 EffectNativeSystem 负责。
/// </summary>
public static class ControlPresentationRegistry
{
    private static readonly Dictionary<ControlType, ControlVisualSpec> _visuals = new();

    /// <summary>配置某控制类型的附着特效；model 为空时移除配置（保持原生暂停但不创建特效）。</summary>
    public static void Configure(ControlType controlType, string? model,
        EffectAttachType attachPoint = EffectAttachType.Head)
    {
        GameContext.RequireSync();
        if (string.IsNullOrWhiteSpace(model))
        {
            _visuals.Remove(controlType);
            return;
        }
        _visuals[controlType] = new ControlVisualSpec(model, attachPoint);
    }

    /// <summary>读取指定控制类型的视觉配置。</summary>
    public static bool TryGet(ControlType controlType, out ControlVisualSpec spec)
        => _visuals.TryGetValue(controlType, out spec);

    /// <summary>清空全部配置（测试隔离与地图重置用）。</summary>
    public static void Reset()
    {
        GameContext.RequireSync();
        _visuals.Clear();
    }

    /// <summary>控制进入/退出时创建或销毁附着特效；仅由主线程 Sync 驱动。</summary>
    internal static void ApplyVisual(Entity unit, ControlType controlType, bool active)
    {
        if (unit.IsNull)
            return;

        if (!active)
        {
            ReleaseVisual(unit);
            return;
        }

        if (!TryGet(controlType, out var spec))
            return;

        if (unit.TryGetComponent<ControlVisualAttachment>(out var existing)
            && !existing.effect.IsNull)
            return;

        var store = unit.Store;
        if (store == null)
            return;

        var effect = store.CreateEntity(
            new EffectBase
            {
                model = spec.Model,
                sizeScale = 1f,
                speed = 1f,
                visible = true,
                alpha = 255,
                red = 255,
                green = 255,
                blue = 255,
                effectType = EffectType.Attach
            },
            new EffectAttachment
            {
                target = unit,
                attachType = spec.AttachPoint
            },
            Duration.Create(-1f));
        effect.AddTag<RequireUnitAttachmentTag>();

        unit.AddComponent(new ControlVisualAttachment { effect = effect });
    }

    /// <summary>销毁单位当前持有的控制附着特效并移除状态；控制退出与单位销毁共用。</summary>
    public static void ReleaseVisual(Entity unit)
    {
        GameContext.RequireSync();
        if (unit.IsNull)
            return;

        if (unit.TryGetComponent<ControlVisualAttachment>(out var attachment)
            && !attachment.effect.IsNull)
        {
            EffectHelper.Destroy(attachment.effect, hideFirst: true);
        }
        unit.RemoveComponent<ControlVisualAttachment>();
    }
}
