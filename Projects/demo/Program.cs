using System.Runtime.InteropServices;
using Friflo.Engine.ECS;

namespace War3Frame;

/// <summary>demo 与新建项目共用的 AOT/JIT 启动入口。</summary>
public static class Bootstrap
{
    [UnmanagedCallersOnly(EntryPoint = "main")]
    public static int AotMain() => Main(true);

    // BridgeToJIT 固定调用此签名；程序集名称由 demo.csproj 固定为 project。
    public static int BridgeMain() => Main(false);

    private static int Main(bool isAot)
    {
        War3.EnableConsole();
        // 消费者程序集的组件类型必须在 ECSInit 的 schema 初始化之前注册（AOT 路径）。
        global::War3Frame.Generated.ProjectSchemaRegistration.Register();
        Game.ECSInit();
        global::War3Frame.Generated.ProjectTemplateRegistration.Initialize();
        // 启动玩家、预置单位、事件桥、同步与 UI 输入，并由框架主计时器驱动 Root.Update。
        Game.War3Init();
        Console.WriteLine($"War3 demo started. isAot: {isAot}");
        return 0;
    }
}
