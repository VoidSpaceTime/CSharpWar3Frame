using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Src.Components;

namespace War3Frame;

/// <summary>
///     Buff Tick 行为接口
/// </summary>
public interface IBuffTickAction
{
    void Execute(Entity buffEntity, Entity target);
}

/// <summary>
///     Buff Tick 行为注册表
/// </summary>
public static class BuffTickActionRegistry
{
    private static readonly Dictionary<string, IBuffTickAction> _actions = new();

    static BuffTickActionRegistry()
    {
        // 注册内置行为
        Register("DealDamage", new DealDamageTickAction());
    }

    public static void Register(string id, IBuffTickAction action)
    {
        _actions[id] = action;
    }

    public static IBuffTickAction? Get(string? id)
    {
        return id != null && _actions.TryGetValue(id, out var action) ? action : null;
    }
}

/// <summary>
///     内置 Tick 行为：发送伤害请求
/// </summary>
internal class DealDamageTickAction : IBuffTickAction
{
    public void Execute(Entity buffEntity, Entity target)
    {
        if (!buffEntity.TryGetComponent<Buff>(out var buff))
        {
            return;
        }

        var store = buffEntity.Store;
        // 伤害来源：优先 Buff.caster（创建时解析的施法者单位）；回退 ModifySource.source
        Entity sourceUnit = !buff.caster.IsNull ? buff.caster : default;
        if (sourceUnit.IsNull && buffEntity.TryGetComponent<ModifySource>(out var source))
        {
            sourceUnit = source.source;
        }
        var damage = buff.tickValue;

        if (sourceUnit.IsNull)
        {
            return; // 无有效来源，跳过（避免产生无源伤害）
        }

        // 创建伤害请求：继承 Buff 实体的触发链深，避免周期伤害重置链深绕过 MaxDepth
        store.CreateEntity(
            new DamageRequest
            {
                // 外层 source/target 是 DamageResolveSystem 的唯一判据；只填内层会被当成无目标请求丢弃。
                source = sourceUnit,
                target = target,
                damage = new DamageBase
                {
                    damage = damage,
                    damageType = DamageType.Real, // DoT 默认真实伤害
                    damageSrc = DamageSrc.Skill,
                    source = sourceUnit,
                    target = target
                }
            },
            new TriggerChain { depth = TriggerChainRules.DepthOf(buffEntity) }
        );
    }
}

/// <summary>
///     Buff 规格（数据容器）
/// </summary>
public readonly struct BuffSpec
{
    public readonly string buffId;
    public readonly string? icon;
    public readonly int attrTypeId;
    public readonly ModifyType modifyType;
    public readonly float value;
    public readonly float duration;
    public readonly int maxStacks;
    public readonly BuffRefreshBehavior onDuplicate;
    public readonly float tickInterval;
    public readonly string? tickActionId;
    public readonly BuffTag tags;
    /// <summary>每跳数值；BuffKind.Tick 时作为每跳伤害，不参与属性贡献</summary>
    public readonly float tickValue;
    /// <summary>实体类型（Attribute/Tick/PureTag），构造时定型</summary>
    public readonly BuffKind kind;

    public BuffSpec(
        string buffId,
        string? icon,
        int attrTypeId,
        ModifyType modifyType,
        float value,
        float duration,
        int maxStacks,
        BuffRefreshBehavior onDuplicate,
        float tickInterval,
        string? tickActionId,
        BuffTag tags,
        float tickValue = 0f,
        BuffKind kind = BuffKind.Attribute)
    {
        this.buffId = buffId;
        this.icon = icon;
        this.attrTypeId = attrTypeId;
        this.modifyType = modifyType;
        this.value = value;
        this.duration = duration;
        this.maxStacks = maxStacks;
        this.onDuplicate = onDuplicate;
        this.tickInterval = tickInterval;
        this.tickActionId = tickActionId;
        this.tags = tags;
        this.tickValue = tickValue;
        this.kind = kind;
    }
}

/// <summary>
///     Buff 辅助类 - 提供便捷的 Buff 操作
/// </summary>
public static class BuffHelper
{
    private static long _nextBuffId = 0;
    #region 添加 Buff

