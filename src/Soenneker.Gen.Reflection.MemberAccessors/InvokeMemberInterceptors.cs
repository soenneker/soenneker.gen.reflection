using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class InvokeMemberInterceptors
{
    internal static void Register(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<bool> enabled)
    {
        var sites = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => node is InvocationExpressionSyntax
            { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "InvokeMember" } }, static (ctx, _) => (InvocationExpressionSyntax)ctx.Node)
            .Combine(enabled).Where(static item => item.Right).Combine(context.CompilationProvider)
            .Select(static (item, ct) =>
            {
                var syntax = item.Left.Left;
                var compilation = item.Right;
                var model = compilation.GetSemanticModel(syntax.SyntaxTree);
                if (model.GetOperation(syntax, ct) is not IInvocationOperation call || call.TargetMethod.Parameters.Length is not (5 or 6 or 8) ||
                    !SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, compilation.GetSpecialType(SpecialType.System_Object)
                        .ContainingAssembly.GetTypeByMetadataName("System.Type"))) return default;
                var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
                if (args[0].Value.ConstantValue is not { HasValue: true, Value: string name } || args[1].Value.ConstantValue is not { HasValue: true, Value: int bits } ||
                    args[2].Value.ConstantValue is not { HasValue: true, Value: null }) return default;
                // Named arguments may reorder the supplied array, and modifiers can request by-reference binding.
                if (args.Length == 8 && (args[5].Value.ConstantValue is not { HasValue: true, Value: null } ||
                                         args[7].Value.ConstantValue is not { HasValue: true, Value: null })) return default;
                var flags = (BindingFlags)bits;
                const BindingFlags search = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
                var action = flags & ~search;
                if (action is not (BindingFlags.GetField or BindingFlags.SetField or BindingFlags.GetProperty or BindingFlags.SetProperty or BindingFlags.InvokeMethod)) return default;
                var body = new StringBuilder();
                int count = 0;
                foreach (var type in RuntimeTypeCandidates.Find(call.Instance, model, ct).OfType<INamedTypeSymbol>())
                {
                    string? branch = Branch(type, name, flags & search, action, compilation, call.Instance is ITypeOfOperation);
                    if (branch == null) continue;
                    if (++count > 8) return default;
                    body.AppendLine(branch);
                }
                return count == 0 ? default : (Body: body.ToString(), Arity: args.Length, Attribute: InterceptionEmitter.Attribute(model, syntax, ct));
            }).Where(static site => site.Attribute != null).Collect();

        context.RegisterSourceOutput(sites, static (output, calls) =>
        {
            if (calls.IsEmpty) return;
            var code = InterceptionEmitter.Begin("InvokeMemberAccess");
            int index = 0;
            foreach (var group in calls.GroupBy(site => (site.Body, site.Arity)))
            {
                foreach (var site in group) code.AppendLine(site.Attribute);
                string extraParameters = group.Key.Arity switch
                {
                    6 => ", global::System.Globalization.CultureInfo? culture",
                    8 => ", global::System.Reflection.ParameterModifier[]? modifiers, global::System.Globalization.CultureInfo? culture, string[]? namedParameters",
                    _ => ""
                };
                string extraArguments = group.Key.Arity switch { 6 => ", culture", 8 => ", modifiers, culture, namedParameters", _ => "" };
                // All Type.InvokeMember overloads carry this receiver annotation.
                code.AppendLine($"        internal static object? Access{index++}([global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers((global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes)1663)] this global::System.Type receiver, string name, global::System.Reflection.BindingFlags invokeAttr, global::System.Reflection.Binder? binder, object? target, object?[]? args{extraParameters}) {{");
                code.Append(group.Key.Body);
                code.AppendLine($"            return receiver.InvokeMember(name, invokeAttr, binder, target, args{extraArguments}); }}");
            }
            code.AppendLine("    } }");
            output.AddSource("GeneratedInvokeMemberInterceptors.g.cs", code.ToString());
        });
    }

    private static string? Branch(INamedTypeSymbol type, string name, BindingFlags search, BindingFlags action, Compilation compilation, bool literal)
    {
        if (type.TypeKind != TypeKind.Class || !ReflectionSymbols.CanName(type, compilation) ||
            !type.Locations.Any(l => l.IsInSource) || type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword)) ||
            (type.BaseType?.SpecialType != SpecialType.System_Object && (search & BindingFlags.DeclaredOnly) == 0)) return null;
        bool write = action is BindingFlags.SetField or BindingFlags.SetProperty;
        bool property = action is BindingFlags.GetProperty or BindingFlags.SetProperty;
        bool invoke = action == BindingFlags.InvokeMethod;
        if (invoke && (search & BindingFlags.DeclaredOnly) == 0 && compilation.GetSpecialType(SpecialType.System_Object).GetMembers(name).Length != 0)
            return null;
        var members = type.GetMembers(name).Where(m => m.DeclaredAccessibility == Accessibility.Public &&
            (invoke ? m is IMethodSymbol : property ? m is IPropertySymbol : m is IFieldSymbol) &&
            (search == 0 || (search & BindingFlags.Public) != 0 && (search & (m.IsStatic ? BindingFlags.Static : BindingFlags.Instance)) != 0)).ToArray();
        string owner = TypePlanEmitter.Name(type);
        string receiverGuard = literal ? "" : $"object.ReferenceEquals(receiver, typeof({owner})) && ";
        if (invoke)
            return MethodBranches(members.OfType<IMethodSymbol>().ToArray(), owner, receiverGuard, compilation);
        if (members.Length != 1) return null;
        var member = members[0];
        if (ReflectionSymbols.IsObsolete(member) || !member.CanBeReferencedByName) return null;
        string guard = receiverGuard + (member.IsStatic ? "" : $"target is {owner} instance && ");
        string access = (member.IsStatic ? owner : "instance") + ".@" + name;
        ITypeSymbol valueType;
        if (member is IPropertySymbol prop)
        {
            var accessor = write ? prop.SetMethod : prop.GetMethod;
            if (prop.IsIndexer || prop.RefKind != RefKind.None || accessor?.DeclaredAccessibility != Accessibility.Public ||
                accessor.IsInitOnly || ReflectionSymbols.IsObsolete(accessor) || prop.IsAbstract && prop.IsStatic) return null;
            valueType = prop.Type;
        }
        else
        {
            var field = (IFieldSymbol)member;
            if (field.IsConst || field.IsFixedSizeBuffer || write && field.IsReadOnly) return null;
            valueType = field.Type;
        }
        if (valueType.IsRefLikeType || !ReflectionSymbols.CanName(valueType, compilation)) return null;
        guard += write ? $"args is [{PatternType(valueType)} value]" : "(args == null || args.Length == 0)";
        if (write && valueType.SpecialType == SpecialType.System_Object)
            guard += " && !object.ReferenceEquals(value, global::System.Reflection.Missing.Value)";
        string operation = write ? access + " = value; return null;" : "return " + access + ";";
        return EmitBranch(guard, operation, property);
    }

    internal static string? MethodBranches(IMethodSymbol[] methods, string owner, string receiverGuard, Compilation compilation, string? wrapFilter = null)
    {
        if (methods.Length is 0 or > 8 || methods.Any(m => !CanDispatch(m, compilation))) return null;
        // Substitution can collapse two distinct signatures on a closed generic declaring type.
        if (methods.Length > 1 && methods[0].ContainingType.IsGenericType) return null;
        var branches = new StringBuilder();
        foreach (var arity in methods.GroupBy(m => m.Parameters.Length))
        {
            bool competing = arity.Count() > 1;
            if (competing && arity.Any(m => m.Parameters.Any(p => p.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)))
                continue;
            foreach (var method in arity)
            {
                bool boxed = !method.IsStatic && method.ContainingType.IsValueType;
                if (boxed && (method.ContainingType.IsRefLikeType || !ReflectionSymbols.CanUnbox(compilation))) continue;
                string guard = receiverGuard + (method.IsStatic ? "" : boxed ? $"target is {owner} && " : $"target is {owner} instance && ");
                string receiver = method.IsStatic ? owner : boxed ? $"global::System.Runtime.CompilerServices.Unsafe.Unbox<{owner}>(target!)" : "instance";
                string access = receiver + ".@" + method.Name;
                var patterns = method.Parameters.Select((p, i) => PatternType(p.Type) + " arg" + i);
                guard += method.Parameters.IsEmpty ? "(args == null || args.Length == 0)" : $"args is [{string.Join(", ", patterns)}]";
                foreach (var p in method.Parameters.Where(p => p.Type.SpecialType == SpecialType.System_Object || p.Type.TypeKind == TypeKind.Interface || p.Type.ToDisplayString() == "System.Reflection.Missing"))
                    guard += $" && !object.ReferenceEquals(arg{p.Ordinal}, global::System.Reflection.Missing.Value)";
                // Assignability alone could choose a base overload ahead of a more specific one.
                if (competing)
                    foreach (var p in method.Parameters.Where(p => !p.Type.IsValueType && (!p.Type.IsSealed || p.Type is IArrayTypeSymbol)))
                        guard += $" && ((object)arg{p.Ordinal}).GetType() == typeof({TypePlanEmitter.Name(p.Type)})";
                string arguments = string.Join(", ", method.Parameters.Select(p => $"({TypePlanEmitter.Name(p.Type)})arg{p.Ordinal}"));
                string call = access + "(" + arguments + ")";
                branches.AppendLine(EmitBranch(guard, method.ReturnsVoid ? call + "; return null;" : "return " + call + ";", true, wrapFilter));
            }
        }
        return branches.Length == 0 ? null : branches.ToString();
    }

    private static bool CanDispatch(IMethodSymbol method, Compilation compilation)
    {
        if (ReflectionSymbols.IsObsolete(method) || !method.CanBeReferencedByName) return false;
        if (method.MethodKind != MethodKind.Ordinary || method.IsGenericMethod || method.RefKind != RefKind.None ||
            method.IsVararg || method.IsConditional || method.GetAttributes().Length != 0 ||
            (!method.ReturnsVoid && (method.ReturnType.IsRefLikeType || !ReflectionSymbols.CanName(method.ReturnType, compilation))) ||
            method.Parameters.Any(p => p.RefKind != RefKind.None || p.IsOptional || p.IsParams || p.Type.IsRefLikeType || !ReflectionSymbols.CanName(p.Type, compilation)))
            return false;
        return true;
    }

    private static string PatternType(ITypeSymbol valueType) =>
        TypePlanEmitter.Name(valueType is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            ? nullable.TypeArguments[0] : valueType);

    private static string EmitBranch(string guard, string operation, bool wrapExceptions, string? wrapFilter = null)
    {
        if (wrapExceptions) operation = "try { " + operation + " } catch (global::System.Exception error)" + (wrapFilter == null ? "" : $" when ({wrapFilter})") + " { throw new global::System.Reflection.TargetInvocationException(error); }";
        return $"            {{ if ({guard}) {{ {operation} }} }}";
    }
}
