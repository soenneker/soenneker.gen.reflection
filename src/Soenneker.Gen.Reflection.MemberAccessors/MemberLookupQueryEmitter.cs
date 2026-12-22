using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class MemberLookupQueryEmitter
{
    internal static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        if (!TryReadLookup(call, out string name, out var flags)) return null;
        bool hasFlags = call.Arguments.Length == 2;
        var method = call.TargetMethod;
        var preserve = method.GetAttributes().FirstOrDefault(a =>
            a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembersAttribute");
        string receiver = "this global::System.Type receiver";
        if (preserve?.ConstructorArguments.FirstOrDefault().Value is int required)
            receiver = $"[global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers((global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes){required})] " + receiver;
        string signature = TypePlanEmitter.Name(method.ReturnType) + "? $method(" + receiver + ", string name" +
            (hasFlags ? ", global::System.Reflection.BindingFlags bindingAttr)" : ")");
        var branches = new List<string>();
        foreach (var type in RuntimeTypeCandidates.Find(call.Instance, model, ct).OfType<INamedTypeSymbol>())
        {
            if (!ReflectionSymbols.CanName(type, model.Compilation) ||
                FindMatches(type, name, method.Name, flags, model.Compilation, ct) is not { } matches) continue;
            string? expression = matches.Count == 0 ? "null" : StaticMethod(type, matches, model.Compilation);
            if (expression == null) continue;
            if (matches.Count != 0)
            {
                // Native AOT can materialize a different MethodInfo object for Delegate.Method.
                var feature = model.Compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.RuntimeFeature");
                if (feature?.GetMembers("IsDynamicCodeCompiled").OfType<IPropertySymbol>().Any(p => p.IsStatic) != true) continue;
                expression = $"global::System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled ? {expression} : receiver.GetMethod(name" +
                    (hasFlags ? ", bindingAttr)" : ")");
            }
            if (call.Instance is ITypeOfOperation) return signature + " => " + expression + ";";
            branches.Add($"            if (object.ReferenceEquals(receiver, typeof({TypePlanEmitter.Name(type)}))) return {expression};");
            if (branches.Count > 8) return null;
        }
        return branches.Count == 0 ? null : signature + " {\n" + string.Join("\n", branches) + $"\n            return receiver.{method.Name}(name" +
            (hasFlags ? ", bindingAttr); }" : "); }");
    }

    internal static List<ISymbol>? FindLookupMatches(IInvocationOperation lookup, INamedTypeSymbol type, Compilation compilation, CancellationToken ct, bool allowReferenced = false)
    {
        if (TryReadLookup(lookup, out var name, out var flags))
            return FindMatches(type, name, lookup.TargetMethod.Name, flags, compilation, ct, allowReferenced);

        var args = MemberAccessorsGenerator.InParameterOrder(lookup.Arguments);
        if (lookup.TargetMethod.Name != "GetMethod" || args.Length is not (2 or 3) ||
            args[0].Value.ConstantValue is not { HasValue: true, Value: string literal } ||
            args[args.Length - 1].Parameter?.Type is not IArrayTypeSymbol array ||
            !SymbolEqualityComparer.Default.Equals(array.ElementType, lookup.TargetMethod.ContainingType)) return null;

        // An explicit arity of zero excludes generic overloads before exact signature matching.
        bool nonGenericOnly = args.Length == 3;
        if (nonGenericOnly && (args[1].Parameter?.Type.SpecialType != SpecialType.System_Int32 ||
            args[1].Value.ConstantValue is not { HasValue: true, Value: 0 })) return null;
        var signature = MethodInvokeQueryEmitter.ExactTypes(args[args.Length - 1].Value, compilation);
        if (signature == null || signature.Any(t => !ReflectionSymbols.CanName(t, compilation))) return null;
        var candidates = FindMatches(type, literal, "GetMethod", BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance, compilation, ct, allowReferenced);
        if (candidates == null || !nonGenericOnly && candidates.OfType<IMethodSymbol>().Any(m => m.IsGenericMethod)) return null;
        return candidates.Where(s => s is IMethodSymbol { IsGenericMethod: false } m && m.Parameters.Length == signature.Length &&
            m.Parameters.All(p => p.RefKind == RefKind.None && SymbolEqualityComparer.Default.Equals(p.Type, signature[p.Ordinal]))).ToList();
    }

    internal static IPropertySymbol? FindProperty(IInvocationOperation lookup, INamedTypeSymbol owner, Compilation compilation, CancellationToken ct, bool allowReferenced = false)
    {
        ITypeSymbol[]? indices = null;
        ITypeSymbol? returnType = null;
        if (!TryReadLookup(lookup, out var name, out var flags))
        {
            var args = MemberAccessorsGenerator.InParameterOrder(lookup.Arguments);
            if (args.Length is not (2 or 3) || args[0].Value.ConstantValue is not { HasValue: true, Value: string literal })
                return null;
            name = literal;
            flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
            for (int i = 1; i < args.Length; i++)
            {
                var arg = args[i];
                if (SymbolEqualityComparer.Default.Equals(arg.Parameter!.Type, lookup.TargetMethod.ContainingType) &&
                    arg.Value is ITypeOfOperation result)
                    returnType = result.TypeOperand;
                else if (arg.Parameter.Type is IArrayTypeSymbol array &&
                         SymbolEqualityComparer.Default.Equals(array.ElementType, lookup.TargetMethod.ContainingType) &&
                         MethodInvokeQueryEmitter.ExactTypes(arg.Value, compilation) is { } signature)
                    indices = signature;
                else
                    return null;
            }
        }

        var candidates = FindMatches(owner, name, "GetProperty", flags, compilation, ct, allowReferenced);
        if (candidates == null) return null;
        var exact = candidates.OfType<IPropertySymbol>().Where(p =>
            (returnType == null || SymbolEqualityComparer.Default.Equals(p.Type, returnType)) &&
            (indices == null || p.Parameters.Length == indices.Length && p.Parameters.All(parameter =>
                parameter.RefKind == RefKind.None && SymbolEqualityComparer.Default.Equals(parameter.Type, indices[parameter.Ordinal])))).Take(2).ToArray();
        return exact.Length == 1 ? exact[0] : null;
    }

    internal static bool TryReadLookup(IInvocationOperation call, out string name, out BindingFlags flags)
    {
        name = "";
        flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        var args = MemberAccessorsGenerator.InParameterOrder(call.Arguments);
        if (args.Length is not (1 or 2) || args[0].Value.ConstantValue is not { HasValue: true, Value: string literal } ||
            literal.Length == 0 || !literal.All(c => c == '_' || char.IsLetterOrDigit(c))) return false;
        if (args.Length == 2)
        {
            if (call.TargetMethod.Parameters[1].Type.ToDisplayString() != "System.Reflection.BindingFlags" ||
                args[1].Value.ConstantValue is not { HasValue: true, Value: int bits }) return false;
            flags = (BindingFlags)bits;
        }
        if ((flags & (BindingFlags.NonPublic | BindingFlags.IgnoreCase)) != 0) return false;
        name = literal;
        return true;
    }

    internal static List<ISymbol>? FindMatches(INamedTypeSymbol type, string name, string query, BindingFlags flags, Compilation compilation, CancellationToken ct, bool allowReferenced = false)
    {
        bool allowStruct = query is "GetField" or "GetProperty" or "GetMethod" or "GetEvent";
        var matches = new List<ISymbol>();
        for (var current = type; current != null; current = current.BaseType)
        {
            bool inherited = !SymbolEqualityComparer.Default.Equals(type, current);
            if (inherited && (flags & BindingFlags.DeclaredOnly) != 0) break;
            bool referenced = !SymbolEqualityComparer.Default.Equals(current.ContainingAssembly, compilation.Assembly);
            // A reference assembly describes its public contract. Only use it to select positive
            // matches for an existing descriptor, never to intercept a lookup with a negative result.
            bool publicContract = allowReferenced && referenced && current.TypeKind is TypeKind.Class or TypeKind.Struct &&
                !current.IsComImport && !current.HasUnsupportedMetadata;
            if (!publicContract && current.SpecialType != SpecialType.System_Object && !(allowStruct && current.SpecialType == SpecialType.System_ValueType) &&
                (!SymbolEqualityComparer.Default.Equals(current.ContainingAssembly, compilation.Assembly) || current.DeclaringSyntaxReferences.Length != 1 ||
                 current.DeclaringSyntaxReferences[0].GetSyntax(ct) is not TypeDeclarationSyntax declaration ||
                 !(declaration is ClassDeclarationSyntax || allowStruct && current.TypeKind == TypeKind.Struct && declaration is StructDeclarationSyntax or RecordDeclarationSyntax) ||
                 declaration.Modifiers.Any(Microsoft.CodeAnalysis.CSharp.SyntaxKind.PartialKeyword) ||
                 declaration.Members.Any(m => m is ExtensionBlockDeclarationSyntax))) return null;
            foreach (var member in current.GetMembers())
            {
                if (member.MetadataName != name || member.DeclaredAccessibility != Accessibility.Public ||
                    (flags & BindingFlags.Public) == 0 || (flags & (member.IsStatic ? BindingFlags.Static : BindingFlags.Instance)) == 0 ||
                    inherited && member.IsStatic && (flags & BindingFlags.FlattenHierarchy) == 0) continue;
                if (query switch { "GetMethod" => member is IMethodSymbol, "GetProperty" => member is IPropertySymbol,
                    "GetField" => member is IFieldSymbol, "GetEvent" => member is IEventSymbol, _ => false })
                    matches.Add(member);
            }
        }
        return matches;
    }

    private static string? StaticMethod(INamedTypeSymbol type, List<ISymbol> matches, Compilation compilation)
    {
        if (matches.Count != 1 || matches[0] is not IMethodSymbol { IsStatic: true, MethodKind: MethodKind.Ordinary } method ||
            !SymbolEqualityComparer.Default.Equals(method.ContainingType, type) || method.IsGenericMethod || method.IsVararg || method.IsConditional ||
            method.IsAbstract || method.IsVirtual || method.RefKind != RefKind.None || method.GetAttributes().Length != 0 ||
            !method.CanBeReferencedByName || type.GetMembers(method.Name).Length != 1 || method.Parameters.Length > 16 ||
            method.Parameters.Any(p => p.RefKind != RefKind.None || !MemberAccessorsGenerator.DispatchArgument(p.Type, compilation)) ||
            !method.ReturnsVoid && !MemberAccessorsGenerator.DispatchArgument(method.ReturnType, compilation)) return null;
        var types = method.Parameters.Select(p => TypePlanEmitter.AnnotatedName(p.Type)).ToList();
        if (!method.ReturnsVoid) types.Add(TypePlanEmitter.AnnotatedName(method.ReturnType));
        string arguments = types.Count == 0 ? "" : "<" + string.Join(", ", types) + ">";
        string callback = "global::System." + (method.ReturnsVoid ? "Action" : "Func") + arguments;
        return $"(({callback}){TypePlanEmitter.Name(type)}.@{method.Name}).Method";
    }
}