    /// <summary>
    ///     为单位添加一个简单的限时 Buff
    /// </summary>
    public static Entity AddTimedBuff(
        EntityStore store,
        Entity unit,
        Entity source,
        string buffId,
        int attrTypeId,
        ModifyType modifyType,
        float value,
        float duration,
        BuffRefreshBehavior refreshBehavior = BuffRefreshBehavior.RefreshDuration)
    {
        return ApplyBuff(store, unit, source, new BuffSpec(
            buffId: buffId,
            icon: null,
            attrTypeId: attrTypeId,
            modifyType: modifyType,
            value: value,
            duration: duration,
            maxStacks: 1,
            onDuplicate: refreshBehavior,
            tickInterval: 0f,
            tickActionId: null,
            tags: BuffTag.None
        ));
    }

    /// <summary>
    ///     添加可堆叠的 Buff
    /// </summary>
    public static Entity AddStackableBuff(
        EntityStore store,
        Entity unit,
        Entity source,
        string buffId,
        int attrTypeId,
        ModifyType modifyType,
        float valuePerStack,
        int maxStacks,
        float duration,
        BuffRefreshBehavior refreshBehavior = BuffRefreshBehavior.RefreshAndStack)
    {
        return ApplyBuff(store, unit, source, new BuffSpec(
            buffId: buffId,
            icon: null,
            attrTypeId: attrTypeId,
            modifyType: modifyType,
            value: valuePerStack,
            duration: duration,
            maxStacks: maxStacks,
            onDuplicate: refreshBehavior,
            tickInterval: 0f,
            tickActionId: null,
            tags: BuffTag.None
        ));
    }

    #endregion

    #region 移除 Buff

    /// <summary>
    ///     移除单位身上"有时长"的 Buff（duration 剩余时间 &gt;= 0）；永久 Buff（-1）保留。
    ///     用于单位入池：临时负面状态不跨池，被动/装备的永久 Buff 不受影响。
    /// </summary>
    public static void RemoveTimedBuffs(Entity unit)
    {
        GameContext.RequireSync();
        if (unit.IsNull) return;

        var toDelete = new HashSet<Entity>();
        foreach (var (_, attrEntity) in AttributeHelper.GetAllAttrs(unit))
        {
            foreach (var link in attrEntity.GetIncomingLinks<ModifyTarget>())
            {
                var buffEntity = link.Entity;
                if (!buffEntity.TryGetComponent<Buff>(out _)) continue;
                if (buffEntity.TryGetComponent<Duration>(out var duration) && duration.remaining >= 0f)
                    toDelete.Add(buffEntity);
            }
        }

        foreach (var buff in toDelete)
        {
            if (buff.IsNull) continue;
            if (buff.TryGetComponent<ModifyTarget>(out var target) && !target.target.IsNull)
                target.target.AddTag<AttrDirty>();
            EmitRemoved(buff, BuffRemoveReason.Removed, unit);
            buff.DeleteEntity();
        }
    }

    /// <summary>
    ///     移除单位身上的指定 Buff
    /// </summary>
    public static void RemoveBuff(Entity unit, string buffId, int chainDepth = -1)
    {
        GameContext.RequireSync();
        // 同名 buff 可作用于多个属性，按 buffId 移除时删除全部实例；先收集再删除。
        var toDelete = new List<Entity>();
        foreach (var (_, attrEntity) in AttributeHelper.GetAllAttrs(unit))
        {
            foreach (var link in attrEntity.GetIncomingLinks<ModifyTarget>())
            {
                if (link.Entity.TryGetComponent<Buff>(out var buff) && buff.buffId == buffId)
                    toDelete.Add(link.Entity);
            }
        }

        foreach (var buff in toDelete)
        {
            if (buff.IsNull) continue;
            // 标记属性需要刷新
            if (buff.TryGetComponent<ModifyTarget>(out var target) && !target.target.IsNull)
            {
                target.target.AddTag<AttrDirty>();
            }
            EmitRemoved(buff, BuffRemoveReason.Removed, unit, chainDepth);
            buff.DeleteEntity();
        }
    }

