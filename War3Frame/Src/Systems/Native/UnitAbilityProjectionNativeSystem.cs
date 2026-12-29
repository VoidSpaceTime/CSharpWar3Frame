using System;
using System.Collections.Generic;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Components;
using War3Frame.Systems;

namespace War3Frame.Systems.Native;

/// <summary>
/// 能力型原生投影系统（order 49，属性重算 45 与控制跳变 46 之后）：
/// 隐身/无敌/显隐侦测/视野加成通过原生能力切换，冻结投影模型时间缩放与可选顶点色；自定义能力物体由地图 table/ability.ini 提供。
/// compare-sync 在增删失败时保留未完成状态逐帧重试，并每秒核对已应用能力是否被原生路径清除。
/// </summary>
[SystemRegister(SystemKind.Interval, 49)]
public class UnitAbilityProjectionNativeSystem : QuerySystem<UnitNative>, ITimedSystem
{
    public float Interval => 0.03125f;

    private const string Suffix = "0123456789ABCDEFGHIJ";
    private const int SightGradeCount = 20;
    private const float VerifyInterval = 1f;
    // 自定义能力 ID 约定：W3FI=隐身(Apiv)，W3C*=显隐侦测(Adts)，W3A*/W3B*=视野加/减(AIsi)；由项目 w3x/table/ability.ini 定义。
    private static readonly int InvisibleAbility = FourCc.ToId("W3FI");
    // 无敌直接复用标准原版能力 Avul（参考 xlik 做法），不需要自定义对象数据。
    private static readonly int InvulnerableAbility = FourCc.ToId("Avul");
    private static readonly int[] DetectAbilityIds = BuildAbilityIds("W3C", 20);
    private static readonly int[] DetectRanges = BuildDetectRanges();
    private static readonly int[] SightValues = [1, 2, 3, 4, 5, 10, 20, 30, 40, 50, 100, 200, 300, 400, 500, 1000, 2000, 3000, 4000, 5000];
    private static readonly int[] SightAddIds = BuildAbilityIds("W3A", SightValues.Length);
    private static readonly int[] SightSubIds = BuildAbilityIds("W3B", SightValues.Length);
    // 每个梯度能力只能开关一次，可表达的最大绝对值为各档位之和（16665）。
    private static readonly int MaxSightBonus = SumSightValues();

    private readonly List<(Entity entity, UnitNativeAbilityProjectionState state)> _pending = new();
    private float _verifyTimer;

