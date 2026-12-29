using Friflo.Engine.ECS;
using War3Frame.Components;

namespace War3Frame;

/// <summary>
/// 变形/模型覆盖的 ECS 入口：只写 UnitFormState，原生 DzSetUnitModel 投影由 UnitFormNativeSystem 负责。
/// 1.27 无可靠 GetUnitModel，restoreModel 必须由调用方显式提供。
/// 覆盖契约：单位已有活动形态（含尚未经过 Native 收尾的失效来源形态）时，恢复模型沿用最初基线，
/// 后续覆盖调用传入的 restoreModel 不改变基线，避免部分投影后恢复到错误模型。
/// </summary>
public static class UnitFormHelper
{
    /// <summary>施加或覆盖单位的模型形态状态。</summary>
    public static void Apply(Entity unit, string model, string restoreModel, Entity source = default, int priority = 0)
    {
        GameContext.RequireSync();
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(restoreModel);
        if (unit.IsNull)
            throw new ArgumentException("Unit cannot be null.", nameof(unit));
        // 非默认但已失效的来源不参与写入或优先级竞争，避免覆盖当前有效形态。
        if (source != default && source.IsNull)
            return;

        if (unit.TryGetComponent<UnitFormState>(out var existing))
        {
            var baseline = existing.restoreModel;
            if (existing.tiedToSource && existing.source.IsNull)
            {
                // 旧来源已失效：不参与优先级竞争，清理失效状态但保留最初恢复基线。
                unit.RemoveComponent<UnitFormState>();
                existing = default;
            }
            else if (existing.source != source && priority < existing.priority)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(baseline))
                restoreModel = baseline;
        }

        // 已有原生投影基线时（含 Clear/旧来源失效后尚未经过 Native 收尾的窗口），沿用首次投影的恢复模型。
        if (unit.TryGetComponent<UnitFormNativeState>(out var nativeState)
            && !string.IsNullOrWhiteSpace(nativeState.restoreModel))
        {
            restoreModel = nativeState.restoreModel;
        }

        var tiedToSource = source != default(Entity);
        unit.AddComponent(new UnitFormState
        {
            model = model,
            restoreModel = restoreModel,
            source = source,
            priority = priority,
            tiedToSource = tiedToSource
        });
    }

    /// <summary>移除指定来源施加的模型形态；来源不匹配（含已失效旧来源）时拒绝。</summary>
    public static bool Remove(Entity unit, Entity source = default)
    {
        GameContext.RequireSync();
        if (unit.IsNull || !unit.TryGetComponent<UnitFormState>(out var state))
            return false;
        if (state.source != source)
            return false;

        unit.RemoveComponent<UnitFormState>();
        return true;
    }

    /// <summary>强制清除模型形态（单位清理/测试用）。</summary>
    public static void Clear(Entity unit)
    {
        GameContext.RequireSync();
        if (!unit.IsNull)
            unit.RemoveComponent<UnitFormState>();
    }
}
