extern alias War3FrameRuntime;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;
using Friflo.Engine.ECS;
using Friflo.Engine.ECS.Systems;
using War3Frame.Scripts.Process;
using War3Frame;

namespace War3Frame;

/// <summary>
/// War3 测试客户端入口，负责初始化框架并驱动统一 ECS 时钟。
/// </summary>
public static partial class Bootstrap
{
    public const float TickInterval = 0.01f;

    /// <summary>
    /// Native AOT 导出入口。
    /// </summary>
    [UnmanagedCallersOnly(EntryPoint = "main")]
    public static int AotMain()
    {
        Main(true);
        return 0;
    }

    /// <summary>
    /// C++/CLI bridge 调用的托管入口。
    /// </summary>
    public static int BridgeMain()
    {
        Main(false);
        return 0;
    }

    /// <summary>
    /// 初始化框架与 Item companion ability 客户端验证场景。
    /// </summary>
    public static void Main(bool isAot)
    {
        War3.EnableConsole();
        // 按进程分离临时日志，避免多个客户端互相占用文件。
        var logPath = Path.Combine(Path.GetTempPath(), $"war3frame-client-{Environment.ProcessId}.log");
        var logFile = new StreamWriter(logPath, append: false, Encoding.UTF8) { AutoFlush = true };
        Console.SetOut(new TeeWriter(Console.Out, logFile));
        Console.SetError(new TeeWriter(Console.Error, logFile));
        Console.WriteLine($"War3Frame client log: {logPath}");

        Console.WriteLine($"War3 test client started. isAot: {isAot}");

        // 消费者程序集的组件类型必须在 ECSInit 的 schema 初始化之前注册（AOT 路径）。
        global::War3Frame.Generated.ProjectSchemaRegistration.Register();
        Game.ECSInit();
        global::War3Frame.Generated.ProjectTemplateRegistration.Initialize();

        ItemCompanionAbilityValidationScenario.Initialize(JassApi.Player(0));
        ControlStateValidationScenario.Initialize(JassApi.Player(0));
        AttributeLifecycleValidationScenario.Initialize(JassApi.Player(0));
        QueryStructuralSafetyScenario.Initialize(JassApi.Player(0));
        UnitLifecycleValidationScenario.Initialize(JassApi.Player(0));
        TriggerCooldownValidationScenario.Initialize(JassApi.Player(0));
        CostValidationScenario.Initialize(JassApi.Player(0));
        DamagePipelineValidationScenario.Initialize(JassApi.Player(0));
        CastValidationScenario.Initialize(JassApi.Player(0));
        SkillPointUpgradeScenario.Initialize(JassApi.Player(0));
        MultiplayerProbeScenario.Register(JassApi.Player(0));

        // 场景更新挂到框架每 tick 扩展点；主计时器由 War3Init 统一启动，入口不再自建计时器。
        Game.Tick += _ => ItemCompanionAbilityValidationScenario.Update();
        // 原生就绪前登记一个同步前缀，验证 War3Init 后能补注册。
        UISyncBridge.Consume("wft", _ => { });

        Game.War3Init();
        Console.WriteLine($"UI sync activate: {UISyncBridge.IsPrefixRegistered("wft")}");
        MultiplayerProbeScenario.AttachRoot();
        GameplayVerticalSliceScenario.Register();

        var func = War3.GetNativeFunction("CreateTimer");
        var p0 = JassApi.Player(0);
        Console.WriteLine($"玩家 = {p0.Handle}");
        Console.WriteLine($"hfoo = {JassApi.C2I("hfoo")}");

        var p1 = JassApi.Player(1);
        var unit = JassApi.CreateUnit(p0, JassApi.C2I("hfoo"), 0, 0, 270);
        var unit1 = JassApi.CreateUnit(p1, JassApi.C2I("hfoo"), 0, 0, 270);

        Console.WriteLine($"创建单位 = {unit.Handle}");
        // 客户端验证点（fix-handle-ref-fastcall）：登记/注销句柄后引用计数应为 N -> N+1 -> N。
        var refBefore = War3.GetHandleReference(unit.Handle);
        HandleHelper.HandleAdd(unit);
        var refAdded = War3.GetHandleReference(unit.Handle);
        HandleHelper.HandleRemove(unit);
        Console.WriteLine($"handle ref: {refBefore} -> {refAdded} -> {War3.GetHandleReference(unit.Handle)}");
        RegisterPlayerChart();
        RedisterPlayerUnitAttack();

        void RegisterPlayerChart()
        {
            Console.WriteLine(" 注册玩家对话");
            var trigger = JassApi.CreateTrigger();
            HandleHelper.HandleAdd(trigger);
            var condition = JassApi.Condition(() =>
            {
                var message = JassApi.GetEventPlayerChatString();
                JassApi.DisplayTimedTextToPlayer(p0, 0, 0, 180, "玩家消息:" + message);
                Console.WriteLine("玩家消息:" + message);
            });
            JassApi.TriggerAddCondition(trigger, condition);
            JassApi.TriggerRegisterPlayerChatEvent(trigger, p0, "", false);
        }

        void RedisterPlayerUnitAttack()
        {
            Console.WriteLine(" 注册单位攻击");
            var trigger = JassApi.CreateTrigger();
            HandleHelper.HandleAdd(trigger);
            var condition = JassApi.Condition(() =>
            {
                var attacker = JassApi.GetAttacker();
                var target = JassApi.GetTriggerUnit();
                JassApi.DisplayTimedTextToPlayer(p0, 0, 0, 180, "触发攻击事件:");
                Console.WriteLine("触发攻击事件:");
            });
            JassApi.TriggerAddCondition(trigger, condition);
            JassApi.TriggerRegisterPlayerUnitEvent(trigger, p0, Blizzard.EVENT_PLAYER_UNIT_ATTACKED, null);
        }
    }

    public struct Velocity : IComponent
    {
        public Vector3 value;
        public JUnit unit;
    }

    // 使用原生 QuerySystem，频率由 TimedSystemRoot 控制
    private class MoveSystem : QuerySystem<Position>
    {
        protected override void OnUpdate()
        {
            Query.ForEachEntity((ref position, entity) =>
            {
                var unit = entity.GetComponent<Velocity>().unit;
                var ux = JassApi.GetUnitX(unit);
                var uy = JassApi.GetUnitY(unit);
                position.value = new Vector3(ux, uy, 0);
                Console.WriteLine($"更新单位位置: x: {ux}, y: {uy}");
            });
        }
    }
}

/// <summary>同时写入控制台与日志文件，保证客户端输出可被自动化读取。</summary>
internal sealed class TeeWriter : TextWriter
{
    private readonly TextWriter _console;
    private readonly TextWriter _file;

    public TeeWriter(TextWriter console, TextWriter file)
    {
        _console = console;
        _file = file;
    }

    public override Encoding Encoding => _console.Encoding;

    public override void Write(char value)
    {
        _console.Write(value);
        _file.Write(value);
    }

    public override void Write(string? value)
    {
        _console.Write(value);
        _file.Write(value);
    }

    public override void WriteLine(string? value)
    {
        _console.WriteLine(value);
        _file.WriteLine(value);
    }

    public override void WriteLine()
    {
        _console.WriteLine();
        _file.WriteLine();
    }

    public override void Flush()
    {
        _console.Flush();
        _file.Flush();
    }
}