    protected override void OnUpdate()
    {
        _verifyTimer -= Tick.deltaTime;
        var verifyNow = _verifyTimer <= 0f;
        if (verifyNow)
            _verifyTimer = VerifyInterval;

        _pending.Clear();
        Query.ForEachEntity((ref UnitNative native, Entity entity) =>
        {
            if (native.unit is null || native.unit.Handle == IntPtr.Zero)
                return;

            var handle = native.unit.Handle;
            var existed = entity.TryGetComponent<UnitNativeAbilityProjectionState>(out var state);
            var changed = false;
            if (!existed)
            {
                state = new UnitNativeAbilityProjectionState { unitHandle = handle };
            }
            else if (state.unitHandle != handle)
            {
                // 单位绑定到新的原生句柄：旧快照不能代表新句柄状态，全部按未应用重新对账。
                state = new UnitNativeAbilityProjectionState { unitHandle = handle };
                changed = true;
            }

            var invisible = AttributeHelper.GetFinalValue(entity, AttributeHelper.Invisible) > 0f;
            if (state.invisibleApplied != invisible)
            {
                if (TrySetAbility(native.unit, InvisibleAbility, invisible))
                {
                    state.invisibleApplied = invisible;
                    changed = true;
                }
            }

            var invulnerable = AttributeHelper.GetFinalValue(entity, AttributeHelper.Invulnerable) > 0f;
            if (state.invulnerableApplied != invulnerable)
            {
                if (invulnerable)
                {
                    // 只记录本次投影真正添加的 Avul；单位模板自带 Avul 时不得在解除投影时移除原作者能力。
                    if (JassApi.GetUnitAbilityLevel(native.unit, InvulnerableAbility) > 0)
                    {
                        state.invulnerableApplied = true;
                        state.invulnerableAddedByProjection = false;
                        changed = true;
                    }
                    else if (JassApi.UnitAddAbility(native.unit, InvulnerableAbility))
                    {
                        state.invulnerableApplied = true;
                        state.invulnerableAddedByProjection = true;
                        changed = true;
                    }
                }
                else if (!state.invulnerableAddedByProjection)
                {
                    state.invulnerableApplied = false;
                    changed = true;
                }
                else if (TrySetAbility(native.unit, InvulnerableAbility, false))
                {
                    state.invulnerableApplied = false;
                    state.invulnerableAddedByProjection = false;
                    changed = true;
                }
            }

            var detect = NormalizeDetectRange(AttributeHelper.GetFinalValue(entity, AttributeHelper.DetectRange));
            if (state.detectRange != detect)
            {
                var removed = true;
                if (state.detectRange > 0)
                {
                    removed = TrySetAbility(native.unit, DetectAbilityId(state.detectRange), false);
                    if (removed)
                    {
                        state.detectRange = 0;
                        changed = true;
                    }
                }

                if (removed && detect > 0 && state.detectRange == 0)
                {
                    if (TrySetAbility(native.unit, DetectAbilityId(detect), true))
                    {
                        state.detectRange = detect;
                        changed = true;
                    }
                }
            }

            var sight = NormalizeSightBonus(AttributeHelper.GetFinalValue(entity, AttributeHelper.SightBonus));
            var desiredSight = BuildSightMask(sight);
            if (state.sightMask != desiredSight)
            {
                // 按档位差量同步：先移除不再需要的已应用档位，全部成功后再添加目标档位。
                var cleared = true;
                for (var i = 0; i < SightGradeCount * 2; i++)
                {
                    var bit = 1UL << i;
                    if ((state.sightMask & bit) == 0 || (desiredSight & bit) != 0)
                        continue;
                    if (TrySetAbility(native.unit, SightAbilityId(i), false))
                    {
                        state.sightMask &= ~bit;
                        changed = true;
                    }
                    else
                    {
                        cleared = false;
                    }
                }

                if (cleared)
                {
                    for (var i = 0; i < SightGradeCount * 2; i++)
                    {
                        var bit = 1UL << i;
                        if ((desiredSight & bit) == 0 || (state.sightMask & bit) != 0)
                            continue;
                        if (TrySetAbility(native.unit, SightAbilityId(i), true))
                        {
                            state.sightMask |= bit;
                            changed = true;
                        }
                    }
                }
            }

            var freeze = AttributeHelper.GetFinalValue(entity, AttributeHelper.Freeze) > 0f;
            if (state.freezeApplied != freeze)
            {
                if (freeze)
                {
                    JassApi.SetUnitTimeScale(native.unit, 0f);
                    if (entity.TryGetComponent<UnitFreezeTint>(out var tint))
                    {
                        JassApi.SetUnitVertexColor(native.unit, tint.red, tint.green, tint.blue, tint.alpha);
                        state.freezeTinted = true;
                    }
                }
                else
                {
                    JassApi.SetUnitTimeScale(native.unit, 1f);
                    if (state.freezeTinted)
                    {
                        JassApi.SetUnitVertexColor(native.unit, 255, 255, 255, 255);
                        state.freezeTinted = false;
                    }
                }
                state.freezeApplied = freeze;
                changed = true;
            }

            // 核对不看本轮是否已有变化：只补回“目标仍生效且已确认应用”的能力，解除或换档中的能力交给转换路径重试。
            if (verifyNow && VerifyApplied(native.unit, ref state, invisible, invulnerable, detect, desiredSight))
                changed = true;

            if (changed)
                _pending.Add((entity, state));
        });

        foreach (var (entity, state) in _pending)
        {
            if (!entity.IsNull)
                entity.AddComponent(state);
        }
    }

