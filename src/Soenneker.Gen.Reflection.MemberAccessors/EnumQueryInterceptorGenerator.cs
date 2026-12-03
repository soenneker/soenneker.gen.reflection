using System;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class EnumQueryInterceptorGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var enabled = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.SoennekerReflectionInterceptTypeQueries", out var value) &&
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));

        EnumParseInterceptors.Register(context, enabled);

        var calls = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax invocation &&
            (invocation.Expression switch
            {
                MemberAccessExpressionSyntax { Expression: not BaseExpressionSyntax } access => access.Name.Identifier.ValueText,
                MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
                SimpleNameSyntax id => id.Identifier.ValueText,
                _ => null
            }) is "ToObject" or "GetNames" or "GetEnumNames" or "GetValues" or "GetEnumValues" or "GetValuesAsUnderlyingType" or
                "GetEnumValuesAsUnderlyingType" or "IsDefined" or "IsEnumDefined" or "GetName" or "GetEnumName" or "GetUnderlyingType" or "GetEnumUnderlyingType",
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static input => input.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var syntax = input.Left.Left;
                var compilation = input.Right;
                var model = compilation.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call)
                    return default;
                var target = call.TargetMethod;
                bool instance = !target.IsStatic;
                var owner = compilation.GetSpecialType(SpecialType.System_Enum);
                if (instance ? !SymbolEqualityComparer.Default.Equals(target.ContainingType, owner.ContainingAssembly.GetTypeByMetadataName("System.Type")) :
                    !SymbolEqualityComparer.Default.Equals(target.ContainingType, owner))
                    return default;
                bool boxing = target.Name == "ToObject";
                if (boxing && (instance || target.Parameters.Length != 2 || target.Parameters[1].Type.SpecialType is not
                    (SpecialType.System_Object or SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or
                     SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64)))
                    return default;
                bool generic = target.IsGenericMethod;
                var operand = generic ? null : instance ? call.Instance : call.Arguments.First(a => a.Parameter!.Ordinal == 0).Value;
                var literal = operand as ITypeOfOperation;
                if (boxing && literal?.TypeOperand is ITypeParameterSymbol) literal = null;
                if (target.Name is "GetUnderlyingType" or "GetEnumUnderlyingType" && literal != null)
                {
                    // Literal enum shapes are already handled by TypeQueryInterceptorGenerator.
                    if (literal.TypeOperand is not ITypeParameterSymbol) return default;
                    literal = null;
                }
                if (target.Name == "GetUnderlyingType" && TypeQueryInterceptorGenerator.StaticTypeQuery(call, model, ct) != null) return default;
                var type = (generic ? target.TypeArguments[0] : literal?.TypeOperand) as INamedTypeSymbol;
                bool open = generic && target.TypeArguments[0] is ITypeParameterSymbol;
                if (!open && (generic || literal != null) && !Supported(type, compilation))
                    return default;
                return (ValueType: boxing ? TypePlanEmitter.Name(target.Parameters[1].Type) : null, Name: target.Name, Instance: instance, Generic: generic, Type: type, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
            }).Where(static site => site.Attribute != null).Collect();

        var enums = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is TypeOfExpressionSyntax or EnumDeclarationSyntax,
            static (ctx, _) => ctx.Node)
            .Combine(enabled).Where(static input => input.Right).Combine(context.CompilationProvider)
            .Select(static (input, ct) =>
            {
                var node = input.Left.Left;
                var model = input.Right.GetSemanticModel(node.SyntaxTree);
                var type = node is EnumDeclarationSyntax declaration ? model.GetDeclaredSymbol(declaration, ct) :
                    model.GetTypeInfo(((TypeOfExpressionSyntax)node).Type, ct).Type as INamedTypeSymbol;
                return Supported(type, input.Right) ? type : null;
            }).Where(static type => type != null).Collect();

        context.RegisterSourceOutput(calls.Combine(enums), static (output, input) =>
        {
            if (input.Left.IsEmpty) return;
            var code = InterceptionEmitter.Begin("EnumQueries");
            var observed = input.Right.Concat(input.Left.Select(call => call.Type)).OfType<INamedTypeSymbol>()
                .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToArray();
            int index = 0;
            foreach (var group in input.Left.GroupBy(c => (c.Name, c.Instance, c.Generic, c.ValueType, Type: c.Type == null ? null : TypePlanEmitter.Name(c.Type))))
            {
                var (name, instance, generic, valueType, literal) = group.Key;
                var operation = name.Replace("Enum", "");
                bool boxing = operation == "ToObject";
                bool shape = operation == "GetUnderlyingType";
                bool withValue = boxing || operation is "IsDefined" or "GetName";
                string returns = operation switch { "ToObject" => "object", "IsDefined" => "bool", "GetName" => "string?", "GetNames" => "string[]", "GetUnderlyingType" => "global::System.Type", _ => "global::System.Array" };
                bool open = generic && literal == null;
                if (generic && operation == "GetValues") returns = (literal ?? "TEnum") + "[]";
                var candidates = literal == null ? observed : new[] { group.First().Type! };
                // The CLR shape query is already cheap. Reserve name-based dispatch for enum operations with more runtime work.
                if (shape && candidates.Length > 8) continue;
                var types = candidates.Select(type => (Type: type, Fields: shape || boxing ? Array.Empty<(string Name, ulong Bits)>() : EnumEmitter.Constants(type)))
                    // Alias ordering and the chosen name can depend on the runtime's enum sort.
                    .Where(item => (shape || withValue || item.Fields.Length != 0) &&
                        (operation is not ("GetNames" or "GetName") || !item.Fields.GroupBy(f => f.Bits).Any(g => g.Count() > 1)))
                    .ToArray();
                if (types.Length == 0) continue;
                foreach (var site in group)
                    code.AppendLine(site.Attribute);
                if (operation == "GetValues" && !generic && literal == null)
                    code.AppendLine("        [global::System.Diagnostics.CodeAnalysis.RequiresDynamicCode(\"Unknown enum arrays may require runtime code generation.\")]");
                string parameters = generic ? (withValue ? (literal ?? "TEnum") + " value" : "") :
                    (instance ? "this " : "") + "global::System.Type enumType" + (withValue ? ", " + (valueType ?? "object") + " value" : "");
                code.AppendLine($"        internal static {returns} Query{index++}{(open ? "<TEnum>" : "")}({parameters}){(open ? " where TEnum : struct, global::System.Enum" : "")} {{");
                if (open) code.AppendLine("            var enumType = typeof(TEnum);");
                bool byName = !generic && literal == null && types.Length > 8;
                if (byName)
                    code.AppendLine("            if (enumType?.GetType() == typeof(object).GetType()) switch (enumType.Name) {");
                foreach (var bucket in types.GroupBy(t => t.Type.MetadataName))
                {
                    if (byName) code.AppendLine($"            case {SymbolDisplay.FormatLiteral(bucket.Key, true)}:");
                    foreach (var (type, fields) in bucket)
                    {
                        string owner = TypePlanEmitter.Name(type);
                        if (literal == null)
                            code.AppendLine($"            if (object.ReferenceEquals(enumType, typeof({owner}))) {{");
                        string underlying = TypePlanEmitter.Name(type.EnumUnderlyingType!);
                        if (boxing && valueType == "object")
                            code.AppendLine($"                if (value is {underlying} number) return unchecked(({owner})number);");
                        else if (boxing)
                            code.AppendLine($"                return unchecked(({owner})value);");
                        else
                            AppendResult(code, operation, generic, open, owner, underlying, fields);
                        if (literal == null) code.AppendLine("            }");
                    }
                    if (byName) code.AppendLine("            break;");
                }
                if (byName) code.AppendLine("            }");
                if (literal == null || withValue && !generic && (!boxing || valueType == "object"))
                {
                    string original = open ? $"global::System.Enum.{name}<TEnum>({(withValue ? "value" : "")})" :
                        instance ? $"enumType!.{name}({(withValue ? "value" : "")})" :
                        $"global::System.Enum.{name}(enumType!{(withValue ? ", value" : "")})";
                    code.AppendLine($"            return {original};");
                }
                code.AppendLine("        }");
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedEnumQueryInterceptors.g.cs", code.ToString());
        });
    }

    private static void AppendResult(StringBuilder code, string operation, bool generic, bool open, string owner, string underlying,
        (string Name, ulong Bits)[] fields)
    {
        if (operation == "GetUnderlyingType")
            code.AppendLine($"                return typeof({underlying});");
        else if (operation is "IsDefined" or "GetName")
        {
            if (operation == "IsDefined" && !generic)
            {
                string names = string.Join(" or ", fields.Select(f => f.Name));
                code.AppendLine($"                if (value is string text) return {(fields.Length == 0 ? "false" : "text is " + names)};");
            }
            string cases = string.Join(" ", fields.GroupBy(f => f.Bits).Select(g =>
                $"{g.Key}UL => {(operation == "IsDefined" ? "true" : g.First().Name)},"));
            string guard = generic ? "" : $"if (value is {owner} || value is {underlying}) ";
            code.AppendLine($"                {guard}return unchecked((ulong)({underlying}){(open ? "(object)" : "")}value) switch {{ {cases} _ => {(operation == "IsDefined" ? "false" : "null")} }};");
        }
        else
        {
            string item = operation == "GetNames" ? "string" : operation == "GetValues" ? owner : underlying;
            var values = fields.Select(f => operation == "GetNames" ? f.Name : $"unchecked(({item}){f.Bits}UL)");
            code.AppendLine($"                return {(open && operation == "GetValues" ? "(TEnum[])(object)" : "")}new {item}[] {{ {string.Join(", ", values)} }};");
        }
    }

    internal static bool Supported(INamedTypeSymbol? type, Compilation compilation) =>
        type?.EnumUnderlyingType?.SpecialType is SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or
            SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 &&
        ReflectionSymbols.CanName(type, compilation);
}
