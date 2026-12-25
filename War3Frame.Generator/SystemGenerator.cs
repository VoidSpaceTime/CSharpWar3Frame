using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace War3Frame.Generator;

[Generator]
public sealed class SystemGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor Invalid = new("WFGEN003", "Invalid system registration", "System '{0}': {1}", "Registration", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor External = new("WFGEN004", "External system registration unsupported", "System '{0}' must join the framework's ordered registration; consumer SystemRegister cannot be appended after event cleanup", "Registration", DiagnosticSeverity.Error, true);

    private readonly struct SystemEntry
    {
        public readonly string Type;
        public readonly int Kind;
        public readonly int Order;
        public readonly bool IsRuntime;
        public readonly string? Error;
        public readonly Location? Location;

        public SystemEntry(string type, int kind, int order, bool isRuntime, string? error, Location? location)
        {
            Type = type;
            Kind = kind;
            Order = order;
            IsRuntime = isRuntime;
            Error = error;
            Location = location;
        }
    }

    private readonly struct ListenerEntry
    {
        public readonly string Type;
        public readonly bool IsRuntime;
        public readonly Location? Location;

        public ListenerEntry(string type, bool isRuntime, Location? location)
        {
            Type = type;
            IsRuntime = isRuntime;
            Location = location;
        }
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var systems = context.SyntaxProvider.ForAttributeWithMetadataName("War3Frame.Systems.SystemRegisterAttribute",
                static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
                static (ctx, _) =>
                {
                    var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
                    var compilation = ctx.SemanticModel.Compilation;
                    var attribute = ctx.Attributes[0];
                    var kind = attribute.ConstructorArguments[0].Value as int?;
                    var order = attribute.ConstructorArguments.Length > 1 ? (int)attribute.ConstructorArguments[1].Value! : 1;
                    var type = symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                    var isRuntime = SymbolEqualityComparer.Default.Equals(
                        attribute.AttributeClass?.ContainingAssembly, compilation.Assembly);

                    var error = RegistrationSymbols.ConstructionError(symbol, compilation);
                    if (symbol.IsRecord) error = "record systems are not supported";
                    var current = symbol.BaseType;
                    while (current != null && current.ToDisplayString() != "Friflo.Engine.ECS.Systems.BaseSystem")
                        current = current.BaseType;
                    if (current == null) error = "must derive from BaseSystem";
                    if (kind is not (0 or 1)) error = "unsupported SystemKind";
                    if (kind == 1 && symbol.AllInterfaces.Any(i => i.ToDisplayString() == "War3Frame.ITimedSystem"))
                        error = "SystemKind.Immediate must not implement ITimedSystem; use SystemKind.Interval for interval scheduling";
                    var listener = symbol.GetAttributes().Any(a =>
                        a.AttributeClass?.ToDisplayString() == "War3Frame.Systems.EventListenerSystemAttribute");
                    if (listener && symbol.AllInterfaces.Any(i => i.ToDisplayString() == "War3Frame.ITimedSystem"))
                        error = "EventListenerSystem must not implement ITimedSystem; use default root cadence";
                    if (listener && kind != 0)
                        error = "EventListenerSystem must use SystemKind.Interval";
                    if (listener && order >= 132)
                        error = "EventListenerSystem order must be < 132 (EventCleanupSystem boundary)";

                    return new SystemEntry(type, kind ?? -1, order, isRuntime, error,
                        symbol.Locations.FirstOrDefault());
                })
            .Collect();

        var listeners = context.SyntaxProvider.ForAttributeWithMetadataName("War3Frame.Systems.EventListenerSystemAttribute",
                static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
                static (ctx, _) =>
                {
                    var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
                    var type = symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                    var isRuntime = SymbolEqualityComparer.Default.Equals(
                        ctx.Attributes[0].AttributeClass?.ContainingAssembly, ctx.SemanticModel.Compilation.Assembly);
                    return new ListenerEntry(type, isRuntime, symbol.Locations.FirstOrDefault());
                })
            .Collect();

        // 只传递一个布尔值判断是否框架自身编译，避免把整个 Compilation 作为输出输入。
        var runtime = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.GetTypeByMetadataName("War3Frame.Systems.SystemRegisterAttribute") is { } attribute
            && SymbolEqualityComparer.Default.Equals(attribute.ContainingAssembly, compilation.Assembly));

        context.RegisterSourceOutput(systems.Combine(listeners).Combine(runtime),
            static (ctx, input) => Generate(ctx, input.Left.Left, input.Left.Right, input.Right));
    }

    private static void Generate(SourceProductionContext context, ImmutableArray<SystemEntry> entries,
        ImmutableArray<ListenerEntry> listeners, bool isRuntime)
    {
        var registered = new HashSet<string>(entries.Select(e => e.Type), StringComparer.Ordinal);
        foreach (var listener in listeners)
        {
            if (!listener.IsRuntime)
            {
                context.ReportDiagnostic(Diagnostic.Create(Invalid, listener.Location, listener.Type,
                    "EventListenerSystem is only supported for framework systems"));
                continue;
            }
            if (!registered.Contains(listener.Type))
                context.ReportDiagnostic(Diagnostic.Create(Invalid, listener.Location, listener.Type,
                    "EventListenerSystem requires [SystemRegister]"));
        }

        var ordered = entries.OrderBy(e => e.Order).ThenBy(e => e.Type, StringComparer.Ordinal);
        var output = new StringBuilder("// <auto-generated/>\n#nullable enable\nnamespace War3Frame;\npublic static partial class Game\n{\n    static partial void RegisterGeneratedSystems()\n    {\n");
        foreach (var entry in ordered)
        {
            if (!entry.IsRuntime)
            {
                context.ReportDiagnostic(Diagnostic.Create(External, entry.Location, entry.Type));
                continue;
            }

            if (entry.Error != null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Invalid, entry.Location, entry.Type, entry.Error));
                continue;
            }

            output.Append("        Root.Add(new ").Append(entry.Type).Append(entry.Kind == 1 ? "(), 0f);\n" : "());\n");
        }
        output.Append("    }\n}\npublic static class GeneratedSystemRegistrationMarker { }\n");
        if (isRuntime) context.AddSource("Game.SystemRegistration.g.cs", SourceText.From(output.ToString(), Encoding.UTF8));
    }
}