    /// <summary>
    ///     移除单位的所有 Buff
    /// </summary>
    public static void RemoveAllBuffs(Entity unit)
    {
        GameContext.RequireSync();
        // 获取单位的所有属性
        var attrs = AttributeHelper.GetAllAttrs(unit);
        var affectedAttrs = new HashSet<Entity>();
        var toDelete = new List<Entity>();

        foreach (var (typeId, attrEntity) in attrs)
        {
            // 获取指向该属性的所有修改器
            var modifiers = attrEntity.GetIncomingLinks<ModifyTarget>();
            foreach (var link in modifiers)
            {
                if (link.Entity.TryGetComponent<Buff>(out _))
                {
                    toDelete.Add(link.Entity);
                    affectedAttrs.Add(attrEntity);
                }
            }
        }

        foreach (var buff in toDelete)
        {
            EmitRemoved(buff, BuffRemoveReason.Removed, unit);
            buff.DeleteEntity();
        }

        foreach (var attr in affectedAttrs)
        {
            if (!attr.IsNull)
            {
                attr.AddTag<AttrDirty>();
            }
        }
    }

    #endregion

    #region 查询

    /// <summary>
    ///     在单位指定属性上查找同名 Buff 实例（ApplyBuff 查重用）。
    /// </summary>
    internal static Entity FindBuffOnAttr(Entity unit, string buffId, int attrTypeId)
    {
        if (!AttributeHelper.TryGetAttr(unit, attrTypeId, out var attrEntity))
            return default;

        foreach (var link in attrEntity.GetIncomingLinks<ModifyTarget>())
        {
            if (link.Entity.TryGetComponent<Buff>(out var buff) && buff.buffId == buffId)
                return link.Entity;
        }

        return default;
    }

    /// <summary>
    ///     查找单位身上的指定 Buff（同名多实例时返回首个）
    /// </summary>
    public static Entity FindBuffByIdOnUnit(Entity unit, string buffId)
    {
        // 遍历单位的所有属性，查找 Buff
        var attrs = AttributeHelper.GetAllAttrs(unit);

        foreach (var (typeId, attrEntity) in attrs)
        {
            var modifiers = attrEntity.GetIncomingLinks<ModifyTarget>();
            foreach (var link in modifiers)
            {
                var buffEntity = link.Entity;
                if (buffEntity.TryGetComponent<Buff>(out var buff) && buff.buffId == buffId)
                {
                    return buffEntity;
                }
            }
        }

        return default;
    }

    /// <summary>
    ///     检查单位是否有指定 Buff
    /// </summary>
    public static bool HasBuff(Entity unit, string buffId)
    {
        return !FindBuffByIdOnUnit(unit, buffId).IsNull;
    }

    /// <summary>
    ///     获取 Buff 剩余时间
    /// </summary>
    public static float GetBuffRemainingTime(Entity unit, string buffId)
    {
        var buff = FindBuffByIdOnUnit(unit, buffId);
        if (buff.IsNull) return 0;

        if (buff.TryGetComponent<Duration>(out var duration))
        {
            return duration.remaining < 0f ? -1f : duration.remaining;
        }
        return 0;
    }

    /// <summary>
    ///     获取 Buff 当前层数
    /// </summary>
    public static int GetBuffStacks(Entity unit, string buffId)
    {
        var buff = FindBuffByIdOnUnit(unit, buffId);
        if (buff.IsNull) return 0;

        if (buff.TryGetComponent<BuffStacks>(out var stacks))
        {
            return stacks.current;
        }
        return 1;  // 没有层数组件视为 1 层
    }

    #endregion

    #region 统一工厂方法

    /// <summary>
    ///     应用 Buff（统一入口）
    /// </summary>
    public static Entity ApplyBuff(EntityStore store, Entity unit, Entity source, BuffSpec spec, int chainDepth = 0)
    {
        GameContext.RequireSync();
        // 实例身份 = (buffId, 目标属性)：同名 buff 作用于不同属性时各自独立。
        var existing = FindBuffOnAttr(unit, spec.buffId, spec.attrTypeId);

        if (!existing.IsNull)
        {
            return HandleExistingBuff(store, unit, source, existing, spec, chainDepth);
        }

        return CreateBuffInternal(store, unit, source, spec, chainDepth);
    }

