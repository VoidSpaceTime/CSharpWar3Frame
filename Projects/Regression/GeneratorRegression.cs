using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using War3Frame.Generator;
using War3Frame.TemplateInit;
using War3FrameBuild.Execution;

namespace War3Frame.Regression;

internal static class GeneratorRegression
{
    internal static void Register(List<RegressionCase> tests)
    {
        tests.Add(new("generator", "consumer-types-literals-idempotence", Consumer));
        tests.Add(new("generator", "record-templates-register", RecordTemplates));
        tests.Add(new("generator", "record-declaration-diagnostics", RecordDiagnostics));
        tests.Add(new("generator", "record-system-bases", RecordSystemBases));
        tests.Add(new("generator", "required-member-templates", RequiredMemberTemplates));
        tests.Add(new("generator", "empty-consumer", Empty));
        tests.Add(new("generator", "source-diagnostics", Diagnostics));
        tests.Add(new("generator", "real-project-templates", RealTemplates));
        tests.Add(new("generator", "framework-global-system-order", FrameworkSystems));
        tests.Add(new("generator", "immediate-system-rejects-timed-interface", ImmediateTimerContract));
        tests.Add(new("generator", "event-listener-system-contract", EventListenerContract));
        tests.Add(new("generator", "aot-schema-registration", AotSchema));
        tests.Add(new("generator", "schema-rejects-generic-and-file-local-containers", InvalidSchemaContainers));
        tests.Add(new("generator", "analyzer-does-not-inherit-payload-platform", AnalyzerPlatform));
    }

