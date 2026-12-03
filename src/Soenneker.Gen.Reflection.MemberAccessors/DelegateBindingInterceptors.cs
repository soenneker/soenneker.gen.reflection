using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class DelegateBindingInterceptors
{
    internal static void Register(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<bool> enabled)
    {
        var sites = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax
            { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CreateDelegate" } or SimpleNameSyntax { Identifier.ValueText: "CreateDelegate" } },
            static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (item, ct) =>
            {
                var syntax = item.Left.Left;
                var model = item.Right.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call ||
                    call.TargetMethod.ContainingType.SpecialType != SpecialType.System_Delegate || call.Arguments.Length < 3 ||
                    call.TargetMethod.Parameters[2].Type.SpecialType != SpecialType.System_String)
                    return default;
                string? body = Body(call, model, ct);
                return body == null ? default : (Body: body, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
            }).Where(static site => site.Attribute != null).Collect();

        context.RegisterSourceOutput(sites, static (output, calls) =>
        {
            if (calls.IsEmpty) return;
            var code = InterceptionEmitter.Begin("DelegateBindings");
            int index = 0;
            foreach (var group in calls.GroupBy(site => site.Body!))
            {
                foreach (var site in group) code.AppendLine(site.Attribute);
                code.AppendLine(group.Key.Replace("$method", "Bind" + index++));
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedDelegateBindingInterceptors.g.cs", code.ToString());
        });
    }

    private static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        if (args[2].Value.ConstantValue is not { HasValue: true, Value: string name }) return null;
        bool ignoreCase = args.Length >= 4;
        if (ignoreCase && args[3].Value.ConstantValue is { HasValue: true, Value: true }) return null;
        bool variableCase = ignoreCase && !args[3].Value.ConstantValue.HasValue;
        bool staticTarget = call.TargetMethod.Parameters[1].Type.SpecialType != SpecialType.System_Object;
        var target = args[1].Value;
        while (target is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion)
            target = conversion.Operand;
        var owners = staticTarget ? RuntimeTypeCandidates.Find(target, model, ct).OfType<INamedTypeSymbol>() :
            target.Type is INamedTypeSymbol owner ? new[] { owner } : Enumerable.Empty<INamedTypeSymbol>();
        var delegates = RuntimeTypeCandidates.Find(args[0].Value, model, ct).OfType<INamedTypeSymbol>()
            .Where(t => t.TypeKind == TypeKind.Delegate && ReflectionSymbols.CanName(t, model.Compilation)).ToArray();
        var branches = new StringBuilder();
        bool fallback = true;
        int count = 0;
        foreach (var type in owners)
        {
            if (type.TypeKind != TypeKind.Class || !ReflectionSymbols.CanName(type, model.Compilation) ||
                !type.Locations.Any(l => l.IsInSource) || type.DeclaringSyntaxReferences.Any(r =>
                    r.GetSyntax() is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword))) continue;
            var members = type.GetMembers(name).OfType<IMethodSymbol>().Where(m => m.IsStatic == staticTarget).ToArray();
            string ownerName = TypePlanEmitter.Name(type);
            foreach (var callback in delegates)
            {
                var signature = callback.DelegateInvokeMethod!;
                var method = SelectMethod(members, signature, model.Compilation);
                if (method == null) continue;
                if (method.MethodKind != MethodKind.Ordinary || method.IsConditional || method.IsVararg || method.IsGenericMethod ||
                    (!method.ReturnsVoid && !ReflectionSymbols.CanName(method.ReturnType, model.Compilation)) ||
                    method.Parameters.Any(p => !ReflectionSymbols.CanName(p.Type, model.Compilation)) ||
                    !method.CanBeReferencedByName || method.GetAttributes().Length != 0 ||
                    !model.Compilation.IsSymbolAccessibleWithin(method, model.Compilation.Assembly)) continue;
                if (++count > 8) return null;
                var guards = new List<string>();
                if (variableCase) guards.Add("!ignoreCase");
                string delegateName = TypePlanEmitter.Name(callback);
                if (args[0].Value is not ITypeOfOperation)
                    guards.Add($"object.ReferenceEquals(type, typeof({delegateName}))");
                if (staticTarget && target is not ITypeOfOperation)
                    guards.Add($"object.ReferenceEquals(target, typeof({ownerName}))");
                if (!staticTarget && !type.IsSealed && target is not IObjectCreationOperation)
                    guards.Add($"target?.GetType() == typeof({ownerName})");
                branches.Append("            ");
                if (guards.Count != 0)
                    branches.Append("if (").Append(string.Join(" && ", guards)).Append(") ");
                else fallback = false;
                var receiver = staticTarget ? ownerName :
                    $"(({ownerName})(target ?? throw new global::System.ArgumentNullException(nameof(target))))";
                branches.AppendLine($"return new {delegateName}({receiver}.@{name});");
            }
        }
        if (count == 0) return null;
        string targetParameter = staticTarget ? "global::System.Type target" : "object target";
        var preservation = call.TargetMethod.Parameters[1].GetAttributes().FirstOrDefault(a =>
            a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembersAttribute");
        if (preservation?.ConstructorArguments.FirstOrDefault().Value is int membersToPreserve)
            targetParameter = $"[global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers((global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes){membersToPreserve})] " + targetParameter;
        string annotation = !staticTarget && fallback ? "        [global::System.Diagnostics.CodeAnalysis.RequiresUnreferencedCode(\"Unknown targets use runtime method lookup.\")]\n" : "";
        string parameters = "global::System.Type type, " + targetParameter + ", string method" + (ignoreCase ? ", bool ignoreCase" : "") +
                            (args.Length == 5 ? ", bool throwOnBindFailure" : "");
        if (fallback)
            branches.AppendLine("            return global::System.Delegate.CreateDelegate(type, target!, method" +
                                (ignoreCase ? ", ignoreCase" : "") + (args.Length == 5 ? ", throwOnBindFailure" : "") + ");");
        string nullable = call.TargetMethod.ReturnNullableAnnotation == NullableAnnotation.Annotated ? "?" : "";
        return annotation + $"        internal static global::System.Delegate{nullable} $method({parameters}) {{\n" + branches + "        }";
    }

    private static IMethodSymbol? SelectMethod(IMethodSymbol[] members, IMethodSymbol signature, Compilation compilation)
    {
        if (signature.RefKind != RefKind.None || signature.Parameters.Any(p => p.RefKind is not (RefKind.None or RefKind.Ref or RefKind.Out)))
            return null;
        var candidates = members.Where(m => m.Parameters.Length == signature.Parameters.Length).ToArray();
        foreach (var method in candidates)
        {
            if (method.IsGenericMethod || method.RefKind != RefKind.None || !SymbolEqualityComparer.Default.Equals(method.ReturnType, signature.ReturnType))
                continue;
            if (!method.Parameters.Zip(signature.Parameters, (m, d) =>
                    m.RefKind == d.RefKind && SymbolEqualityComparer.Default.Equals(m.Type, d.Type)).All(match => match))
                continue;
            if (candidates.All(other => SymbolEqualityComparer.Default.Equals(method, other) || DisjointParameters(other, signature, compilation)))
                return method;
        }
        return null;
    }

    private static bool DisjointParameters(IMethodSymbol other, IMethodSymbol signature, Compilation compilation)
    {
        if (other.IsGenericMethod || other.IsVararg) return false;
        for (int i = 0; i < other.Parameters.Length; i++)
        {
            var parameter = other.Parameters[i];
            var source = signature.Parameters[i].Type;
            var destination = parameter.Type;
            if ((parameter.RefKind == RefKind.None) != (signature.Parameters[i].RefKind == RefKind.None) || source.IsValueType && destination.IsReferenceType ||
                source.IsReferenceType && destination.IsValueType) return true;
            int width = PrimitiveWidth(source.SpecialType);
            int otherWidth = PrimitiveWidth(destination.SpecialType);
            if (width != 0 && otherWidth != 0 && width != otherWidth) return true;
            // Different ordinary classes have a single base chain. Arrays and interfaces have additional CLR compatibility rules.
            if (source.TypeKind == TypeKind.Class && destination.TypeKind == TypeKind.Class &&
                !compilation.ClassifyConversion(source, destination).IsImplicit) return true;
        }
        return false;
    }

    // Method-group binding cannot insert a numeric conversion. Keep equal-width aliases with the CLR.
    private static int PrimitiveWidth(SpecialType type) => type switch
    {
        SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Boolean => 1,
        SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Char => 2,
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single => 4,
        SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Double => 8,
        _ => 0
    };
}
