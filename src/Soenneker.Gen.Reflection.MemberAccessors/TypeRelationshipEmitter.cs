using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class TypeRelationshipEmitter
{
    internal static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        if (call.Arguments.Length != 1 ||
            !SymbolEqualityComparer.Default.Equals(call.TargetMethod.Parameters[0].Type, call.TargetMethod.ContainingType))
            return null;
        var argument = call.Arguments[0].Value;
        var receivers = RuntimeTypeCandidates.Find(call.Instance, model, ct).Where(t => ReflectionSymbols.CanName(t, model.Compilation)).Take(9).ToArray();
        var arguments = RuntimeTypeCandidates.Find(argument, model, ct).Where(t => ReflectionSymbols.CanName(t, model.Compilation)).Take(9).ToArray();
        if (receivers.Length * arguments.Length is 0 or > 8) return null;

        var name = call.TargetMethod.Name;
        var branches = new List<string>();
        string signature = "bool $method(this global::System.Type receiver, global::System.Type? other)";
        foreach (var receiver in receivers)
        foreach (var other in arguments)
        {
            var source = name == "IsAssignableFrom" ? other : receiver;
            var target = name == "IsAssignableFrom" ? receiver : other;
            if (Answer(source, target, name == "IsSubclassOf", model.Compilation) is not { } answer) continue;
            var guards = new List<string>(2);
            if (call.Instance is not ITypeOfOperation) guards.Add($"object.ReferenceEquals(receiver, typeof({TypePlanEmitter.Name(receiver)}))");
            if (argument is not ITypeOfOperation) guards.Add($"object.ReferenceEquals(other, typeof({TypePlanEmitter.Name(other)}))");
            string value = answer ? "true" : "false";
            if (guards.Count == 0) return signature + " => " + value + ";";
            branches.Add($"            if ({string.Join(" && ", guards)}) return {value};");
        }
        if (branches.Count == 0) return null;
        return signature + " {\n" + string.Join("\n", branches) + $"\n            return receiver.{name}(other!); }}";
    }

    private static bool? Answer(ITypeSymbol source, ITypeSymbol target, bool subclass, Compilation compilation)
    {
        if (SymbolEqualityComparer.Default.Equals(source, target)) return !subclass;
        if (target.SpecialType == SpecialType.System_Object) return true;
        if (source is IArrayTypeSymbol && !subclass)
        {
            // C# proves array covariance and SZ-array interface conversions. The CLR also
            // accepts some element pairs (such as int/uint) which C# does not classify.
            var arrayConversion = ((CSharpCompilation)compilation).ClassifyConversion(source, target);
            return arrayConversion.IsImplicit && arrayConversion.IsReference ? true : null;
        }
        if (source is not INamedTypeSymbol from || target is not INamedTypeSymbol to ||
            from.IsComImport || to.IsComImport) return null;

        for (var parent = from.BaseType; parent != null; parent = parent.BaseType)
            if (SymbolEqualityComparer.Default.Equals(parent, to)) return true;
        if (!subclass)
        {
            if (to.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
                SymbolEqualityComparer.Default.Equals(to.TypeArguments[0], from)) return true;
            if (from.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, to))) return true;
            // Reference conversions include generic variance. User-defined and numeric conversions do not imply CLR assignability.
            var conversion = ((CSharpCompilation)compilation).ClassifyConversion(from, to);
            if (conversion.IsImplicit && conversion.IsReference) return true;
        }
        if (to.TypeKind == TypeKind.Interface)
        {
            if (subclass) return false;
            if (!to.IsGenericType && SymbolEqualityComparer.Default.Equals(to.ContainingAssembly, compilation.Assembly) &&
                !to.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Runtime.InteropServices.TypeIdentifierAttribute") &&
                InterfaceQueryEmitter.CompleteHierarchy(from, compilation))
                return false;
        }
        // A generator may add a base to a partial class. Reference assemblies can omit interfaces.
        // Use negative answers only for ordinary class ancestry fully established in this compilation.
        if (to.TypeKind != TypeKind.Class || from.TypeKind != TypeKind.Class) return null;
        for (var current = from; current != null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
            if (!SymbolEqualityComparer.Default.Equals(current.ContainingAssembly, compilation.Assembly) ||
                current.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword)))
                return null;
        return false;
    }
}