    private static (Compilation Compilation, GeneratorDriverRunResult Result) Generate(params string[] sources)
    {
        var compilation = CompilationTest.Create(sources);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new UnitTemplateGenerator().AsSourceGenerator(), new SystemGenerator().AsSourceGenerator(),
             new SchemaRegistrationGenerator().AsSourceGenerator()],
            parseOptions: CompilationTest.ParseOptions);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        return (output, driver.GetRunResult());
    }

    private static System.Reflection.Assembly Initialize(Compilation compilation)
    {
        var assembly = CompilationTest.Emit(compilation);
        var initialize = assembly.GetType("War3Frame.Generated.ProjectTemplateRegistration")!
            .GetMethod("Initialize", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        initialize.Invoke(null, null);
        initialize.Invoke(null, null);
        return assembly;
    }

    private static void Consumer()
    {
        const string source = """
            using Friflo.Engine.ECS;
            using War3Frame.TemplateInit;
            [UnitTemplate("regression:quote\"slash\\newline\n")]
            public class GlobalTemplate : IUnitTemplate { public void Configure(Entity entity) {} }
            namespace One {
                public class Outer { [ItemTemplate("regression:nested")] public class Same : IItemTemplate { public void Configure(Entity entity) {} } }
            }
            namespace Two {
                [AbilityTemplate("regression:ability")]
                public class Same : IAbilityTemplate {
                    public static int Constructed;
                    public Same() { Constructed++; }
                    public void Configure(Entity entity, int level) {}
                }
            }
            """;
        var (output, result) = Generate(source);
        Check.That(!result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error), "valid consumer diagnostics");
        var assembly = Initialize(output);
        Check.That(UnitTemplate.HasTemplate("regression:quote\"slash\\newline\n") && ItemTemplate.HasTemplate("regression:nested")
            && AbilityTemplate.HasTemplate("regression:ability"), "three template registries receive exact names");
        Check.That((int)assembly.GetType("Two.Same")!.GetField("Constructed")!.GetValue(null)! == 1, "initialize is idempotent");
        var (_, repeated) = Generate(source);
        Check.That(result.GeneratedTrees.Select(t => t.ToString()).SequenceEqual(repeated.GeneratedTrees.Select(t => t.ToString())), "deterministic output");
    }

    private static void Empty() => Initialize(Generate("public class Empty {}").Compilation);

    /// <summary>记录类与普通类共用三个模板注册表，保持排序和幂等。</summary>
    private static void RecordTemplates()
    {
        const string source = """
            using Friflo.Engine.ECS;
            using War3Frame.TemplateInit;

            [UnitTemplate("regression:record-z-class")]
            public sealed class PlainUnit : IUnitTemplate { public void Configure(Entity entity) {} }

            [UnitTemplate("regression:record-a-unit")]
            public sealed partial record UnitRecord {
                public static int Constructed;
                public UnitRecord() { Constructed++; }
            }
            public sealed partial record UnitRecord : IUnitTemplate { public void Configure(Entity entity) {} }

            [AbilityTemplate("regression:record-ability")]
            public sealed record class AbilityRecord : IAbilityTemplate { public void Configure(Entity entity, int level) {} }

            namespace Example {
                public class Outer {
                    [ItemTemplate("regression:record-item")]
                    public sealed record ItemRecord : IItemTemplate { public void Configure(Entity entity) {} }
                }
            }
            """;
        var (output, result) = Generate(source);
        Check.That(!result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error), "valid record templates have no errors");
        var assembly = Initialize(output);
        Check.That(UnitTemplate.HasTemplate("regression:record-a-unit")
            && UnitTemplate.HasTemplate("regression:record-z-class")
            && AbilityTemplate.HasTemplate("regression:record-ability")
            && ItemTemplate.HasTemplate("regression:record-item"), "registrar registers all record templates alongside class templates");
        Check.That((int)assembly.GetType("UnitRecord")!.GetField("Constructed")!.GetValue(null)! == 1,
            "partial record template constructed once");

        var registrar = result.GeneratedTrees.Single(t => t.FilePath.EndsWith("ProjectTemplateRegistration.g.cs", StringComparison.Ordinal)).ToString();
        var recordIndex = registrar.IndexOf("\"regression:record-a-unit\"", StringComparison.Ordinal);
        var classIndex = registrar.IndexOf("\"regression:record-z-class\"", StringComparison.Ordinal);
        Check.That(recordIndex >= 0 && classIndex > recordIndex, "record and class templates keep ordinal registration order");
        var (_, repeated) = Generate(source);
        Check.That(result.GeneratedTrees.Select(t => t.ToString()).SequenceEqual(repeated.GeneratedTrees.Select(t => t.ToString())),
            "record registration output remains deterministic");
    }

    /// <summary>非法记录类模板和消费者系统报告既有定位诊断。</summary>
    private static void RecordDiagnostics()
    {
        var (_, result) = Generate("""
            using Friflo.Engine.ECS;
            using War3Frame.Systems;
            using War3Frame.TemplateInit;

            [ItemTemplate("regression:record-no-default")]
            public sealed record ItemWithoutDefault(int Value) : IItemTemplate { public void Configure(Entity entity) {} }

            [SystemRegister(SystemKind.Interval)]
            public sealed record ExternalRecordSystem;
            """);
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN001" && d.Location.IsInSource
            && d.GetMessage().Contains("parameterless constructor")), "record without default constructor is diagnosed");
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN004" && d.Location.IsInSource),
            "consumer record system is rejected at its declaration");
    }

    /// <summary>记录系统即便声明了普通系统基类，也不能生成注册代码。</summary>
    private static void RecordSystemBases()
    {
        var invalid = Generate(
            "global using System;",
            CompilationTest.Read("War3Frame/Src/Systems/SystemRegisterAttribute.cs"),
            """
            using Friflo.Engine.ECS.Systems;
            using War3Frame.Systems;
            namespace War3Frame {
                public static partial class Game {
                    private static readonly RecordingRoot Root = new();
                    static partial void RegisterGeneratedSystems();
                    static partial void RegisterGeneratedSchema();
                    public static string[] Register() { RegisterGeneratedSystems(); return Root.Calls.ToArray(); }
                }
                public class RecordingRoot {
                    public readonly System.Collections.Generic.List<string> Calls = new();
                    public void Add(BaseSystem system) => Calls.Add(system.GetType().FullName);
                    public void Add(BaseSystem system, float delay) => Calls.Add(system.GetType().FullName);
                }
            }
            [SystemRegister(SystemKind.Interval)]
            public class OrdinarySystem : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }
            [War3Frame.Systems.SystemRegister(War3Frame.Systems.SystemKind.Interval)]
            public sealed partial record InvalidRecordSystem : OrdinarySystem;
            """);

        Check.That(invalid.Result.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource
            && d.GetMessage().Contains("record")),
            "record system with a class base is diagnosed at its declaration");
        var generated = invalid.Result.GeneratedTrees.Select(t => t.ToString())
            .Single(t => t.Contains("RegisterGeneratedSystems"));
        Check.That(!generated.Contains("InvalidRecordSystem"), "no registration is generated for the rejected record system");
    }

    /// <summary>必填成员无法被无参构造满足时，在声明处诊断而不是生成非法代码。</summary>
    private static void RequiredMemberTemplates()
    {
        var (_, invalid) = Generate("""
            using Friflo.Engine.ECS;
            using War3Frame.TemplateInit;

            [UnitTemplate("regression:required-rejected")]
            public sealed record RequiredUnit : IUnitTemplate {
                public required int Value { get; init; }
                public void Configure(Entity entity) {}
            }
            """);
        Check.That(invalid.Diagnostics.Any(d => d.Id == "WFGEN001" && d.Location.IsInSource
            && d.GetMessage().Contains("required")),
            "required members without SetsRequiredMembers are diagnosed at the declaration");
        var registrar = invalid.GeneratedTrees.Select(t => t.ToString())
            .Single(t => t.Contains("ProjectTemplateRegistration"));
        Check.That(!registrar.Contains("RequiredUnit"), "rejected required-member template is not registered");

        var (output, accepted) = Generate("""
            using Friflo.Engine.ECS;
            using War3Frame.TemplateInit;

            [UnitTemplate("regression:required-satisfied")]
            public sealed record SatisfiedUnit : IUnitTemplate {
                public required int Value { get; init; }
                [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
                public SatisfiedUnit() { Value = 1; }
                public void Configure(Entity entity) {}
            }
            """);
        Check.That(!accepted.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error),
            "constructor satisfying required members is accepted");
        Initialize(output);
        Check.That(UnitTemplate.HasTemplate("regression:required-satisfied"),
            "required-member template with SetsRequiredMembers registers");
    }

    private static void FrameworkSystems()
    {
        // Attribute 与 Game 在被编译程序集内，走框架生成路径；实际系统基类来自 Friflo。
        var sources = new[]
        {
            "global using System;",
            CompilationTest.Read("War3Frame/Src/Systems/SystemRegisterAttribute.cs"),
            """
            using Friflo.Engine.ECS.Systems;
            using War3Frame.Systems;
            namespace War3Frame {
                public static partial class Game {
                    private static readonly RecordingRoot Root = new();
                    static partial void RegisterGeneratedSystems();
                    static partial void RegisterGeneratedSchema();
                    public static string[] Register() { RegisterGeneratedSystems(); return Root.Calls.ToArray(); }
                }
                public class RecordingRoot {
                    public readonly System.Collections.Generic.List<string> Calls = new();
                    public void Add(BaseSystem system) => Calls.Add(system.GetType().FullName + ":interval");
                    public void Add(BaseSystem system, float delay) => Calls.Add(system.GetType().FullName + (delay == 0 ? ":immediate" : ":delayed"));
                }
            }
            [SystemRegister(SystemKind.Immediate, 0)]
            public class GlobalSystem : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }
            namespace Beta {
                [SystemRegister(SystemKind.Interval, 4)]
                public class Same : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }
            }
            namespace Alpha {
                public class Outer {
                    [SystemRegister(SystemKind.Interval, 4)]
                    public class Same : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }
                }
            }
            """
        };
        var (output, result) = Generate(sources);
        Check.That(!result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error), "valid framework systems accepted");
        var assembly = CompilationTest.Emit(output);
        var order = (string[])assembly.GetType("War3Frame.Game")!.GetMethod("Register")!.Invoke(null, null)!;
        Check.That(order.SequenceEqual(new[] { "GlobalSystem:immediate", "Alpha.Outer+Same:interval", "Beta.Same:interval" }),
            "global/nested systems compile and register by order then ordinal qualified name");
        var (_, invalid) = Generate(sources.Append("""
            [War3Frame.Systems.SystemRegister(War3Frame.Systems.SystemKind.Interval)]
            public class InvalidSystem {}
            """).ToArray());
        Check.That(invalid.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource), "invalid framework system diagnosed at source");
        var (_, invalidRecord) = Generate(sources.Append("""
            [War3Frame.Systems.SystemRegister(War3Frame.Systems.SystemKind.Interval)]
            public sealed record InvalidRecordSystem;
            """).ToArray());
        Check.That(invalidRecord.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource
            && d.GetMessage().Contains("BaseSystem")), "unsupported framework record system is diagnosed at source");
        var schema = result.GeneratedTrees.Select(t => t.ToString()).Single(t => t.Contains("RegisterGeneratedSchema"));
        Check.That(schema.Split("CreateSchema").Length - 1 == 1, "framework creates schema exactly once");
    }

    /// <summary>Immediate 系统不得实现 ITimedSystem；Interval 系统仍按自身 Interval 生成注册。</summary>
    private static void ImmediateTimerContract()
    {
        var sources = new[]
        {
            "global using System;",
            CompilationTest.Read("War3Frame/Src/Systems/SystemRegisterAttribute.cs"),
            """
            using Friflo.Engine.ECS.Systems;
            using War3Frame;
            using War3Frame.Systems;
            namespace War3Frame {
                public static partial class Game {
                    private static readonly RecordingRoot Root = new();
                    static partial void RegisterGeneratedSystems();
                    public static string[] Register() { RegisterGeneratedSystems(); return Root.Calls.ToArray(); }
                }
                public class RecordingRoot {
                    public readonly System.Collections.Generic.List<string> Calls = new();
                    public void Add(BaseSystem system) => Calls.Add(system.GetType().FullName);
                    public void Add(BaseSystem system, float delay) => Calls.Add(system.GetType().FullName);
                }
            }
            [SystemRegister(SystemKind.Immediate, 3)]
            public class BadTimed : QuerySystem<War3Frame.Duration>, ITimedSystem {
                public float Interval => 0.02f;
                protected override void OnUpdate() {}
            }
            [SystemRegister(SystemKind.Interval, 3)]
            public class GoodTimed : QuerySystem<War3Frame.Duration>, ITimedSystem {
                public float Interval => 0.02f;
                protected override void OnUpdate() {}
            }
            """
        };
        var (_, result) = Generate(sources);
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource
            && d.GetMessage().Contains("ITimedSystem")),
            "an Immediate system implementing ITimedSystem is diagnosed at its declaration");
        var generated = result.GeneratedTrees.Select(t => t.ToString())
            .Single(t => t.Contains("RegisterGeneratedSystems"));
        Check.That(!generated.Contains("BadTimed"), "the rejected Immediate system is not registered");
        Check.That(generated.Contains("Root.Add(new global::GoodTimed());"),
            "an Interval system implementing ITimedSystem still registers with its own interval");
    }

    /// <summary>EventListenerSystem 必须为默认 Interval、order &lt; 132 且绑定 SystemRegister。</summary>
    private static void EventListenerContract()
    {
        var sources = new[]
        {
            "global using System;",
            CompilationTest.Read("War3Frame/Src/Systems/SystemRegisterAttribute.cs"),
            """
            using Friflo.Engine.ECS.Systems;
            using War3Frame;
            using War3Frame.Systems;
            namespace War3Frame {
                public static partial class Game {
                    private static readonly RecordingRoot Root = new();
                    static partial void RegisterGeneratedSystems();
                    public static string[] Register() { RegisterGeneratedSystems(); return Root.Calls.ToArray(); }
                }
                public class RecordingRoot {
                    public readonly System.Collections.Generic.List<string> Calls = new();
                    public void Add(BaseSystem system) => Calls.Add(system.GetType().FullName);
                    public void Add(BaseSystem system, float delay) => Calls.Add(system.GetType().FullName);
                }
            }
            [EventListenerSystem]
            [SystemRegister(SystemKind.Interval, 126)]
            public class GoodListener : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }

            [EventListenerSystem]
            [SystemRegister(SystemKind.Immediate, 3)]
            public class ImmediateListener : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }

            [EventListenerSystem]
            [SystemRegister(SystemKind.Interval, 132)]
            public class LateListener : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }

            [EventListenerSystem]
            [SystemRegister(SystemKind.Interval, 20)]
            public class TimedListener : QuerySystem<War3Frame.Duration>, ITimedSystem {
                public float Interval => 0.05f;
                protected override void OnUpdate() {}
            }

            [EventListenerSystem]
            public class MissingRegisterListener : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }
            """
        };
        var (_, result) = Generate(sources);
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource
            && d.GetMessage().Contains("ImmediateListener") && d.GetMessage().Contains("SystemKind.Interval")),
            "EventListenerSystem rejects Immediate systems");
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource
            && d.GetMessage().Contains("LateListener") && d.GetMessage().Contains("132")),
            "EventListenerSystem rejects order >= 132");
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource
            && d.GetMessage().Contains("TimedListener") && d.GetMessage().Contains("ITimedSystem")),
            "EventListenerSystem rejects custom ITimedSystem cadence");
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN003" && d.Location.IsInSource
            && d.GetMessage().Contains("MissingRegisterListener") && d.GetMessage().Contains("SystemRegister")),
            "EventListenerSystem without SystemRegister is diagnosed");

        var generated = result.GeneratedTrees.Select(t => t.ToString())
            .Single(t => t.Contains("RegisterGeneratedSystems"));
        Check.That(generated.Contains("Root.Add(new global::GoodListener());"),
            "valid default-cadence listener still registers");
        Check.That(!generated.Contains("ImmediateListener") && !generated.Contains("LateListener")
            && !generated.Contains("TimedListener") && !generated.Contains("MissingRegisterListener"),
            "invalid listener systems are not registered");
    }

    /// <summary>AOT schema 清单：组件/标签/链接组件分类正确，消费者不得创建 schema。</summary>
    private static void AotSchema()
    {
        const string source = """
            using Friflo.Engine.ECS;
            namespace Demo {
                public struct Health : IComponent { public int value; }
                public struct Stunned : ITag { }
                public struct Owner : ILinkComponent { public Entity entity; public Entity GetIndexedValue() => entity; }
            }
            """;
        var (_, result) = Generate(source);
        Check.That(!result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error), "schema consumer compiles");
        var text = result.GeneratedTrees.Select(t => t.ToString()).Single(t => t.Contains("ProjectSchemaRegistration"));
        Check.That(text.Contains("RegisterComponent<global::Demo.Health>()"), "component registered");
        Check.That(text.Contains("RegisterTag<global::Demo.Stunned>()"), "tag registered");
        Check.That(text.Contains("RegisterIndexedComponentEntity<global::Demo.Owner>()"), "link component registered with entity index");
        Check.That(!text.Contains("CreateSchema"), "consumer must not create schema");
    }

    /// <summary>嵌套组件以自身声明诊断，合法嵌套组件仍可编译。</summary>
    private static void InvalidSchemaContainers()
    {
        var (output, result) = Generate("""
            using Friflo.Engine.ECS;
            public class GenericOuter<T> { public class Middle { public struct GenericHealth : IComponent {} } }
            file class LocalOuter { public struct LocalHealth : IComponent {} }
            public class PlainOuter { public struct PlainHealth : IComponent {} }
            """);
        var locations = result.Diagnostics.Where(d => d.Id == "WFGEN005" && d.Location.IsInSource)
            .Select(d => d.Location.SourceTree!.GetText().ToString(d.Location.SourceSpan)).ToArray();
        Check.That(locations.OrderBy(s => s, StringComparer.Ordinal).SequenceEqual(new[] { "GenericHealth", "LocalHealth" }),
            "both invalid containers are diagnosed at the nested component declaration");
        var registrar = result.GeneratedTrees.Single(t => t.FilePath.EndsWith("ProjectSchemaRegistration.g.cs", StringComparison.Ordinal)).ToString();
        Check.That(registrar.Contains("RegisterComponent<global::PlainOuter.PlainHealth>()")
            && !registrar.Contains("GenericHealth") && !registrar.Contains("LocalHealth"),
            "only valid nested components enter the schema registrar");
        CompilationTest.Emit(output);
    }

    /// <summary>用实际 MSBuild 确认分析器架构不会跟随 x86 载荷。</summary>
    private static async Task AnalyzerPlatform()
    {
        var project = Path.Combine(CompilationTest.Repository, "War3Frame.Generator", "War3Frame.Generator.csproj");
        var result = await new ProcessRunner().RunAsync(new ProcessRequest(BuildRegression.Dotnet,
            ["msbuild", project, "-p:Platform=x86", "-p:PlatformTarget=x86", "-p:PublishAot=true",
                "-getProperty:PlatformTarget,PublishAot"], Timeout: TimeSpan.FromSeconds(30)));
        Check.That(result.Success, "analyzer platform evaluation: " + result.Output + result.Error);
        using var document = System.Text.Json.JsonDocument.Parse(result.Output);
        var properties = document.RootElement.GetProperty("Properties");
        Check.That(properties.GetProperty("PlatformTarget").GetString() == "AnyCPU"
            && properties.GetProperty("PublishAot").GetString() == "false",
            "analyzer stays AnyCPU and does not use NativeAOT when compiling an x86 payload");
    }

    private static void Diagnostics()    {
        var (_, result) = Generate("""
            using Friflo.Engine.ECS;
            using Friflo.Engine.ECS.Systems;
            using War3Frame.TemplateInit;
            using War3Frame.Systems;
            [UnitTemplate("duplicate")] public class A : IUnitTemplate { public void Configure(Entity e) {} }
            [UnitTemplate("duplicate")] public class B : IUnitTemplate { public void Configure(Entity e) {} }
            [UnitTemplate("abstract")] public abstract class C : IUnitTemplate { public abstract void Configure(Entity e); }
            [UnitTemplate("generic")] public class D<T> : IUnitTemplate { public void Configure(Entity e) {} }
            [UnitTemplate("ctor")] public class E : IUnitTemplate { private E() {} public void Configure(Entity e) {} }
            [ItemTemplate("interface")] public class F {}
            [SystemRegister(SystemKind.Interval)] public class ExternalSystem : QuerySystem<War3Frame.Duration> { protected override void OnUpdate() {} }
            """);
        Check.That(result.Diagnostics.Count(d => d.Id == "WFGEN001") == 4, "invalid type inputs diagnosed");
        Check.That(result.Diagnostics.Count(d => d.Id == "WFGEN002") == 2, "both duplicate declarations diagnosed");
        Check.That(result.Diagnostics.Any(d => d.Id == "WFGEN004" && d.Location.IsInSource), "external systems explicitly rejected at source");
    }

    private static void RealTemplates()
    {
        var sources = Directory.GetFiles(Path.Combine(CompilationTest.Repository, "Projects/test"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
            .Select(File.ReadAllText).Where(s => s.Contains("[UnitTemplate(") || s.Contains("[AbilityTemplate(") || s.Contains("[ItemTemplate("));
        var (output, result) = Generate(sources.Prepend("global using System; global using System.Collections.Generic; global using System.Linq;").ToArray());
        var expected = result.GeneratedTrees.Sum(t => t.ToString().Split(".Register(").Length - 1);
        Check.That(expected >= 20, "real project templates discovered");
        Initialize(output);
    }
}
