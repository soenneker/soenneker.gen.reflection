using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class AttributeReadEmitter
{
    internal static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        var compilation = model.Compilation;
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        var method = call.TargetMethod;
        if (!SymbolEqualityComparer.Default.Equals(method.ContainingType, framework.GetTypeByMetadataName("System.Reflection.CustomAttributeExtensions")) ||
            method.TypeArguments.Length != 1 || method.TypeArguments[0] is not INamedTypeSymbol filter) return null;
        var receiverType = method.Parameters[0].Type;
        bool parameter = SymbolEqualityComparer.Default.Equals(receiverType, framework.GetTypeByMetadataName("System.Reflection.ParameterInfo"));
        if (!parameter && !SymbolEqualityComparer.Default.Equals(receiverType, framework.GetTypeByMetadataName("System.Reflection.MemberInfo")) ||
            !SymbolEqualityComparer.Default.Equals(filter.ContainingAssembly, compilation.Assembly) ||
            !ReflectionSymbols.CanName(filter, compilation) || !filter.IsSealed || AttributePresenceEmitter.HasConditionalUsage(filter))
            return null;

        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        bool hasFlag = args.Length == 2;
        bool? inherit = !hasFlag ? true : args[1].Value.ConstantValue is { HasValue: true, Value: bool flag } ? flag : null;
        var subject = args[0].Value;
        if (subject is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion) subject = conversion.Operand;

        string attribute = TypePlanEmitter.Name(filter);
        bool many = method.Name == "GetCustomAttributes";
        string resultType = many ? $"global::System.Collections.Generic.IEnumerable<{attribute}>" : attribute + "?";
        string signature = $"{resultType} $method(this {TypePlanEmitter.Name(receiverType)} element" + (hasFlag ? ", bool inherit)" : ")");
        string fallback = $"global::System.Reflection.CustomAttributeExtensions.{method.Name}<{attribute}>(element!" + (hasFlag ? ", inherit)" : ")");
        var dynamicCode = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.RuntimeFeature")?
            .GetMembers("IsDynamicCodeCompiled").OfType<IPropertySymbol>().Any(p => p.IsStatic) == true;
        int ordinal = -1;
        bool returnParameter = false;
        if (parameter && subject is IPropertyReferenceOperation { Property.Name: "ReturnParameter" } property &&
            SymbolEqualityComparer.Default.Equals(property.Property.ContainingType, framework.GetTypeByMetadataName("System.Reflection.MethodInfo")))
        {
            returnParameter = true;
            subject = property.Instance;
        }
        else if (parameter)
        {
            if (subject is not IArrayElementReferenceOperation { ArrayReference: IInvocationOperation parameters } item ||
                parameters.TargetMethod.Name != "GetParameters" || parameters.Arguments.Length != 0 ||
                !SymbolEqualityComparer.Default.Equals(parameters.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Reflection.MethodBase")) ||
                item.Indices.Length != 1 || item.Indices[0].ConstantValue is not { HasValue: true, Value: int index } || index < 0) return null;
            ordinal = index;
            subject = parameters.Instance;
        }

        var lookup = MemberLookupOrigin.Find(subject, compilation, ct);
        if (lookup is { TargetMethod.Name: "GetConstructor", Instance: ITypeOfOperation { TypeOperand: INamedTypeSymbol constructed } } &&
            SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type")) &&
            ConstructorInvokeQueryEmitter.FindConstructor(lookup, constructed, compilation, ct) is { } constructor)
        {
            if (returnParameter || ordinal >= constructor.Parameters.Length) return null;
            var value = Value(parameter ? constructor.Parameters[ordinal] : constructor);
            return value == null ? null : signature + $" => element is null ? {fallback} : ({value});";
        }
        if (lookup is { Instance: ITypeOfOperation { TypeOperand: INamedTypeSymbol owner } } &&
            lookup.TargetMethod.Name is "GetField" or "GetProperty" or "GetMethod" or "GetEvent" &&
            SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type")) &&
            MemberLookupQueryEmitter.FindLookupMatches(lookup, owner, compilation, ct) is { Count: > 0 } members)
        {
            // A single override chain resolves to its most derived declaration. Leave overload and hiding rules to the CLR.
            var chain = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            for (ISymbol? current = members[0]; current != null; current = AttributeInheritance.Parent(current))
                chain.Add(current);
            if (!members.All(chain.Contains)) return null;
            var selected = members[0];
            if (parameter)
            {
                if (selected is not IMethodSymbol selectedMethod || ordinal >= selectedMethod.Parameters.Length ||
                    inherit != false && selectedMethod.IsOverride) return null;
                if (!returnParameter) selected = selectedMethod.Parameters[ordinal];
            }
            var value = Value(selected);
            return value == null ? null : signature + $" => element is null ? {fallback} : ({value});";
        }

        if (parameter) return null;
        var branches = new List<string>();
        foreach (var target in RuntimeTypeCandidates.Find(subject, model, ct).OfType<INamedTypeSymbol>())
        {
            var value = Value(target);
            if (value == null) continue;
            if (subject is ITypeOfOperation) return signature + " => " + value + ";";
            if (!ReflectionSymbols.CanName(target, compilation)) continue;
            branches.Add($"            if (object.ReferenceEquals(element, typeof({TypePlanEmitter.Name(target)}))) return {value};");
            if (branches.Count > 8) return null;
        }
        return branches.Count == 0 ? null : signature + " {\n" + string.Join("\n", branches) +
            $"\n            return {fallback}; }}";

        string? Value(ISymbol target)
        {
            string? value = Read(target, filter, compilation, inherit ?? false, many, fallback, returnParameter);
            if (inherit == null && value != null)
            {
                var inherited = Read(target, filter, compilation, true, many, fallback, returnParameter);
                if (inherited == null) return null;
                if (inherited != value) value = $"inherit ? {inherited} : {value}";
            }
            if (value == null || value == fallback) return null;
            // Native AOT wraps attribute constructor exceptions. The CLR call preserves its activation behavior.
            if (value != "null")
            {
                if (!dynamicCode) return null;
                value = $"global::System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled ? ({value}) : {fallback}";
            }
            return value;
        }
    }

    private static string? Read(ISymbol target, INamedTypeSymbol filter, Compilation compilation, bool inherit, bool many, string fallback, bool returnParameter)
    {
        var usage = AttributeInheritance.GetUsage(filter);
        if (inherit && target is IPropertySymbol or IEventSymbol && AttributeInheritance.Parent(target) != null &&
            (!usage.Inherited || !usage.Multiple)) return null;
        bool examineBases = inherit && usage.Inherited;
        var matches = new List<string>();
        for (var declaration = target; declaration != null; declaration = examineBases ? AttributeInheritance.Parent(declaration) : null)
        {
            if (declaration is INamedTypeSymbol { SpecialType: SpecialType.System_Object }) break;
            var type = declaration as INamedTypeSymbol ?? declaration.ContainingType;
            if (type == null || declaration is IMethodSymbol { IsPartialDefinition: true }) return null;
            if (!SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) ||
                type.TypeKind == TypeKind.Error || AttributePresenceEmitter.IsPartial(type)) return null;
            var attributes = returnParameter && declaration is IMethodSymbol method ? method.GetReturnTypeAttributes() : declaration.GetAttributes();
            foreach (var data in attributes)
            {
                if (data.AttributeClass == null || data.AttributeClass.TypeKind == TypeKind.Error) return null;
                if (!SymbolEqualityComparer.Default.Equals(data.AttributeClass, filter)) continue;
                if (!many && matches.Count != 0) return null;
                var expression = Construct(data, filter, compilation);
                if (expression == null) return null;
                matches.Add(expression);
            }
            if (matches.Count != 0 && !usage.Multiple) break;
        }

        if (!many) return matches.Count == 0 ? "null" : matches[0];
        // Reflection exposes its own shared empty array. Preserve its identity on a miss.
        return matches.Count == 0 ? fallback : $"new {TypePlanEmitter.Name(filter)}[] {{ {string.Join(", ", matches)} }}";
    }

    private static string? Construct(AttributeData match, INamedTypeSymbol filter, Compilation compilation)
    {
        if (match.AttributeConstructor is not { } ctor || ReflectionSymbols.IsObsolete(ctor) ||
            !compilation.IsSymbolAccessibleWithin(ctor, compilation.Assembly) || match.ConstructorArguments.Length != ctor.Parameters.Length)
            return null;
        for (var type = filter; type != null; type = type.BaseType)
            if (type.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true })) return null;

        var arguments = new List<string>();
        for (int i = 0; i < ctor.Parameters.Length; i++)
        {
            if (!ReflectionSymbols.CanName(ctor.Parameters[i].Type, compilation) ||
                AttributeDataEmitter.Expression(match.ConstructorArguments[i], compilation) is not { } expression) return null;
            arguments.Add($"({TypePlanEmitter.Name(ctor.Parameters[i].Type)})({expression})!");
        }
        string creation = $"new {TypePlanEmitter.Name(filter)}({string.Join(", ", arguments)})";
        if (match.NamedArguments.Length == 0) return creation;
        var assignments = new List<string>();
        foreach (var argument in match.NamedArguments)
        {
            var member = filter.GetMembers(argument.Key).FirstOrDefault();
            if (member == null || member.IsStatic || member.DeclaredAccessibility != Accessibility.Public || ReflectionSymbols.IsObsolete(member))
                return null;
            // User-defined setters can throw. Reflection reports these failures differently from a direct assignment.
            bool writable = member is IFieldSymbol { IsReadOnly: false, IsConst: false } ||
                member is IPropertySymbol { SetMethod: { DeclaredAccessibility: Accessibility.Public } setter } &&
                !ReflectionSymbols.IsObsolete(setter) && setter.DeclaringSyntaxReferences.Length == 1 &&
                setter.DeclaringSyntaxReferences[0].GetSyntax() is AccessorDeclarationSyntax { Body: null, ExpressionBody: null } &&
                !setter.IsExtern && !setter.IsAbstract;
            if (!writable || AttributeDataEmitter.Expression(argument.Value, compilation) is not { } expression) return null;
            assignments.Add($"@{argument.Key} = {expression}!");
        }
        return creation + " { " + string.Join(", ", assignments) + " }";
    }
}