    /// <summary>广播 Buff 移除事件；优先使用调用方给出的单位，否则沿 ModifyTarget→AttrOwner 反查。</summary>
    internal static void EmitRemoved(Entity buffEntity, BuffRemoveReason reason, Entity unitHint = default, int chainDepth = -1)
    {
        if (buffEntity.IsNull)
            return;
        var store = buffEntity.Store;
        if (store == null || !buffEntity.TryGetComponent<Buff>(out var buff))
            return;
        if (chainDepth < 0)
            chainDepth = TriggerChainRules.DepthOf(buffEntity);

        var unit = unitHint;
        if (unit.IsNull
            && buffEntity.TryGetComponent<ModifyTarget>(out var modifyTarget)
            && !modifyTarget.target.IsNull
            && modifyTarget.target.TryGetComponent<AttrOwner>(out var attrOwner))
        {
            unit = attrOwner.owner;
        }

        GameplayEvents.Emit(store, new BuffRemovedEvent
        {
            unit = unit,
            buffId = buff.buffId,
            reason = reason
        }, unit, unit, chainDepth);
    }

    /// <summary>
    ///     给 buff 贡献的属性打脏（触发重算）。
    /// </summary>
    private static void DirtyAttr(Entity buffEntity)
    {
        if (buffEntity.TryGetComponent<ModifyTarget>(out var target) && !target.target.IsNull)
        {
            target.target.AddTag<AttrDirty>();
        }
    }

    /// <summary>
    /// 刷新写入前的贡献解析：控制属性在无敌/免疫期间计 0，避免刷新绕过施加时的吸收判定。
    /// 非 Attribute 型、或无法解析所属单位时原样返回。
    /// </summary>
    private static float ResolveContribution(Entity buff, float value)
    {
        if (value == 0f)
            return 0f;

        if (!buff.TryGetComponent<Buff>(out var buffData) || buffData.kind != BuffKind.Attribute)
            return value;

        if (!buff.TryGetComponent<ModifyTarget>(out var modifyTarget) || modifyTarget.target.IsNull)
            return value;

        var attrEntity = modifyTarget.target;
        if (!attrEntity.TryGetComponent<AttrOwner>(out var attrOwner) || attrOwner.owner.IsNull)
            return value;

        if (!attrEntity.TryGetComponent<AttrTypeId>(out var attrType))
            return value;

        return ControlHelper.ShouldAbsorbControl(attrOwner.owner, attrType.typeId) ? 0f : value;
    }

    /// <summary>
    ///     处理已存在的 Buff（统一刷新逻辑）
    ///     决策依据是新请求的 onDuplicate，而非旧 buff 上记录的 refreshBehavior。
    /// </summary>
    private static Entity HandleExistingBuff(
        EntityStore store, Entity unit, Entity source, Entity existing, BuffSpec spec, int chainDepth)
    {
        var effectiveDepth = Math.Max(chainDepth, TriggerChainRules.DepthOf(existing));
        if (spec.duration <= 0f)
        {
            // 永久 buff 没有时长可刷新：叠层类只叠层；Replace 删旧建新；其余返回既有。
            switch (spec.onDuplicate)
            {
                case BuffRefreshBehavior.AddStack:
                case BuffRefreshBehavior.RefreshAndStack:
                    if (RefreshCore(existing, spec, refresh: false, stack: true))
                        ApplyChainDepth(existing, effectiveDepth);
                    return existing;
                case BuffRefreshBehavior.RefreshDuration:
                    // 永久 buff 没有时长可刷新，只按新值更新贡献（值不同才写并打脏）。
                    if (RefreshCore(existing, spec, refresh: false, stack: false))
                        ApplyChainDepth(existing, effectiveDepth);
                    return existing;
                case BuffRefreshBehavior.Replace:
                    break;
                default:
                    return existing;
            }
        }

        switch (spec.onDuplicate)
        {
            case BuffRefreshBehavior.Independent:
                // 独立存在，不做任何处理
                return existing;

            case BuffRefreshBehavior.Replace:
                // 删旧建新：以新 spec 完整生效
                DirtyAttr(existing);
                EmitRemoved(existing, BuffRemoveReason.Replaced, unit, effectiveDepth);
                existing.DeleteEntity();
                return CreateBuffInternal(store, unit, source, spec, effectiveDepth);

            case BuffRefreshBehavior.ReplaceIfLonger:
                // 独占控制：仅当新 duration 更长时才替换（取最晚结束时间）
                if (existing.TryGetComponent<Duration>(out var oldDuration) &&
                    oldDuration.remaining >= 0f && spec.duration > oldDuration.remaining)
                {
                    DirtyAttr(existing);
                    EmitRemoved(existing, BuffRemoveReason.Replaced, unit, effectiveDepth);
                    existing.DeleteEntity();
                    return CreateBuffInternal(store, unit, source, spec, effectiveDepth);
                }
                // 旧 buff 剩余更长，保持旧的
                return existing;

            case BuffRefreshBehavior.RefreshDuration:
                // 刷新时长（用新 spec 的 duration，修正 P2）
                if (RefreshCore(existing, spec, refresh: true, stack: false))
                    ApplyChainDepth(existing, effectiveDepth);
                break;

            case BuffRefreshBehavior.AddStack:
                // 仅叠层
                if (RefreshCore(existing, spec, refresh: false, stack: true))
                    ApplyChainDepth(existing, effectiveDepth);
                break;

            case BuffRefreshBehavior.RefreshAndStack:
                // 刷新 + 叠层
                if (RefreshCore(existing, spec, refresh: true, stack: true))
                    ApplyChainDepth(existing, effectiveDepth);
                break;
        }

        return existing;
    }

