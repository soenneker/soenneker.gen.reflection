using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ParameterQueryEmitter
{
    internal static string? Body(IInvocationOperation call, Compilation compilation, CancellationToken ct)
    {
        var method = call.TargetMethod;
        bool extension = method.Name is "GetParameterCount" or "GetParameterTypes" or "GetParameterType" or "GetParameterName" or "HasParameterTypes";
        IOperation? member = call.Instance;
        if (extension)
        {
            if (method.ContainingAssembly.Name != "Soenneker.Gen.Reflection.Runtime" ||
                !SymbolEqualityComparer.Default.Equals(method.ContainingType,
                    compilation.GetTypeByMetadataName("Soenneker.Gen.Reflection.GeneratedParameterExtensions"))) return null;
            member = call.Arguments.First(a => a.Parameter!.Ordinal == 0).Value;
            if (member is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion) member = conversion.Operand;
        }
        else if (!call.Arguments.IsEmpty || call.Parent is not IPropertyReferenceOperation
                 { Property.Name: "Length" or "LongLength", Property.ContainingType.SpecialType: SpecialType.System_Array })
            return null;

        if (MemberLookupOrigin.Find(member, compilation, ct) is not { Instance: not null } lookup)
            return null;
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        if (!SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type"))) return null;
        bool property = lookup.TargetMethod.Name == "GetProperty";
        string owner = property ? "System.Reflection.PropertyInfo" : "System.Reflection.MethodBase";
        if (!SymbolEqualityComparer.Default.Equals(extension ? method.Parameters[0].Type : method.ContainingType, framework.GetTypeByMetadataName(owner))) return null;

        string receiver = "this global::" + owner + " member";
        string signature = method.Name switch
        {
            "GetParameterCount" => $"int $method({receiver})",
            "GetParameterTypes" => $"global::System.Type[] $method({receiver})",
            "GetParameterName" => $"string? $method({receiver}, int position)",
            "GetParameterType" => $"global::System.Type $method({receiver}, int position)",
            "HasParameterTypes" => $"bool $method({receiver}, params global::System.Type[] types)",
            _ => $"global::System.Reflection.ParameterInfo[] $method({receiver})"
        };
        if (lookup.Instance is ITypeOfOperation { TypeOperand: INamedTypeSymbol literal })
        {
            string? result = Expression(lookup, literal, method.Name, compilation, ct);
            return result == null ? null : $"{signature} => member is null ? throw new global::System.NullReferenceException() : {result};";
        }

        string? branches = MemberLookupOrigin.DescriptorBranches(lookup, compilation, ct, "member", (type, guard) =>
            Expression(lookup, type, method.Name, compilation, ct) is { } result ? $"            if ({guard}) return {result};" : null);
        if (branches == null) return null;
        string extraArgument = method.Name is "GetParameterName" or "GetParameterType" ? ", position" : method.Name == "HasParameterTypes" ? ", types" : "";
        string fallback = extension ? $"global::Soenneker.Gen.Reflection.GeneratedParameterExtensions.{method.Name}(member!{extraArgument})" :
            $"member!.{method.Name}()";
        return $"{signature} {{\n{branches}\n            return {fallback}; }}";
    }

    private static string? Expression(IInvocationOperation lookup, INamedTypeSymbol type, string query, Compilation compilation, CancellationToken ct)
    {
        ISymbol? selected;
        if (lookup.TargetMethod.Name == "GetConstructor")
            selected = ConstructorInvokeQueryEmitter.FindConstructor(lookup, type, compilation, ct);
        else if (lookup.TargetMethod.Name == "GetProperty")
            selected = MemberLookupQueryEmitter.FindProperty(lookup, type, compilation, ct);
        else if (type.TypeKind == TypeKind.Delegate && lookup.TargetMethod.Name == "GetMethod" &&
                 MemberLookupQueryEmitter.TryReadLookup(lookup, out var name, out var flags) && name == "Invoke" &&
                 (flags & (BindingFlags.Public | BindingFlags.Instance)) == (BindingFlags.Public | BindingFlags.Instance))
            selected = type.DelegateInvokeMethod;
        else if (lookup.TargetMethod.Name == "GetMethod" &&
                 MemberLookupQueryEmitter.FindLookupMatches(lookup, type, compilation, ct) is { Count: 1 } matches)
            selected = matches[0];
        else return null;

        var parameters = selected switch { IMethodSymbol m => m.Parameters, IPropertySymbol p => p.Parameters, _ => default };
        if (parameters.IsDefault) return null;
        if (query is "GetParameters" or "GetIndexParameters")
        {
            // Only the length of this temporary array is observable.
            return parameters.Length == 0 ? "global::System.Array.Empty<global::System.Reflection.ParameterInfo>()" :
                $"new global::System.Reflection.ParameterInfo[{parameters.Length}]";
        }
        if (query == "GetParameterCount") return parameters.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (query == "GetParameterName")
        {
            // Reference assemblies can use different names from the implementation assembly.
            if (selected?.Locations.Any(l => l.IsInSource) != true) return null;
            string names = string.Join("", parameters.Select(p => $"{p.Ordinal} => {SymbolDisplay.FormatLiteral(p.Name, true)}, "));
            return $"position switch {{ {names}_ => throw new global::System.IndexOutOfRangeException() }}";
        }
        if (parameters.Any(p => !ReflectionSymbols.CanName(p.Type, compilation))) return null;
        string TypeExpression(IParameterSymbol p) =>
            $"typeof({TypePlanEmitter.Name(p.Type)})" + (p.RefKind == RefKind.None ? "" : ".MakeByRefType()");
        if (query == "GetParameterTypes")
        {
            return parameters.IsEmpty ? "global::System.Type.EmptyTypes" :
                $"new global::System.Type[] {{ {string.Join(", ", parameters.Select(TypeExpression))} }}";
        }
        if (query == "HasParameterTypes")
        {
            string comparison = string.Join("", parameters.Select(p => $" && object.ReferenceEquals(types[{p.Ordinal}], {TypeExpression(p)})"));
            return $"types is null ? throw new global::System.ArgumentNullException(nameof(types)) : types.Length == {parameters.Length}{comparison}";
        }
        string cases = string.Join("", parameters.Select(p =>
            $"{p.Ordinal} => {TypeExpression(p)}, "));
        return $"position switch {{ {cases}_ => throw new global::System.IndexOutOfRangeException() }}";
    }
}
