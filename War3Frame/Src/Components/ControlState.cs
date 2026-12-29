using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>
/// 控制效果类型。每种控制对应一个控制属性（AttributeHelper.Stun 等）与一个免疫属性。
/// </summary>
public enum ControlType
{
    /// <summary>眩晕：暂停（由 Pause 合成驱动原生）+ 标记 + 表现（业务监听事件播放特效）</summary>
    Stun,

    /// <summary>沉默：禁止施法</summary>
    Silence,

    /// <summary>缴械：禁止攻击</summary>
    NoAttack,

    /// <summary>定身：禁止移动</summary>
    Root,

    /// <summary>击飞/击退：暂停（由 Pause 合成驱动原生）+ 标记；位移由弹道/位移系统自理</summary>
    CrackFly,

    /// <summary>显示单位</summary>
    Hide,

    /// <summary>
    /// 无碰撞
    /// </summary>
    NoPath,

    /// <summary>
    /// 蝗虫
    /// </summary>
    Locust,

    /// <summary>
    /// 无敌
    /// </summary>
    Invulnerable,
    /// <summary>
    /// 隐身
    /// </summary>
    Invisible,
    /// <summary>暂停：最底层硬控制，由 Stun / CrackFly / 纯 Pause 属性合成驱动</summary>
    Pause,
    /// <summary>
    /// 巫术
    /// </summary>
    Sorcery
}

/// <summary>
/// 控制状态快照（挂单位实体）。
/// 位域记录各控制类型当前是否生效（0/1），供跳变检测对比上一帧状态。
/// </summary>
public struct ControlStateSnapshot : IComponent
{
    /// <summary>
    /// 位 0..11 依次对应 ControlType 各类型是否生效。
    /// 位宽必须覆盖全部 12 个成员：byte 时 (byte)(1&lt;&lt;10) 会截断为 0，Pause/Invisible/Sorcery 位恒失效。
    /// 其中 Pause 为合成位（Stun/CrackFly/纯 Pause 合成结果），不是独立控制属性。
    /// </summary>
    public ushort bits;

    /// <summary>获取某控制类型当前是否生效。</summary>
    public bool IsActive(ControlType controlType)
    {
        return (bits & BitOf(controlType)) != 0;
    }

    /// <summary>设置某控制类型生效状态。</summary>
    public void SetActive(ControlType controlType, bool active)
    {
        var bit = BitOf(controlType);
        if (active)
            bits |= bit;
        else
            bits = (ushort)(bits & ~bit);
    }

    /// <summary>
    /// 控制类型对应的位掩码。位序权威：位下标 = ControlType 枚举序号。
    /// 快照读写与外部按位比对（如释放路径）共用同一实现，避免多处重复定义。
    /// </summary>
    public static ushort BitOf(ControlType controlType)
    {
        return (ushort)(1 << (int)controlType);
    }
}

/// <summary>
/// 控制状态跳变事件（独立事件实体，只读事实）。
/// 控制属性有效值（经免疫压制）从 0 变正或正变 0 时产生，供业务系统监听。
/// Stun / CrackFly 仍广播本事件（特效、位移由业务层响应），但其原生暂停动作由 Pause 合成承担；
/// Pause 为合成位，不广播本事件。
/// </summary>
public struct ControlStateChangedEvent : IComponent
{
    /// <summary>发生跳变的单位</summary>
    public Entity unit;

    /// <summary>控制类型</summary>
    public ControlType controlType;

    /// <summary>true=进入控制（0→正），false=解除控制（正→0）</summary>
    public bool entered;
}

/// <summary>单位当前控制附着特效引用（由控制表现配置创建，退出/销毁时施加 EffectDestroyRequest）。</summary>
public struct ControlVisualAttachment : IComponent
{
    /// <summary>附着特效实体；空表示当前无控制视觉。</summary>
    public Entity effect;
}

/// <summary>
/// 控制状态原生副作用请求（一次性意图，Native 系统消费后删除）。
/// entered=true 时开启对应原生能力（如 PauseUnit），false 时恢复。
/// </summary>
public struct ControlStateNativeRequest : IComponent
{
    /// <summary>目标单位</summary>
    public Entity unit;

    /// <summary>控制类型</summary>
    public ControlType controlType;

    /// <summary>true=进入控制，false=解除控制</summary>
    public bool entered;
}