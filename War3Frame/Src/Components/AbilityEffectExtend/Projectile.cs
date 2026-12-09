using System.Numerics;
using Friflo.Engine.ECS;

namespace War3Frame.Components.AbilityEffectExtend;

public enum TrajectoryType
{
    Linear,           // 直线
    Tracking,         // 追踪目标
    Bezier,          // 贝塞尔曲线
    Parabolic,       // 抛物线
    Sinusoidal,      // 蛇形
    Spiral           // 螺旋
}

public struct ProjectileModel : IComponent
{
    public string name;
    public float animateScale;
    public float scale;
}

/// <summary>弹道视觉实体归属：标记视觉实体属于哪一枚弹道，避免模板级视觉被多枚弹道共享。</summary>
public struct ProjectileVisualOwner : IComponent
{
    /// <summary>拥有该视觉实体的弹道效果实体。</summary>
    public Entity projectile;
}