    /// <summary>
    ///     刷新核心：按需刷新时长（Duration.remaining/total 一次写回）与叠层。
    ///     时长刷新用新 spec 的 duration（修正 P2）；值更新按当前层数重算并打脏（P3）。
    ///     叠层型（有 BuffStacks）buff 的属性值由层数决定，刷新时长不改变值。
    /// </summary>
    private static bool RefreshCore(Entity existing, BuffSpec spec, bool refresh, bool stack)
    {
        var valueChanged = false;
        var stateChanged = false;

        if (refresh)
        {
            (float remaining, float total)? before = existing.TryGetComponent<Duration>(out var oldDuration)
                ? (oldDuration.remaining, oldDuration.total)
                : null;
            RefreshBuffLifetime(existing, spec.duration);
            if (existing.TryGetComponent<Duration>(out var newDuration)
                && (!before.HasValue || before.Value.remaining != newDuration.remaining
                    || before.Value.total != newDuration.total))
                stateChanged = true;
        }

        var hasStacks = existing.TryGetComponent<BuffStacks>(out _);

        if (stack)
        {
            if (existing.TryGetComponent<BuffStacks>(out var stacks) && stacks.AddStack())
            {
                existing.AddComponent(stacks);
                valueChanged = true;
                stateChanged = true;
            }
        }
        else if (!hasStacks && existing.TryGetComponent<ModifyValue>(out var mod))
        {
            // 非叠层普通 buff：按新 spec 更新值（控制属性仍要遵守无敌/免疫吸收）。
            var nextValue = ResolveContribution(existing, spec.value);
            if (mod.value != nextValue)
            {
                mod.value = nextValue;
                existing.AddComponent(mod);
                valueChanged = true;
                stateChanged = true;
            }
        }
        // 叠层型（hasStacks）且非叠层刷新：值由层数决定，保持不变。

        // 叠层后值按总层数重算
        if (stack && valueChanged && existing.TryGetComponent<ModifyValue>(out var stackMod) &&
            existing.TryGetComponent<BuffStacks>(out var updatedStacks))
        {
            stackMod.value = ResolveContribution(existing, updatedStacks.TotalValue);
            existing.AddComponent(stackMod);
        }

        // 仅值变化需打脏重算（纯时长刷新不改变属性值，无需重算）
        if (valueChanged)
        {
            DirtyAttr(existing);
        }

        return stateChanged;
    }

    /// <summary>刷新 Buff 的剩余时长，保留累计存活时间并清除旧到期标记。</summary>
    internal static void RefreshBuffLifetime(Entity buff, float durationSeconds)
    {
        if (!buff.TryGetComponent<Duration>(out var duration))
            return;

        duration.remaining = durationSeconds;
        duration.total = durationSeconds;
        buff.AddComponent(duration);
        buff.RemoveTag<DurationExpired>();
        buff.RemoveTag<BuffExpired>();
    }