    /// <summary>
    /// 周期核对已应用能力是否仍存在（原生变身/重置会清除非永久能力）。
    /// 只处理“目标仍生效且有已应用记录”的项；正在解除或换档的项不补回，避免与转换路径互相抵消。
    /// </summary>
    private static bool VerifyApplied(JUnit unit, ref UnitNativeAbilityProjectionState state,
        bool desiredInvisible, bool desiredInvulnerable, int desiredDetect, ulong desiredSight)
    {
        var changed = false;

        if (desiredInvisible && state.invisibleApplied
            && JassApi.GetUnitAbilityLevel(unit, InvisibleAbility) == 0)
        {
            if (!JassApi.UnitAddAbility(unit, InvisibleAbility))
                state.invisibleApplied = false;
            changed = true;
        }

        if (desiredInvulnerable && state.invulnerableApplied
            && JassApi.GetUnitAbilityLevel(unit, InvulnerableAbility) == 0)
        {
            if (JassApi.UnitAddAbility(unit, InvulnerableAbility))
                state.invulnerableAddedByProjection = true;
            else
            {
                state.invulnerableApplied = false;
                state.invulnerableAddedByProjection = false;
            }
            changed = true;
        }

        if (desiredDetect > 0 && state.detectRange == desiredDetect
            && JassApi.GetUnitAbilityLevel(unit, DetectAbilityId(state.detectRange)) == 0)
        {
            if (!JassApi.UnitAddAbility(unit, DetectAbilityId(state.detectRange)))
                state.detectRange = 0;
            changed = true;
        }

        var verifyMask = state.sightMask & desiredSight;
        for (var i = 0; i < SightGradeCount * 2 && verifyMask != 0; i++)
        {
            var bit = 1UL << i;
            if ((verifyMask & bit) == 0 || JassApi.GetUnitAbilityLevel(unit, SightAbilityId(i)) > 0)
                continue;
            if (!JassApi.UnitAddAbility(unit, SightAbilityId(i)))
            {
                // 该档位补回失败：只清除该档位的已应用记录，下一帧常规转换路径会重新尝试。
                state.sightMask &= ~bit;
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>按前缀与后缀表生成 20 个自定义能力 rawcode。</summary>
    private static int[] BuildAbilityIds(string prefix, int count)
    {
        var ids = new int[count];
        for (var i = 0; i < count; i++)
            ids[i] = FourCc.ToId(prefix + Suffix[i]);
        return ids;
    }

    /// <summary>显隐侦测半径档位：100..2000，每 100 一档。</summary>
    private static int[] BuildDetectRanges()
    {
        var ranges = new int[20];
        for (var i = 0; i < ranges.Length; i++)
            ranges[i] = (i + 1) * 100;
        return ranges;
    }

    /// <summary>计算全部视野梯度之和，作为可表达的最大绝对视野加成。</summary>
    private static int SumSightValues()
    {
        var sum = 0;
        foreach (var value in SightValues)
            sum += value;
        return sum;
    }

    /// <summary>
    /// 显隐侦测半径规范化：四舍五入到 100 档并限制 100..2000；
    /// 非正、非有限或舍入后小于 100（如 1..49）视为 0（无侦测）。
    /// </summary>
    private static int NormalizeDetectRange(float value)
    {
        if (!float.IsFinite(value) || value < 50f)
            return 0;
        var steps = (int)MathF.Floor(value / 100f + 0.5f);
        if (steps < 1) return 0;
        if (steps > 20) steps = 20;
        return steps * 100;
    }

    /// <summary>视野加成规范化：四舍五入（0.5 远离零）取整并限制在梯度可表达范围内。</summary>
    private static int NormalizeSightBonus(float value)
    {
        if (!float.IsFinite(value))
            return 0;
        if (value >= MaxSightBonus)
            return MaxSightBonus;
        if (value <= -MaxSightBonus)
            return -MaxSightBonus;
        return (int)MathF.Round(value, MidpointRounding.AwayFromZero);
    }

    /// <summary>把能力的原生层级同步到期望开关状态；返回是否已确认达到期望状态。</summary>
    private static bool TrySetAbility(JUnit unit, int abilityId, bool active)
    {
        if (active)
            return JassApi.GetUnitAbilityLevel(unit, abilityId) > 0 || JassApi.UnitAddAbility(unit, abilityId);
        return JassApi.GetUnitAbilityLevel(unit, abilityId) == 0 || JassApi.UnitRemoveAbility(unit, abilityId);
    }

    /// <summary>按档位取显隐侦测能力 rawcode；非法档位返回 0（调用方不会使用）。</summary>
    private static int DetectAbilityId(int range)
    {
        var index = Array.IndexOf(DetectRanges, range);
        return index >= 0 ? DetectAbilityIds[index] : 0;
    }

    /// <summary>按梯度降序把视野加成分解为能力位图：位 0..19 为 W3A*（正），位 20..39 为 W3B*（负），每档最多一次。</summary>
    private static ulong BuildSightMask(int bonus)
    {
        if (bonus == 0)
            return 0;
        var remaining = Math.Abs(bonus);
        var offset = bonus > 0 ? 0 : SightGradeCount;
        var mask = 0UL;
        for (var i = SightValues.Length - 1; i >= 0 && remaining > 0; i--)
        {
            if (remaining < SightValues[i])
                continue;
            mask |= 1UL << (offset + i);
            remaining -= SightValues[i];
        }
        return mask;
    }

    /// <summary>把视野位图索引映射回能力 rawcode（0..19 正加成，20..39 负加成）。</summary>
    private static int SightAbilityId(int bitIndex)
    {
        return bitIndex < SightGradeCount
            ? SightAddIds[bitIndex]
            : SightSubIds[bitIndex - SightGradeCount];
    }
}
