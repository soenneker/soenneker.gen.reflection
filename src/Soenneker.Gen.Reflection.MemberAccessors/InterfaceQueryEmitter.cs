using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class InterfaceQueryEmitter
{
    internal static string? Interfaces(IInvocationOperation call, INamedTypeSymbol type, Compilation compilation)
    {
        if (!CompleteHierarchy(type, compilation)) return null;
        var interfaces = type.AllInterfaces;
        if (interfaces.IsEmpty) return "global::System.Type.EmptyTypes";
        // When only the length is read, no caller can observe the contents or metadata order.
        if (call.Parent is IPropertyReferenceOperation { Property.Name: "Length" or "LongLength", Property.ContainingType.SpecialType: SpecialType.System_Array })
            return $"new global::System.Type[{interfaces.Length}]";
        if (interfaces.Length == 1 && ReflectionSymbols.CanName(interfaces[0], compilation))
            return $"new global::System.Type[] {{ typeof({TypePlanEmitter.Name(interfaces[0])}) }}";
        return null;
    }

    internal static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        bool flag = call.Arguments.Length == 2;
        string arguments = flag ? "name, ignoreCase" : "name";
        const string preserve = "[global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.Interfaces)] ";
        string signature = $"global::System.Type? $method({preserve}this global::System.Type receiver, string name" +
                           (flag ? ", bool ignoreCase)" : ")");
        if (call.Instance is ITypeOfOperation { TypeOperand: INamedTypeSymbol literal })
        {
            if (!ReflectionSymbols.CanName(literal, model.Compilation)) return null;
            return Expression(call, literal, model.Compilation) is { } result ? signature + " => " + result + ";" : null;
        }

        // The assembly-wide interceptor handles constant names, even when there are no inferred receivers.
        if (call.Arguments.First(a => a.Parameter!.Ordinal == 0).Value.ConstantValue.HasValue) return null;
        var branches = new StringBuilder();
        int count = 0;
        foreach (var candidate in RuntimeTypeCandidates.Find(call.Instance, model, ct).OfType<INamedTypeSymbol>())
        {
            if (!ReflectionSymbols.CanName(candidate, model.Compilation) || Expression(call, candidate, model.Compilation) is not { } result)
                continue;
            if (++count > 8) return null;
            branches.AppendLine($"            if (object.ReferenceEquals(receiver, typeof({TypePlanEmitter.Name(candidate)}))) return {result};");
        }
        return count == 0 ? null : signature + " {\n" + branches + $"            return receiver.GetInterface({arguments}); }}";
    }

    private static string? Expression(IInvocationOperation call, INamedTypeSymbol type, Compilation compilation)
    {
        // Partial declarations can gain interfaces from another generator. Reference assemblies can omit internal ones.
        if (!CompleteHierarchy(type, compilation)) return null;
        var candidates = Candidates(type);

        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        bool hasFlag = args.Length == 2;
        if (hasFlag && args[1].Value.ConstantValue is { HasValue: true, Value: true }) return null;
        string original = $"typeof({TypePlanEmitter.Name(type)}).GetInterface(name" + (hasFlag ? ", ignoreCase)" : ")");
        bool variableFlag = hasFlag && !args[1].Value.ConstantValue.HasValue;
        if (args[0].Value.ConstantValue is { HasValue: true } literal)
        {
            // Keep the CLR parser for null, malformed, escaped and nested-name syntax.
            if (literal.Value is not string name || !OrdinaryName(name)) return null;
            string? result = candidates.TryGetValue(name, out var matches) ? Result(matches) : "null";
            if (result == null) return null;
            return (variableFlag ? "ignoreCase ? " + original + " : " : "") + result;
        }

        var arms = candidates.Select(pair => (Name: pair.Key, Value: Result(pair.Value))).Where(pair => pair.Value != null)
            .Select(pair => SymbolDisplay.FormatLiteral(pair.Name, true) + " => " + pair.Value).ToArray();
        if (arms.Length == 0) return null;
        return (variableFlag ? "ignoreCase ? " + original + " : " : "") +
               "name switch { " + string.Join(", ", arms) + ", _ => " + original + " }";

        string? Result(List<INamedTypeSymbol> matches) =>
            matches.Count == 1 && ReflectionSymbols.CanName(matches[0], compilation) ? $"typeof({TypePlanEmitter.Name(matches[0])})" : null;
    }

    internal static Dictionary<string, List<INamedTypeSymbol>> Candidates(INamedTypeSymbol type)
    {
        var candidates = new Dictionary<string, List<INamedTypeSymbol>>(StringComparer.Ordinal);
        foreach (var iface in type.AllInterfaces)
        {
            string name = iface.MetadataName;
            Add(name, iface);
            var ns = iface.ContainingNamespace;
            if (ns.IsGlobalNamespace) continue;
            string prefix = ns.MetadataName;
            while (!(ns = ns.ContainingNamespace).IsGlobalNamespace) prefix = ns.MetadataName + "." + prefix;
            Add(prefix + "." + name, iface);
        }
        return candidates;

        void Add(string name, INamedTypeSymbol iface)
        {
            if (!candidates.TryGetValue(name, out var matches)) candidates.Add(name, matches = new List<INamedTypeSymbol>());
            matches.Add(iface);
        }
    }

    internal static bool CompleteHierarchy(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface)) return false;
        for (var current = type; current != null; current = current.BaseType)
        {
            if (current.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType) break;
            if (!Known(current)) return false;
        }
        return Known(type) && type.AllInterfaces.All(Known);

        bool Known(INamedTypeSymbol declaration) =>
            !declaration.IsComImport && SymbolEqualityComparer.Default.Equals(declaration.ContainingAssembly, compilation.Assembly) &&
            !declaration.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax syntax &&
                syntax.Modifiers.Any(SyntaxKind.PartialKeyword)) && declaration.TypeKind != TypeKind.Error;
    }

    internal static bool OrdinaryName(string name) => name.Length != 0 && name[0] != '.' && name[name.Length - 1] != '.' &&
        name.All(c => c == '.' || c == '_' || c == '`' || char.IsLetterOrDigit(c));
}
