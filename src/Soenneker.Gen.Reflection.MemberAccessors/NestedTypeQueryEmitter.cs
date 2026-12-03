using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class NestedTypeQueryEmitter
{
    internal static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        bool list = call.TargetMethod.Name == "GetNestedTypes";
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        bool hasFlags = args.Length == (list ? 1 : 2);
        BindingFlags flags = BindingFlags.Public;
        if (hasFlags)
        {
            if (args[args.Length - 1].Value.ConstantValue is not { HasValue: true, Value: int bits }) return null;
            flags = (BindingFlags)bits;
        }
        if ((flags & BindingFlags.IgnoreCase) != 0) return null;
        string preserve = "global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.";
        string receiver = $"[global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers({preserve}PublicNestedTypes" +
            (hasFlags ? " | " + preserve + "NonPublicNestedTypes" : "") + ")] this global::System.Type receiver";
        string signature = (list ? "global::System.Type[]" : "global::System.Type?") + " $method(" + receiver +
            (list ? "" : ", string name") + (hasFlags ? ", global::System.Reflection.BindingFlags bindingAttr)" : ")");
        string original = $"receiver.{call.TargetMethod.Name}(" + string.Join(", ", args.Select((_, i) => !list && i == 0 ? "name" : "bindingAttr")) + ")";
        var branches = new List<string>();
        foreach (var candidate in RuntimeTypeCandidates.Find(call.Instance, model, ct).OfType<INamedTypeSymbol>())
        {
            var type = candidate.OriginalDefinition;
            if (!CanReference(type, model.Compilation)) continue;
            var nested = type.GetTypeMembers().Where(n => (flags & (n.DeclaredAccessibility == Accessibility.Public ?
                BindingFlags.Public : BindingFlags.NonPublic)) != 0).ToArray();
            string? expression;
            if (list)
            {
                if ((flags & BindingFlags.NonPublic) != 0 || Declaration(type, model.Compilation, ct) is not { } declaration) continue;
                expression = PublicArray(type, declaration, model.Compilation, nested);
                if (expression == null) continue;
            }
            else if (args[0].Value.ConstantValue is { HasValue: true } literal)
            {
                if (literal.Value is not string name) continue;
                var match = nested.FirstOrDefault(n => n.MetadataName == name);
                if (match == null || !CanReference(match, model.Compilation)) continue;
                expression = TypeOfDefinition(match);
            }
            else
            {
                var arms = nested.Where(n => CanReference(n, model.Compilation)).Select(n =>
                    SymbolDisplay.FormatLiteral(n.MetadataName, true) + " => " + TypeOfDefinition(n)).ToArray();
                if (arms.Length is 0 or > 64) continue;
                expression = "name switch { " + string.Join(", ", arms) + ", _ => " + original + " }";
            }
            if (call.Instance is ITypeOfOperation) return signature + " => " + expression + ";";
            if (!ReflectionSymbols.CanName(candidate, model.Compilation)) continue;
            branches.Add($"            if (object.ReferenceEquals(receiver, typeof({TypePlanEmitter.Name(candidate)}))) return {expression};");
            if (branches.Count > 8) return null;
        }
        return branches.Count == 0 ? null : signature + " {\n" + string.Join("\n", branches) + "\n            return " + original + "; }";
    }

    internal static void EmitPlan(StringBuilder output, INamedTypeSymbol model, Compilation compilation)
    {
        var type = model.OriginalDefinition;
        if (Declaration(type, compilation, default) is not { } declaration) return;
        var nested = type.GetTypeMembers();
        var publicTypes = nested.Where(n => n.DeclaredAccessibility == Accessibility.Public).ToArray();
        if (PublicArray(type, declaration, compilation, publicTypes) is { } array)
        {
            const string list = "global::System.Collections.Generic.IReadOnlyList<Type>";
            if (publicTypes.Length == 0)
                output.AppendLine($"            public override {list} PublicNestedTypes => Type.EmptyTypes;");
            else
                TypePlanEmitter.Holder(output, list, "PublicNestedTypes", $"global::System.Array.AsReadOnly({array})");
        }

        var known = nested.Where(n => CanReference(n, compilation)).ToArray();
        if (known.Length == 0) return;
        output.AppendLine("            public override Type? GetDeclaredNestedType(string metadataName, bool includeNonPublic = false) => metadataName switch {");
        foreach (var n in known)
        {
            string guard = n.DeclaredAccessibility == Accessibility.Public ? "" : " when includeNonPublic";
            output.AppendLine($"                {SymbolDisplay.FormatLiteral(n.MetadataName, true)}{guard} => {TypeOfDefinition(n)},");
        }
        output.AppendLine("                _ => null };");
    }

    private static TypeDeclarationSyntax? Declaration(INamedTypeSymbol type, Compilation compilation, CancellationToken ct) =>
        SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) && type.DeclaringSyntaxReferences.Length == 1 &&
        type.DeclaringSyntaxReferences[0].GetSyntax(ct) is TypeDeclarationSyntax syntax && !syntax.Modifiers.Any(SyntaxKind.PartialKeyword) &&
        CanReference(type, compilation) ? syntax : null;

    private static string? PublicArray(INamedTypeSymbol type, TypeDeclarationSyntax declaration, Compilation compilation, INamedTypeSymbol[] nested)
    {
        // Fixed buffers and extension blocks can introduce generated metadata declarations.
        if (type.GetMembers().OfType<IFieldSymbol>().Any(f => f.IsFixedSizeBuffer) ||
            declaration.Members.Any(m => m is ExtensionBlockDeclarationSyntax) ||
            nested.Any(n => !CanReference(n, compilation) || n.DeclaringSyntaxReferences.Length != 1)) return null;
        return nested.Length == 0 ? "global::System.Type.EmptyTypes" :
            "new global::System.Type[] { " + string.Join(", ", nested.OrderBy(n => n.DeclaringSyntaxReferences[0].Span.Start).Select(TypeOfDefinition)) + " }";
    }

    private static bool CanReference(INamedTypeSymbol type, Compilation compilation)
    {
        for (var current = type; current != null; current = current.ContainingType)
            if (!current.CanBeReferencedByName || current.IsFileLocal || current.HasUnsupportedMetadata ||
                ReflectionSymbols.IsObsolete(current) || !compilation.IsSymbolAccessibleWithin(current, compilation.Assembly)) return false;
        return true;
    }

    private static string TypeOfDefinition(INamedTypeSymbol type) =>
        $"typeof({TypePlanEmitter.Name(type.IsGenericType ? type.ConstructUnboundGenericType() : type)})";
}
