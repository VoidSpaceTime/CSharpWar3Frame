namespace War3Frame.Systems;

public enum SystemKind
{
    Interval,
    Immediate
}

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class SystemRegisterAttribute(SystemKind systemKind, int order = 1) : Attribute
{
    public SystemKind SystemKind { get; } = systemKind;
    public int Order { get; } = order;
}

/// <summary>事件监听系统标记：仅用于生成器编译期契约诊断，不改变运行时调度。</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class EventListenerSystemAttribute : Attribute
{
}