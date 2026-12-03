using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class TypeQueryInterceptorGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptTypeQueries", out var value) &&
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));

        InvokeMemberInterceptors.Register(context, enabled);
        var sites = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression: SimpleNameSyntax { Identifier.ValueText: "GetCustomAttribute" or "GetCustomAttributes" or "IsDefined" or "GetUnderlyingType" or "GetTypeCode" } or
                MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetCustomAttribute" or "GetCustomAttributes" or "IsDefined" or "GetUnderlyingType" or "GetTypeCode" } or MemberAccessExpressionSyntax
                { Name.Identifier.ValueText: "GetConstructors" or "GetFields" or "GetProperties" or "GetEvents" or "GetMethods" or "MakeArrayType" or "GetEnumUnderlyingType" or "GetInterfaces" or "GetGenericArguments" or "GetGenericTypeDefinition" or "GetElementType" or "GetArrayRank" or "IsInstanceOfType" or "IsAssignableFrom" or "IsAssignableTo" or "IsSubclassOf" or "GetNestedType" or "GetNestedTypes" or "GetMethod" or "GetProperty" or "GetField" or "GetEvent" or "GetParameters" or "GetIndexParameters" or "GetParameterCount" or "GetParameterTypes" or "GetParameterType" or "GetParameterName" or "HasParameterTypes" or "GetValue" or "SetValue" or "Invoke" or "AddEventHandler" or "RemoveEventHandler" }
                or MemberAccessExpressionSyntax { Expression: not BaseExpressionSyntax, Name.Identifier.ValueText: "GetInterface" }
                or MemberBindingExpressionSyntax { Name.Identifier.ValueText: "GetInterface" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var syntax = input.Left.Left;
                var compilation = input.Right;
                var model = compilation.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call) return default;
                if (call.TargetMethod.Name is "AddEventHandler" or "RemoveEventHandler")
                {
                    var handler = EventHandlerQueryEmitter.Body(call, compilation, ct);
                    return handler == null ? default : (Body: handler, MethodAttribute: (string?)null, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
                }
                if (call.TargetMethod.Name == "Invoke")
                {
                    var invoke = call.TargetMethod.ContainingType.MetadataName == "ConstructorInfo"
                        ? ConstructorInvokeQueryEmitter.Body(call, compilation, ct) : MethodInvokeQueryEmitter.Body(call, compilation, ct);
                    return invoke == null ? default : (Body: invoke, MethodAttribute: (string?)null, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
                }
                if (call.TargetMethod.Name is "GetValue" or "SetValue")
                {
                    var access = call.TargetMethod.ContainingType.MetadataName switch
                    {
                        "FieldInfo" => FieldValueQueryEmitter.Body(call, compilation, ct),
                        "PropertyInfo" => PropertyValueQueryEmitter.Body(call, compilation, ct),
                        _ => null
                    };
                    return access == null ? default : (Body: access, MethodAttribute: (string?)null, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
                }
                if (call.TargetMethod.Name is "GetParameters" or "GetIndexParameters" or "GetParameterCount" or "GetParameterTypes" or "GetParameterType" or "GetParameterName" or "HasParameterTypes")
                {
                    var count = ParameterQueryEmitter.Body(call, compilation, ct);
                    return count == null ? default : (Body: count, MethodAttribute: (string?)null, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
                }
                if (call.TargetMethod.Name is "GetCustomAttribute" or "GetCustomAttributes")
                {
                    var read = AttributeReadEmitter.Body(call, model, ct);
                    return read == null ? default : (Body: read, MethodAttribute: (string?)null, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
                }
                if (call.TargetMethod.Name == "IsDefined")
                {
                    var presence = AttributePresenceEmitter.Body(call, model, ct);
                    return presence == null ? default : (Body: presence, MethodAttribute: (string?)null, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
                }
                if (call.TargetMethod.Name is "GetUnderlyingType" or "GetTypeCode")
                {
                    var classification = StaticTypeQuery(call, model, ct);
                    return classification == null ? default : (Body: classification, MethodAttribute: (string?)null, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
                }
                if (call.Instance == null ||
                    !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType,
                        compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly.GetTypeByMetadataName("System.Type")))
                    return default;

                string? body;
                if (call.TargetMethod.Name is "GetConstructors" or "GetFields" or "GetProperties" or "GetEvents" or "GetMethods")
                    body = MemberEnumerationQueryEmitter.Body(call, model, ct);
                else if (call.TargetMethod.Name is "GetMethod" or "GetProperty" or "GetField" or "GetEvent")
                    body = MemberLookupQueryEmitter.Body(call, model, ct);
                else if (call.TargetMethod.Name == "GetInterface")
                    body = InterfaceQueryEmitter.Body(call, model, ct);
                else if (call.TargetMethod.Name is "GetNestedType" or "GetNestedTypes")
                    body = NestedTypeQueryEmitter.Body(call, model, ct);
                else if (call.TargetMethod.Name is "IsAssignableFrom" or "IsAssignableTo" or "IsSubclassOf")
                    body = TypeRelationshipEmitter.Body(call, model, ct);
                else if (call.Instance is ITypeOfOperation receiver)
                    body = ReflectionSymbols.CanName(receiver.TypeOperand, compilation) ? Body(call, receiver.TypeOperand, compilation) : null;
                else
                    body = InferredBody(call, RuntimeTypeCandidates.Find(call.Instance, model, ct), compilation);
                string? methodAttribute = call.TargetMethod.Name switch
                {
                    "GetInterface" => "[return: global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.Interfaces)]",
                    "MakeArrayType" when call.Instance is not ITypeOfOperation && call.TargetMethod.GetAttributes().Any(a =>
                        a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.RequiresDynamicCodeAttribute") =>
                        "[global::System.Diagnostics.CodeAnalysis.RequiresDynamicCode(\"Unobserved array types use runtime construction.\")]",
                    _ => null
                };
                return body == null ? default : (Body: body, MethodAttribute: methodAttribute, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
            }).Where(static site => site.Attribute != null).Collect();

        context.RegisterSourceOutput(sites, static (output, calls) =>
        {
            if (calls.IsEmpty) return;
            var code = InterceptionEmitter.Begin("TypeQueries");
            int index = 0;
            foreach (var group in calls.GroupBy(c => c.Body!))
            {
                foreach (var call in group)
                    code.AppendLine(call.Attribute);
                if (group.First().MethodAttribute is { } attribute)
                    code.AppendLine(attribute);
                code.Append("        internal static ").AppendLine(group.Key.Replace("$method", "Query" + index++));
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedTypeQueryInterceptors.g.cs", code.ToString());
        });
    }

    internal static string? StaticTypeQuery(IInvocationOperation call, SemanticModel model, System.Threading.CancellationToken ct)
    {
        var method = call.TargetMethod;
        if (!method.IsStatic || call.Arguments.Length != 1) return null;
        var compilation = model.Compilation;
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        var owner = method.ContainingType;
        bool typeCode = method.Name == "GetTypeCode" && SymbolEqualityComparer.Default.Equals(owner, framework.GetTypeByMetadataName("System.Type"));
        bool nullable = method.Name == "GetUnderlyingType" && SymbolEqualityComparer.Default.Equals(owner, framework.GetTypeByMetadataName("System.Nullable"));
        bool enumType = method.Name == "GetUnderlyingType" && SymbolEqualityComparer.Default.Equals(owner, framework.GetTypeByMetadataName("System.Enum"));
        if (!typeCode && !nullable && !enumType) return null;

        string signature = typeCode ? "global::System.TypeCode $method(global::System.Type? type)" :
            nullable ? "global::System.Type? $method(global::System.Type type)" : "global::System.Type $method(global::System.Type type)";
        var argument = call.Arguments[0].Value;
        if (argument is ITypeOfOperation literal)
            return Expression(literal.TypeOperand) is { } result ? signature + " => " + result + ";" : null;

        var branches = new StringBuilder();
        int count = 0;
        foreach (var candidate in RuntimeTypeCandidates.Find(argument, model, ct))
        {
            if (!ReflectionSymbols.CanName(candidate, compilation) || Expression(candidate) is not { } result) continue;
            if (++count > 8) return null;
            branches.AppendLine($"            if (object.ReferenceEquals(type, {TypeOf(candidate)})) return {result};");
        }
        if (count == 0) return null;
        return signature + " {\n" + branches + $"            return {TypePlanEmitter.Name(owner)}.{method.Name}(type); }}";

        string? Expression(ITypeSymbol type)
        {
            if (type.TypeKind is TypeKind.Error or TypeKind.TypeParameter) return null;
            if (typeCode) return $"global::System.TypeCode.{ShapeEmitter.TypeCodeName(type)}";
            var named = type as INamedTypeSymbol;
            if (!nullable) return named?.EnumUnderlyingType is { } underlying ? TypeOf(underlying) : null;
            if (named is not { IsUnboundGenericType: false, OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }) return "null";
            return ReflectionSymbols.CanName(named.TypeArguments[0], compilation) ? TypeOf(named.TypeArguments[0]) : null;
        }
    }

    private static string? Body(IInvocationOperation call, ITypeSymbol type, Compilation compilation)
    {
        var expression = ShapeExpression(call, type, compilation);
        if (expression != null)
            return ShapeSignature(call) + " => " + expression + ";";

        return null;
    }

    private static string? InferredBody(IInvocationOperation call, IEnumerable<ITypeSymbol> candidates, Compilation compilation)
    {
        string name = call.TargetMethod.Name;
        var branches = new StringBuilder();
        int count = 0;
        foreach (var type in candidates)
        {
            if (!ReflectionSymbols.CanName(type, compilation) || ShapeExpression(call, type, compilation) is not { } expression) continue;
            if (++count > 8) return null;
            branches.AppendLine($"            if (object.ReferenceEquals(receiver, {TypeOf(type)})) return {expression};");
        }
        if (count == 0) return null;
        string arguments = name == "IsInstanceOfType" ? "value" : name == "MakeArrayType" && !call.Arguments.IsEmpty ? "rank" : "";
        return ShapeSignature(call) + " {\n" + branches + $"            return receiver.{name}({arguments}); }}";
    }

    private static string ShapeSignature(IInvocationOperation call) => call.TargetMethod.Name switch
    {
        "MakeArrayType" when !call.Arguments.IsEmpty => "global::System.Type $method(this global::System.Type receiver, int rank)",
        "GetInterfaces" => "global::System.Type[] $method([global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.Interfaces)] this global::System.Type receiver)",
        "GetGenericArguments" => "global::System.Type[] $method(this global::System.Type receiver)",
        "GetArrayRank" => "int $method(this global::System.Type receiver)",
        "GetElementType" => "global::System.Type? $method(this global::System.Type receiver)",
        "IsInstanceOfType" => "bool $method(this global::System.Type receiver, object? value)",
        _ => "global::System.Type $method(this global::System.Type receiver)"
    };

    private static string? ShapeExpression(IInvocationOperation call, ITypeSymbol type, Compilation compilation)
    {
        var named = type as INamedTypeSymbol;
        switch (call.TargetMethod.Name)
        {
            case "MakeArrayType" when !type.IsRefLikeType && named?.IsStatic != true && type.SpecialType != SpecialType.System_Void:
                if (call.Arguments.IsEmpty)
                    return TypeOf(compilation.CreateArrayTypeSymbol(type));
                // The explicit rank-one overload returns a non-vector array, which C# cannot name.
                return call.Arguments[0].Value.ConstantValue is { HasValue: true, Value: int rank } && rank is >= 2 and <= 32
                    ? TypeOf(compilation.CreateArrayTypeSymbol(type, rank)) : null;
            case "GetInterfaces" when named != null:
                return InterfaceQueryEmitter.Interfaces(call, named, compilation);
            case "GetGenericArguments":
                var args = new List<ITypeSymbol>();
                for (var current = named; current != null; current = current.ContainingType)
                    args.InsertRange(0, current.TypeArguments);
                return args.Count == 0 ? "global::System.Type.EmptyTypes" :
                    "new global::System.Type[] { " + string.Join(", ", args.Select(TypeOf)) + " }";
            case "GetGenericTypeDefinition" when named?.IsGenericType == true:
                return TypeOf(named.ConstructUnboundGenericType());
            case "GetElementType":
                return type is IArrayTypeSymbol array ? TypeOf(array.ElementType) : "null";
            case "GetArrayRank" when type is IArrayTypeSymbol ranked:
                return ranked.Rank.ToString(System.Globalization.CultureInfo.InvariantCulture);
            case "GetEnumUnderlyingType" when named?.EnumUnderlyingType is { } underlying:
                return TypeOf(underlying);
            case "IsInstanceOfType" when type.SpecialType != SpecialType.System_Void && !type.IsRefLikeType && named?.IsStatic != true:
                var test = named?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ? named.TypeArguments[0] : type;
                return $"value is {TypePlanEmitter.Name(test)}";
            default:
                return null;
        }
    }

    private static string TypeOf(ITypeSymbol type) => $"typeof({TypePlanEmitter.Name(type)})";
}
