using Friflo.Engine.ECS;

namespace War3Frame;

// ============================================================================
// 战斗相关属性 ID 注册
// 这些属性会作为独立的 Attribute Entity 存在，支持修改器叠加
// ============================================================================

public static partial class AttributeHelper
{
    // 攻击属性
    public static readonly int AttackDamage = Register("AttackDamage");         // 攻击力
    public static readonly int AttackSpeed = Register("AttackSpeed");           // 攻击速度
    public static readonly int AttackRange = Register("AttackRange");           // 攻击范围
    public static readonly int AttackRangeMin = Register("AttackRangeMin");     // 最小攻击范围
    public static readonly int AttackRangeAcquire = Register("AttackRangeAcquire"); // 主动攻击范围
    public static readonly int AttackInterval = Register("AttackInterval");     // 攻击间隔

    // 防御属性
    public static readonly int Armor = Register("Armor");                       // 护甲
    public static readonly int MagicResist = Register("MagicResist");          // 魔法抗性

    // 暴击属性
    public static readonly int CritChance = Register("CritChance");             // 暴击率
    public static readonly int CritMultiplier = Register("CritMultiplier");     // 暴击倍率

    // 视野属性
    public static readonly int SightRange = Register("SightRange");             // 日间视野
    public static readonly int NightSightRange = Register("NightSightRange");   // 夜间视野
    /// <summary>昼夜视野加成（像素，可正可负）；Native 层按中点远离零四舍五入（±0.5→±1）并限制 ±16665 后映射 AIsi 梯度能力。</summary>
    public static readonly int SightBonus = Register("SightBonus");
    /// <summary>显隐/反隐侦测半径；&lt; 50 视为无侦测（0），&gt;= 50 四舍五入到 100 档并封顶 2000。</summary>
    public static readonly int DetectRange = Register("DetectRange");

    // 原生能力投影状态属性（不在 ControlAttrs 表中）
    /// <summary>隐身状态（&gt; 0 生效）。</summary>
    public static readonly int Invisible = Register("Invisible");
    /// <summary>冻结/时间停止表现（&gt; 0 生效，投影模型时间缩放 0 与可选着色）。</summary>
    public static readonly int Freeze = Register("Freeze");

    // 移动属性
    public static readonly int MoveSpeed = Register("MoveSpeed");               // 移动速度
}