    /// <summary>
    ///     创建 Buff 实体的核心逻辑（不查重，供 ApplyBuff 与 Replace 重建使用）
    ///     按 BuffSpec.kind 定型：Attribute 挂 ModifyValue；Tick/PureTag 不挂（Tick 的 tick 由行为读 tickValue）。
    /// </summary>
    internal static Entity CreateBuffInternal(EntityStore store, Entity unit, Entity source, BuffSpec spec, int chainDepth = 0)
    {
        if (unit.IsNull || !ReferenceEquals(store, unit.Store)
            || (!source.IsNull && !ReferenceEquals(store, source.Store)))
            throw new ArgumentException("Buff、目标与来源必须属于同一 Store");

        // 获取对应的属性 Entity（普通 buff 贡献到该属性；DoT 以该属性作载体供反查/净化）。
        // 单位模板未声明该属性时自动创建 base=0 的属性实体，避免 buff 静默挂不上。
        var attrEntity = AttributeHelper.GetOrCreateContributionAttr(unit, spec.attrTypeId);
        if (attrEntity.IsNull) return default;

        // 生成唯一实例 ID
        var instanceId = System.Threading.Interlocked.Increment(ref _nextBuffId);

        // 创建新 Buff 实体（先挂公共组件，ModifyValue 按 kind 后补）
        var buff = store.CreateEntity(
            new Buff
            {
                buffId = spec.buffId,
                buffInstanceId = instanceId,
                kind = spec.kind,
                tags = spec.tags,
                caster = ResolveCaster(source),
                tickInterval = spec.tickInterval,
                tickActionId = spec.tickActionId,
                lastTick = 0f,
                tickValue = spec.tickValue
            },
            new ModifyTarget(attrEntity),
            new ModifySource(source),
            Duration.Create(spec.duration),
            new BuffBehavior
            {
                icon = spec.icon
            }
        );

        // 控制属性在无敌/免疫期间施加时被吸收（贡献计 0），避免无敌结束后延迟爆发。
        // 未命中吸收时与既有行为完全一致（含 DoT：其 value 不参与 ModifyValue）。
        var contribution = spec.kind == BuffKind.Attribute && ControlHelper.ShouldAbsorbControl(unit, spec.attrTypeId)
            ? 0f
            : spec.value;

        // DoT 型不挂 ModifyValue（避免伤害值污染属性计算）；普通型挂 ModifyValue
        if (spec.kind == BuffKind.Attribute)
        {
            buff.AddComponent(new ModifyValue
            {
                modifyType = spec.modifyType,
                value = contribution,
                priority = 0
            });
        }

        // 如果是堆叠型 buff，添加 BuffStacks
        if (spec.maxStacks > 1)
        {
            buff.AddComponent(BuffStacks.Create(spec.maxStacks, contribution));
        }

        attrEntity.AddTag<AttrDirty>();
        ApplyChainDepth(buff, chainDepth);

        return buff;
    }

    /// <summary>把触发链深写入 Buff 实体；仅保留较大的链深，供后续自然到期/光环移除等事件继承。</summary>
    internal static void ApplyChainDepth(Entity buff, int chainDepth)
    {
        if (buff.IsNull || chainDepth <= 0)
            return;
        if (buff.TryGetComponent<TriggerChain>(out var chain))
        {
            if (chain.depth < chainDepth)
            {
                chain.depth = chainDepth;
                buff.AddComponent(chain);
            }
            return;
        }
        buff.AddComponent(new TriggerChain { depth = chainDepth });
    }

    /// <summary>
    ///     解析施法者单位：source 本身是单位则返回；否则沿其领域链路解析（如地面区域 caster）。
    ///     无单位来源（如纯区域/光环产生）时返回 default。
    /// </summary>
    private static Entity ResolveCaster(Entity source)
    {
        if (source.IsNull) return default;

        // source 直接是单位（挂有属性关系）→ 返回本身
        if (source.HasComponent<UnitLifeState>() || source.HasComponent<UnitBase>()) return source;

        // 地面区域实体 → 取 caster
        if (source.TryGetComponent<GroundAreaSource>(out var areaSource))
        {
            return areaSource.caster;
        }

        // 可在此扩展其他产生者链（光环 owner 等）
        return default;
    }

    #endregion

    #region 便捷方法

