using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class AttributePresenceEmitter
{
    internal static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        var compilation = model.Compilation;
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        var method = call.TargetMethod;
        var attribute = framework.GetTypeByMetadataName("System.Attribute");
        var member = framework.GetTypeByMetadataName("System.Reflection.MemberInfo");
        var extensions = framework.GetTypeByMetadataName("System.Reflection.CustomAttributeExtensions");
        bool instance = !method.IsStatic;
        bool extension = SymbolEqualityComparer.Default.Equals(method.ContainingType, extensions);
        if ((!extension && !SymbolEqualityComparer.Default.Equals(method.ContainingType, instance ? member : attribute)) ||
            (!instance && !SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, member)))
            return null;

        var args = MemberAccessorsGenerator.InParameterOrder(call.Arguments);
        var subject = instance ? call.Instance : args[0].Value;
        if (subject is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion)
            subject = conversion.Operand;
        var filterOperand = args[instance ? 0 : 1].Value;
        var filters = RuntimeTypeCandidates.Find(filterOperand, model, ct).OfType<INamedTypeSymbol>()
            .Where(t => !t.IsGenericType && SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, compilation.Assembly) &&
                        DerivesFrom(t, attribute) && (filterOperand is ITypeOfOperation || ReflectionSymbols.CanName(t, compilation)))
            .Take(9).ToArray();
        if (filters.Length is 0 or > 8) return null;

        bool hasFlag = method.Parameters.Last().Type.SpecialType == SpecialType.System_Boolean;
        var flag = hasFlag ? args[args.Length - 1].Value.ConstantValue : default;
        bool? fixedFlag = hasFlag ? (flag.HasValue ? flag.Value as bool? : null) : true;
        string signature = "bool $method(" + (instance || extension ? "this " : "") + "global::System.Reflection.MemberInfo element, global::System.Type attributeType" +
                           (hasFlag ? ", bool inherit" : "") + ")";
        bool fixedSubject = subject is ITypeOfOperation;
        bool fixedFilter = filterOperand is ITypeOfOperation;
        var branches = new StringBuilder();
        int count = 0;
        foreach (var candidate in RuntimeTypeCandidates.Find(subject, model, ct).OfType<INamedTypeSymbol>())
        {
            if (!fixedSubject && !ReflectionSymbols.CanName(candidate, compilation)) continue;
            string subjectGuard = fixedSubject ? "" : $"object.ReferenceEquals(element, typeof({TypePlanEmitter.Name(candidate)}))";
            foreach (var filter in filters)
            {
                if (Result(candidate, filter) is not { } answer) continue;
                if (fixedSubject && fixedFilter) return signature + " => " + answer + ";";
                if (++count > 8) return null;
                string filterGuard = fixedFilter ? "" : $"object.ReferenceEquals(attributeType, typeof({TypePlanEmitter.Name(filter)}))";
                string guard = fixedSubject ? filterGuard : fixedFilter ? subjectGuard : subjectGuard + " && " + filterGuard;
                branches.AppendLine($"            if ({guard}) return {answer};");
            }
        }
        if (count == 0) return null;
        string fallback = instance ? "element.IsDefined(attributeType" :
            TypePlanEmitter.Name(method.ContainingType) + ".IsDefined(element, attributeType";
        return signature + " {\n" + branches + "            return " + fallback + (hasFlag ? ", inherit" : "") + "); }";

        string? Result(INamedTypeSymbol target, INamedTypeSymbol filter)
        {
            var direct = Presence(target.OriginalDefinition, filter, compilation, false);
            var inherited = fixedFlag == false ? direct : Presence(target.OriginalDefinition, filter, compilation, true);
            return fixedFlag == true ? Literal(inherited) : fixedFlag == false ? Literal(direct) :
                direct == inherited ? Literal(direct) : direct == false && inherited == true ? "inherit" : null;
        }
    }

    private static string? Literal(bool? value) => value.HasValue ? value.Value ? "true" : "false" : null;

    private static bool? Presence(INamedTypeSymbol target, INamedTypeSymbol filter, Compilation compilation, bool inherit)
    {
        bool unknown = false;
        for (var current = target; current != null; current = inherit ? current.BaseType : null)
        {
            if (!SymbolEqualityComparer.Default.Equals(current.ContainingAssembly, compilation.Assembly))
            {
                // Reference assemblies may omit attributes. Core base classes cannot reference a consumer attribute.
                unknown |= current.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType or SpecialType.System_Enum or SpecialType.System_MulticastDelegate or SpecialType.System_Delegate);
                break;
            }
            unknown |= IsPartial(current);
            foreach (var applied in current.GetAttributes())
            {
                var type = applied.AttributeClass;
                if (type == null || type.TypeKind == TypeKind.Error)
                {
                    // Another generator can supply the unresolved attribute class.
                    unknown = true;
                    continue;
                }
                if (!DerivesFrom(type, filter)) continue;
                // A conditional application may have been omitted at its declaration site.
                if (HasConditionalUsage(type))
                {
                    unknown = true;
                    continue;
                }
                if (SymbolEqualityComparer.Default.Equals(current, target) || AttributeInheritance.GetUsage(type).Inherited) return true;
            }
        }
        return unknown ? null : false;
    }

    internal static bool IsPartial(INamedTypeSymbol type) => type.DeclaringSyntaxReferences.Any(r =>
        r.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));

    internal static bool HasConditionalUsage(INamedTypeSymbol type)
    {
        for (var current = type; current != null; current = current.BaseType)
            if (IsPartial(current) || current.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.ConditionalAttribute"))
                return true;
        return false;
    }

    internal static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol? ancestor)
    {
        for (var current = type; current != null; current = current.BaseType)
            if (SymbolEqualityComparer.Default.Equals(current, ancestor)) return true;
        return false;
    }
}
