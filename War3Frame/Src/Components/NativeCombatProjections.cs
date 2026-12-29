using System;
using Friflo.Engine.ECS;
using War3Frame.Components;
using War3Frame.Library.Api;
using War3Frame.Src.Components;

namespace War3Frame.Components;

/// <summary>闪电链原生连线视觉请求/状态：由 ECS 逻辑生成，Native 系统创建、维护并在到期时销毁句柄。</summary>
public struct LightningVisualRequest : IComponent
{
    public Entity from;
    public Entity to;
    public float fromX;
    public float fromY;
    public float fromZ;
    public float toX;
    public float toY;
    public float toZ;
    public string codeName;
    public float duration;
    public float red;
    public float green;
    public float blue;
    public float alpha;
    /// <summary>已创建的原生闪电句柄（由 LightningNativeSystem 写入）。</summary>
    public JLightning bolt;
    public bool created;
    public bool released;
    public int destroyAttempts;
    public float destroyCooldown;
    public float remaining;
}

/// <summary>变形模型覆盖状态（ECS 真相）；Native 层据此切换与恢复模型。</summary>
public struct UnitFormState : IComponent
{
    public string model;
    public string restoreModel;
    public Entity source;
    public int priority;
    /// <summary>来源施加时是否关联了来源实体；关联来源删除后触发自动恢复。</summary>
    public bool tiedToSource;
}

/// <summary>变形模型未完成升级/恢复目标的未清理状态；模型恢复后由 Native 系统移除。</summary>
public struct UnitFormNativeState : IComponent
{
    public string restoreModel;
    public string lastAppliedModel;
    public bool applied;
}

/// <summary>Buff 自动创建且尚无基础移速的 MoveSpeed 属性标记；Native 投影首次同步时用默认移速初始化。</summary>
public struct AutoCreatedMoveSpeedAttrTag : ITag;

/// <summary>仅允许附着到有效原生单位的特效标记；无 UnitNative/零句柄时不回退为原点特效。</summary>
public struct RequireUnitAttachmentTag : ITag;

/// <summary>冻结时的可选单位顶点色（与 AttributeHelper.Freeze 配合；解除时恢复默认白色）。</summary>
public struct UnitFreezeTint : IComponent
{
    public int red;
    public int green;
    public int blue;
    public int alpha;
}

/// <summary>单位能力型原生投影的 compare-sync 状态（隐身/无敌/显隐半径/视野加成/冻结）。</summary>
public struct UnitNativeAbilityProjectionState : IComponent
{
    /// <summary>状态绑定的原生句柄；句柄变化时整份状态作废并按未应用重新对账。</summary>
    public IntPtr unitHandle;
    public bool invisibleApplied;
    public bool invulnerableApplied;
    /// <summary>Avul 是否由本投影添加；仅由投影添加的无敌在解除时移除，单位模板自带的不动。</summary>
    public bool invulnerableAddedByProjection;
    public int detectRange;
    /// <summary>已确认应用的视野梯度能力位图：位 0..19 = W3A*（正加成），位 20..39 = W3B*（负加成）。</summary>
    public ulong sightMask;
    public bool freezeApplied;
    public bool freezeTinted;
}

/// <summary>闪电链 ECS 效果 payload：跳数、衰减与连线样式由链式结算系统消费。</summary>
public struct ChainLightningEffectData : IComponent
{
    public EffectValueSpec damageValue;
    public float fallbackDamage;
    public DamageType damageType;
    public DamageSrc damageSrc;
    public int maxJumps;
    public float decay;
    public EffectValueSpec radiusValue;
    public float fallbackRadius;
    public string lightningCode;
    public float lightningDuration;
    public float red;
    public float green;
    public float blue;
    public float alpha;
    /// <summary>是否显式配置颜色；false 时使用默认白色，避免旧直接构造数据变成透明。</summary>
    public bool hasColor;
}