    /// <summary>
    ///     眩晕目标
    /// </summary>
    public static Entity Stun(EntityStore store, Entity unit, Entity source, float duration, string? icon = null)
    {
        return ApplyBuff(store, unit, source, new BuffSpec(
            buffId: "control:stun",
            icon: icon,
            attrTypeId: AttributeHelper.Stun,
            modifyType: ModifyType.Flat,
            value: 1f,
            duration: duration,
            maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.ReplaceIfLonger,
            tickInterval: 0f,
            tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Stun
        ));
    }

    /// <summary>
    ///     定身目标
    /// </summary>
    public static Entity Root(EntityStore store, Entity unit, Entity source, float duration, string? icon = null)
    {
        return ApplyBuff(store, unit, source, new BuffSpec(
            buffId: "control:root",
            icon: icon,
            attrTypeId: AttributeHelper.Root,
            modifyType: ModifyType.Flat,
            value: 1f,
            duration: duration,
            maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.ReplaceIfLonger,
            tickInterval: 0f,
            tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Root
        ));
    }

    /// <summary>
    ///     沉默目标
    /// </summary>
    public static Entity Silence(EntityStore store, Entity unit, Entity source, float duration, string? icon = null)
    {
        return ApplyBuff(store, unit, source, new BuffSpec(
            buffId: "control:silence",
            icon: icon,
            attrTypeId: AttributeHelper.Silence,
            modifyType: ModifyType.Flat,
            value: 1f,
            duration: duration,
            maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.ReplaceIfLonger,
            tickInterval: 0f,
            tickActionId: null,
            tags: BuffTag.Debuff | BuffTag.Control | BuffTag.Silence
        ));
    }

    /// <summary>
    ///     应用持续伤害 Buff（DoT）
    ///     以 Health 属性作载体挂 ModifyTarget（供净化/反查），不挂 ModifyValue（不污染属性），
    ///     每 tick 由 DealDamage 行为读 Buff.tickValue 发 DamageRequest。
    /// </summary>
    public static Entity ApplyDoT(
        EntityStore store,
        Entity unit,
        Entity source,
        string buffId,
        float damagePerTick,
        float tickInterval,
        float duration,
        string? icon = null,
        int carrierAttrTypeId = 0)
    {
        return ApplyBuff(store, unit, source, new BuffSpec(
            buffId: buffId,
            icon: icon,
            attrTypeId: carrierAttrTypeId > 0 ? carrierAttrTypeId : AttributeHelper.Health,
            modifyType: ModifyType.Flat,
            value: 0f, // 不参与属性贡献
            duration: duration,
            maxStacks: 1,
            onDuplicate: BuffRefreshBehavior.RefreshDuration,
            tickInterval: tickInterval,
            tickActionId: "DealDamage",
            tags: BuffTag.Debuff | BuffTag.DoT,
            tickValue: damagePerTick,
            kind: BuffKind.Tick
        ));
    }

    /// <summary>
    ///     净化目标身上所有 Debuff（位运算按 BuffTag.Debuff 判定）
    /// </summary>
    public static void PurgeDebuffs(EntityStore store, Entity unit, int chainDepth = -1)
    {
        GameContext.RequireSync();
        var toDelete = new List<Entity>();

        // 收集要删的 buff（含 DoT：其 ModifyTarget 载体也在此遍历中）
        var attrs = AttributeHelper.GetAllAttrs(unit);
        foreach (var (typeId, attrEntity) in attrs)
        {
            var modifiers = attrEntity.GetIncomingLinks<ModifyTarget>();
            foreach (var link in modifiers)
            {
                if (link.Entity.TryGetComponent<Buff>(out var buff) &&
                    (buff.tags & BuffTag.Debuff) != 0)
                {
                    toDelete.Add(link.Entity);
                }
            }
        }

        // 删 buff 本身
        foreach (var buff in toDelete)
        {
            EmitRemoved(buff, BuffRemoveReason.Purged, unit, chainDepth);
            buff.DeleteEntity();
        }

        // 触发属性重算
        foreach (var (typeId, attrEntity) in attrs)
        {
            if (!attrEntity.IsNull)
            {
                attrEntity.AddTag<AttrDirty>();
            }
        }
    }

    #endregion
}
