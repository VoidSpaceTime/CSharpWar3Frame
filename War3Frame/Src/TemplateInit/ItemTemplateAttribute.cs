using Friflo.Engine.ECS;

namespace War3Frame.TemplateInit;

public interface IItemTemplate
{
    public void Configure(Entity entity);
}

/// <summary>
/// 标记一个类为物品模板
/// Source Generator 会自动发现并注册这些类
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class ItemTemplateAttribute : Attribute
{
    public string Name { get; }
    public ItemTemplateAttribute(string name) => Name = name;
}

/// <summary>
/// 物品模板注册表和工厂
/// </summary>
public static partial class ItemTemplate
{
    private static readonly SortedDictionary<string, IItemTemplate> _templates = new(StringComparer.Ordinal);
    private static bool _initialized = false;

    /// <summary>
    /// 初始化物品模板系统（在游戏启动时调用）
    /// </summary>
    public static void Initialize()
    {
        if (_initialized) return;
        RegisterGenerated();
        _initialized = true;
    }

    /// <summary>
    /// 手动注册物品模板
    /// </summary>
    public static void Register(string name, IItemTemplate template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(template);
        if (_templates.ContainsKey(name))
            throw new InvalidOperationException($"Item template '{name}' 已注册，禁止覆盖");
        _templates.Add(name, template);
    }

    /// <summary>
    /// 获取物品模板
    /// </summary>
    public static IItemTemplate? Get(string templateName)
    {
        return _templates.GetValueOrDefault(templateName);
    }

    /// <summary>
    /// 将模板应用到物品 Entity 上
    /// </summary>
    public static void Apply(string templateName, Entity item)
    {
        if (!_templates.TryGetValue(templateName, out var template))
            throw new ArgumentException($"物品模板 '{templateName}' 未找到");
        template.Configure(item);
    }

    /// <summary>
    /// 检查模板是否存在
    /// </summary>
    public static bool HasTemplate(string name) => _templates.ContainsKey(name);

    /// <summary>
    /// 获取所有已注册的模板名称
    /// </summary>
    public static IEnumerable<string> GetAllTemplateNames() => _templates.Keys;

    /// <summary>
    /// Source Generator 自动生成的注册方法
    /// </summary>
    static partial void RegisterGenerated();
}
