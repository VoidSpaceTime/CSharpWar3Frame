using System.Runtime.CompilerServices;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;

namespace War3Frame;

public static partial class Game
{
    private static EntityStore? _store;
    private static TimedSystemRoot? _root;

    /// <summary>全局 Store。首次访问时创建；AOT 下 ECSInit 会先完成 schema 注册再触发首次访问。</summary>
    public static EntityStore Store
    {
        get
        {
            GameContext.RequireSync();
            return _store ??= new EntityStore();
        }
    }
    public static TimedSystemRoot Root
    {
        get
        {
            GameContext.RequireSync();
            return _root!;
        }
        private set => _root = value;
    }
    public static float DefaultCorpseDuration { get; set; } = 3f;

    static partial void RegisterGeneratedSystems();

    /// <summary>由生成器实现：AOT 下注册框架内全部 ECS 类型并创建 schema，JIT 下为空实现。</summary>
    static partial void RegisterGeneratedSchema();

    /// <summary>schema 全局只能创建一次，重复创建会抛 <c>EntitySchema already created</c>。</summary>
    private static bool _schemaCreated;

    public static void ECSInit()
    {
        // 编译期护栏：生成器未产出时这些类型不存在，构建直接失败而不是静默空注册。
        _ = typeof(GeneratedSystemRegistrationMarker);
        _ = typeof(GeneratedSchemaRegistrationMarker);
        // NativeAOT 无法靠反射解析组件类型索引；必须在任何 QuerySystem<T> 构造前完成注册与 schema 初始化。
        if (!RuntimeFeature.IsDynamicCodeSupported && !_schemaCreated)
        {
            _schemaCreated = true;
            RegisterGeneratedSchema();
        }

        // 首次访问 Store 触发创建；AOT 下此时 schema 已就绪。
        var store = Store;
        Root = new TimedSystemRoot(store);
        RegisterGeneratedSystems();
    }
}
