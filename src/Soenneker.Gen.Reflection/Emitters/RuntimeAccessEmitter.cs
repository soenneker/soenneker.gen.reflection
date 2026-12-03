using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class RuntimeAccessEmitter
{
    private static readonly string[] Operations = { "ReadPropertyGen", "WritePropertyGen", "ReadFieldGen", "WriteFieldGen", "InvokeMethodGen" };

    internal static void Register(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output =>
        {
            var source = Header();
            foreach (string operation in Operations)
            {
                source.AppendLine($"    /// <summary>{Description(operation)} on the runtime type.</summary>");
                source.AppendLine("    " + Signature(operation) + ";");
            }
            output.AddSource("RuntimeMemberAccess.Api.g.cs", source.AppendLine("} }").ToString());
        });

        var cases = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member }
                                && Operations.Contains(member.Name.Identifier.ValueText),
            DiscoverCase).Where(static item => item.op != null);

        context.RegisterSourceOutput(cases.Collect(), static (output, items) => Emit(output, items));
    }

    private static (string op, string Name, string Body) DiscoverCase(GeneratorSyntaxContext ctx, System.Threading.CancellationToken ct)
    {
        var call = (InvocationExpressionSyntax)ctx.Node;
        var member = (MemberAccessExpressionSyntax)call.Expression;
        if (ctx.SemanticModel.GetOperation(call, ct) is not IInvocationOperation invocation ||
            invocation.TargetMethod.ContainingType.ToDisplayString() != "Soenneker.Gen.Reflection.RuntimeMemberAccess" ||
            ctx.SemanticModel.GetTypeInfo(member.Expression, ct).Type is not INamedTypeSymbol type ||
            type.TypeKind != TypeKind.Class || type.IsAnonymousType || type.IsComImport || !CanName(type, ctx.SemanticModel.Compilation))
            return default;

        var argument = invocation.Arguments.FirstOrDefault(a => a.Parameter?.Name == "name");
        if (argument?.Value.ConstantValue is not { HasValue: true, Value: string name })
            return default;

        string op = member.Name.Identifier.ValueText;
        INamedTypeSymbol declaringType = type;
        var matches = declaringType.GetMembers(name);
        while (matches.IsEmpty && declaringType.BaseType is { } baseType)
        {
            declaringType = baseType;
            matches = declaringType.GetMembers(name);
        }
        if (matches.Length != 1 || !matches[0].CanBeReferencedByName || matches[0].IsStatic || matches[0].DeclaredAccessibility != Accessibility.Public)
            return default;
        // Hidden members can make the runtime lookup ambiguous.
        for (var parent = declaringType.BaseType; parent != null; parent = parent.BaseType)
            if (parent.GetMembers(name).Length != 0)
                return default;

        bool read = op.StartsWith("Read", StringComparison.Ordinal);
        var compilation = ctx.SemanticModel.Compilation;
        ITypeSymbol? valueType = matches[0] switch
        {
            IPropertySymbol p when op.Contains("Property") && !p.IsIndexer && !p.ReturnsByRef && !p.ReturnsByRefReadonly &&
                (read ? p.GetMethod : p.SetMethod) is { DeclaredAccessibility: Accessibility.Public, IsAbstract: false } accessor && !IsObsolete(accessor) &&
                (read || p.SetMethod?.IsInitOnly == false) => p.Type,
            IFieldSymbol f when op.Contains("Field") && !f.IsFixedSizeBuffer && (read || !f.IsReadOnly) => f.Type,
            IMethodSymbol m when op == "InvokeMethodGen" && m.MethodKind == MethodKind.Ordinary && !m.IsGenericMethod &&
                !m.IsVararg && m.Parameters.All(p => p.RefKind == RefKind.None && !p.IsParams && !p.IsOptional &&
                    !p.Type.IsRefLikeType && CanName(p.Type, compilation)) && !m.ReturnsByRef && !m.ReturnsByRefReadonly && !m.IsConditional &&
                m.PartialImplementationPart == null && !m.IsPartialDefinition => m.ReturnType,
            _ => null
        };
        if (valueType == null || valueType.IsRefLikeType || !CanName(valueType, ctx.SemanticModel.Compilation) ||
            IsObsolete(matches[0]))
            return default;
        string owner = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string value = valueType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string body = matches[0] is IMethodSymbol method
            ? MethodCase(owner, method)
            : AccessorCase(owner, matches[0], value, read);
        return (op, Name: name, Body: body);
    }

    private static string Description(string operation) => operation switch
    {
        "InvokeMethodGen" => "Invokes a named public instance method",
        "ReadFieldGen" => "Reads a named public field",
        "WriteFieldGen" => "Writes a named public field",
        "ReadPropertyGen" => "Reads a named public property",
        _ => "Writes a named public property"
    };

    private static string Signature(string operation) => operation switch
    {
        "InvokeMethodGen" => "public static partial object? InvokeMethodGen(this object instance, string name, params object?[]? arguments)",
        "ReadPropertyGen" or "ReadFieldGen" => $"public static partial T {operation}<T>(this object instance, string name)",
        _ => $"public static partial void {operation}<T>(this object instance, string name, T value)"
    };

    private static bool IsObsolete(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ObsoleteAttribute");

    private static bool CanName(ITypeSymbol type, Compilation compilation)
    {
        if (type is IArrayTypeSymbol array)
            return CanName(array.ElementType, compilation);
        if (type is not INamedTypeSymbol named || named.IsFileLocal || named.TypeKind == TypeKind.Error ||
            !compilation.IsSymbolAccessibleWithin(named, compilation.Assembly) ||
            IsObsolete(named))
            return false;
        return named.TypeArguments.All(arg => CanName(arg, compilation)) &&
               (named.ContainingType == null || CanName(named.ContainingType, compilation));
    }

    private static StringBuilder Header() => new StringBuilder().AppendLine("// <auto-generated/>")
        .AppendLine("#nullable enable")
        .AppendLine("namespace Soenneker.Gen.Reflection { internal static partial class RuntimeMemberAccess {");

    private const string WrapException = "catch (global::System.Exception ex) { throw new global::System.Reflection.TargetInvocationException(ex); }";

    private static string MethodCase(string owner, IMethodSymbol method)
    {
        var source = new StringBuilder();
        var parameters = method.Parameters;
        string guard = parameters.Length == 0
            ? "(arguments == null || arguments.Length == 0)"
            : $"arguments?.Length == {parameters.Length}";
        for (int i = 0; i < parameters.Length; i++)
        {
            ITypeSymbol type = parameters[i].Type;
            if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
                type = nullable.TypeArguments[0];
            guard += $" && arguments[{i}] is {type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)} arg{i}";
        }

        // Keep pattern variables local to this candidate when several types share a member name.
        source.AppendLine("            {");
        source.AppendLine($"                if (type == typeof({owner}) && {guard}) {{");
        string args = string.Join(", ", parameters.Select((_, i) => $"arg{i}"));
        string call = $"(({owner})instance).@{method.Name}({args})";
        string body = method.ReturnsVoid ? $"{call}; return null;" : $"return {call};";
        source.AppendLine($"                    try {{ {body} }} {WrapException}");
        source.AppendLine("                }");
        return source.AppendLine("            }").ToString();
    }

    private static string AccessorCase(string owner, ISymbol symbol, string valueType, bool read)
    {
        var source = new StringBuilder();
        string guard = read ? "" : $" && typeof(T) == typeof({valueType})";
        source.AppendLine($"            if (type == typeof({owner}){guard}) {{");
        string access = $"(({owner})instance).@{symbol.Name}";
        if (read)
        {
            if (symbol is IPropertySymbol)
            {
                source.AppendLine($"                {valueType} result;");
                source.AppendLine($"                try {{ result = {access}!; }} {WrapException}");
                access = "result";
            }
            source.AppendLine($"                return (T)(object?){access}!;");
        }
        else
        {
            string assignment = $"{access} = ({valueType})(object?)value!;";
            source.AppendLine(symbol is IPropertySymbol
                ? $"                try {{ {assignment} }} {WrapException}"
                : $"                {assignment}");
            source.AppendLine("                return;");
        }
        return source.AppendLine("            }").ToString();
    }
    private static void Emit(SourceProductionContext context, ImmutableArray<(string op, string Name, string Body)> items)
    {
        var source = Header();
        foreach (string operation in Operations)
        {
            bool read = operation.StartsWith("Read", StringComparison.Ordinal);
            string member = operation.Contains("Property") ? "Property" : "Field";
            source.AppendLine("    " + Signature(operation) + " {");
            source.AppendLine("        var type = instance.GetType();");
            // Group by name first so unrelated names do not add a linear chain of type checks.
            source.AppendLine("        switch (name) {");
            foreach (var group in items.Where(i => i.op == operation).Distinct().GroupBy(i => i.Name))
            {
                source.AppendLine($"        case {SymbolDisplay.FormatLiteral(group.Key, true)}:");
                foreach (var item in group)
                    source.Append(item.Body);
                source.AppendLine("            break;");
            }
            source.AppendLine("        default: break;");
            source.AppendLine("        }");
            if (operation == "InvokeMethodGen")
            {
                source.AppendLine("        const global::System.Reflection.BindingFlags flags = global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.InvokeMethod;");
                source.AppendLine("        return type.InvokeMember(name, flags, null, instance, arguments);");
            }
            else
            {
                source.AppendLine($"        var info = type.Get{member}(name) ?? throw new global::System.MissingMemberException(type.FullName, name);");
                source.AppendLine(read ? "        return (T)info.GetValue(instance)!;" : "        info.SetValue(instance, value);");
            }
            source.AppendLine("    }");
        }
        context.AddSource("RuntimeMemberAccess.g.cs", source.AppendLine("} }").ToString());
    }
}
