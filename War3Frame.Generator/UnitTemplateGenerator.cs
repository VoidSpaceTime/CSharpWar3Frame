using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace War3Frame.Generator;

/// <summary>框架生成 partial 注册；消费者生成独立、显式调用的本程序集 registrar。</summary>
[Generator]
public sealed class UnitTemplateGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor Invalid = new("WFGEN001", "Invalid template", "Template '{0}': {1}", "Registration", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor Duplicate = new("WFGEN002", "Duplicate template name", "Duplicate {0} name '{1}' in this assembly", "Registration", DiagnosticSeverity.Error, true);
    private static readonly string[] Registries = { "UnitTemplate", "AbilityTemplate", "ItemTemplate" };

    private readonly struct TemplateEntry
    {
        public readonly string Registry;
        public readonly string Name;
        public readonly string Type;
        public readonly string? Error;
        public readonly Location? Location;

        public TemplateEntry(string registry, string name, string type, string? error, Location? location)
        {
            Registry = registry;
            Name = name;
            Type = type;
            Error = error;
            Location = location;
        }
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var unit = CreateEntries(context, "War3Frame.TemplateInit.UnitTemplateAttribute");
        var ability = CreateEntries(context, "War3Frame.TemplateInit.AbilityTemplateAttribute");
        var item = CreateEntries(context, "War3Frame.TemplateInit.ItemTemplateAttribute");

        var entries = unit.Collect().Combine(ability.Collect()).Combine(item.Collect())
            .Select(static (input, _) => input.Left.Left.AddRange(input.Left.Right).AddRange(input.Right));
        var runtime = context.CompilationProvider.Select(static (compilation, _) =>
            compilation.GetTypeByMetadataName("War3Frame.TemplateInit.UnitTemplate") is { } registry
            && SymbolEqualityComparer.Default.Equals(registry.ContainingAssembly, compilation.Assembly));

        context.RegisterSourceOutput(entries.Combine(runtime),
            static (ctx, input) => Generate(ctx, input.Left, input.Right));
    }

    private static IncrementalValuesProvider<TemplateEntry> CreateEntries(
        IncrementalGeneratorInitializationContext context, string attributeMetadataName)
    {
        return context.SyntaxProvider.ForAttributeWithMetadataName(attributeMetadataName,
            static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
            static (ctx, _) =>
            {
                var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
                var compilation = ctx.SemanticModel.Compilation;
                var attribute = ctx.Attributes[0];
                var registry = attribute.AttributeClass!.Name.Replace("Attribute", "");
                var name = attribute.ConstructorArguments.FirstOrDefault().Value as string ?? string.Empty;
                var type = symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                var error = RegistrationSymbols.ConstructionError(symbol, compilation);
                var contract = compilation.GetTypeByMetadataName("War3Frame.TemplateInit.I" + registry);
                if (string.IsNullOrWhiteSpace(name))
                    error = "name must not be empty";
                else if (!symbol.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, contract)))
                    error = "must implement I" + registry;
                else if (registry == "AbilityTemplate" && name.StartsWith("__item_inline__:", StringComparison.Ordinal))
                    error = "name uses a reserved framework prefix";

                return new TemplateEntry(registry, name, type, error, symbol.Locations.FirstOrDefault());
            });
    }

    private static void Generate(SourceProductionContext context, ImmutableArray<TemplateEntry> entries, bool isRuntime)
    {
        var deduped = entries
            .GroupBy(static e => (e.Type, e.Registry, e.Name))
            .Select(static g => g.First())
            .OrderBy(static e => e.Registry, StringComparer.Ordinal)
            .ThenBy(static e => e.Name, StringComparer.Ordinal)
            .ThenBy(static e => e.Type, StringComparer.Ordinal)
            .ToArray();

        var valid = new List<TemplateEntry>();
        foreach (var entry in deduped)
        {
            if (entry.Error != null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Invalid, entry.Location, entry.Type, entry.Error));
                continue;
            }

            if (deduped.Count(e => e.Registry == entry.Registry && e.Name == entry.Name) > 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(Duplicate, entry.Location, entry.Registry, entry.Name));
                continue;
            }

            valid.Add(entry);
        }

        if (isRuntime)
        {
            foreach (var kind in Registries)
            {
                var code = new StringBuilder("// <auto-generated/>\n#nullable enable\nnamespace War3Frame.TemplateInit;\n");
                code.Append("public static partial class ").Append(kind).Append("\n{\n    static partial void RegisterGenerated()\n    {\n");
                foreach (var entry in valid.Where(e => e.Registry == kind))
                    code.Append("        Register(").Append(SymbolDisplay.FormatLiteral(entry.Name, true)).Append(", new ").Append(entry.Type).Append("());\n");
                code.Append("    }\n}\n");
                context.AddSource(kind + ".g.cs", SourceText.From(code.ToString(), Encoding.UTF8));
            }
            context.AddSource("TemplateRegistrationMarker.g.cs", SourceText.From(
                "// <auto-generated/>\n#nullable enable\nnamespace War3Frame.TemplateInit;\npublic static class GeneratedTemplateRegistrationMarker { }\n",
                Encoding.UTF8));
            return;
        }

        var output = new StringBuilder("// <auto-generated/>\n#nullable enable\nnamespace War3Frame.Generated;\ninternal static class ProjectTemplateRegistration\n{\n    private static bool _initialized;\n    internal static void Initialize()\n    {\n        if (_initialized) return;\n");
        foreach (var kind in Registries)
            output.Append("        global::War3Frame.TemplateInit.").Append(kind).Append(".Initialize();\n");
        // 完成全部构造后才写注册表，构造失败可重试，不留下部分项目模板。
        for (var i = 0; i < valid.Count; i++)
            output.Append("        var template").Append(i).Append(" = new ").Append(valid[i].Type).Append("();\n");
        for (var i = 0; i < valid.Count; i++)
            output.Append("        global::War3Frame.TemplateInit.").Append(valid[i].Registry).Append(".Register(")
                .Append(SymbolDisplay.FormatLiteral(valid[i].Name, true)).Append(", template").Append(i).Append(");\n");
        output.Append("        _initialized = true;\n    }\n}\n");
        context.AddSource("ProjectTemplateRegistration.g.cs", SourceText.From(output.ToString(), Encoding.UTF8));
    }
}

internal static class RegistrationSymbols
{
    internal static string? ConstructionError(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.IsAbstract || type.IsStatic) return "must be a concrete class";
        for (var current = type; current != null; current = current.ContainingType)
            if (current.Arity != 0 || current.IsFileLocal) return "generic or file-local types cannot be registered";
        if (!compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)) return "type is inaccessible from generated registration";
        var constructor = type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == 0
            && compilation.IsSymbolAccessibleWithin(c, compilation.Assembly));
        if (constructor == null) return "an accessible parameterless constructor is required";
        // 生成的 new T() 无法初始化 required 成员，除非构造器声明 SetsRequiredMembers。
        if (HasRequiredMembers(type) && !SetsRequiredMembers(constructor))
            return "required members need a parameterless constructor with SetsRequiredMembers";
        return null;
    }

    /// <summary>检查类型及其基类是否声明了 required 字段或属性。</summary>
    private static bool HasRequiredMembers(INamedTypeSymbol type)
    {
        for (var current = type; current != null; current = current.BaseType)
            foreach (var member in current.GetMembers())
                if (member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true })
                    return true;
        return false;
    }

    /// <summary>检查构造器是否标注 SetsRequiredMembers。</summary>
    private static bool SetsRequiredMembers(IMethodSymbol constructor) =>
        constructor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() ==
            "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute");
}
