using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class MemberAccessorsGenerator : IIncrementalGenerator
{
    private const string AttributeName = "Soenneker.Gen.Reflection.GenerateMemberAccessorsAttribute";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output => output.AddSource("GeneratedPlans.Api.g.cs", """
            #nullable enable
            namespace Soenneker.Gen.Reflection
            {
                internal static partial class GeneratedPlans
                {
                    internal static GeneratedTypePlan? GetPlan<[GenerateMemberAccessors] T>() => GetPlan(typeof(T));
                    internal static partial GeneratedTypePlan? GetPlan(global::System.Type type);
                    internal static partial global::System.Type? GetClosedType(global::System.Type definition, params global::System.ReadOnlySpan<global::System.Type> arguments);
                    internal static global::System.Collections.Generic.IReadOnlyList<global::System.Type> GetImplementations<T>() => GetImplementations(typeof(T));
                    internal static partial global::System.Collections.Generic.IReadOnlyList<global::System.Type> GetImplementations(global::System.Type contract);
                }
            }
            """));
        var calls = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is GenericNameSyntax,
            static (ctx, ct) =>
            {
                var name = (GenericNameSyntax)ctx.Node;
                var symbol = ctx.SemanticModel.GetSymbolInfo(name, ct).Symbol;
                var parameters = symbol switch
                {
                    IMethodSymbol m => m.OriginalDefinition.TypeParameters,
                    INamedTypeSymbol t => t.OriginalDefinition.TypeParameters,
                    _ => default
                };
                if (parameters.IsDefaultOrEmpty)
                    return default(System.Collections.Immutable.ImmutableArray<ITypeSymbol>);

                var models = System.Collections.Immutable.ImmutableArray.CreateBuilder<ITypeSymbol>();
                for (int i = 0; i < parameters.Length && i < name.TypeArgumentList.Arguments.Count; i++)
                {
                    if (parameters[i].GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == AttributeName) &&
                        ctx.SemanticModel.GetTypeInfo(name.TypeArgumentList.Arguments[i], ct).Type is ITypeSymbol model)
                        models.Add(model);
                }
                return models.ToImmutable();
            }).Where(static items => !items.IsDefaultOrEmpty);

        var literals = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is TypeOfExpressionSyntax { Parent: ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax } },
            static (ctx, ct) =>
            {
                var literal = (TypeOfExpressionSyntax)ctx.Node;
                var invocation = (InvocationExpressionSyntax)literal.Parent!.Parent!.Parent!;
                return ctx.SemanticModel.GetSymbolInfo(invocation, ct).Symbol is IMethodSymbol { Name: "GetPlan" } method &&
                       method.ContainingType.ToDisplayString() is "Soenneker.Gen.Reflection.GeneratedReflection" or "Soenneker.Gen.Reflection.GeneratedPlans"
                    ? ctx.SemanticModel.GetTypeInfo(literal.Type, ct).Type : null;
            }).Where(static type => type != null);

        // Explicit type arguments also cover method groups. Inferred calls have no GenericName node.
        var closedMethods = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is GenericNameSyntax ||
                node is InvocationExpressionSyntax { Expression: IdentifierNameSyntax or MemberAccessExpressionSyntax { Name: IdentifierNameSyntax } },
            static (ctx, ct) => ctx.SemanticModel.GetSymbolInfo(ctx.Node, ct).Symbol is
                IMethodSymbol { IsGenericMethod: true, MethodKind: MethodKind.Ordinary } method ? method : null)
            .Where(static method => method != null);
        var bridges = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } call &&
                call.ArgumentList.Arguments[0].Expression is TypeOfExpressionSyntax,
            static (ctx, ct) =>
            {
                var call = (InvocationExpressionSyntax)ctx.Node;
                if (ctx.SemanticModel.GetSymbolInfo(call, ct).Symbol is not IMethodSymbol { IsGenericMethod: false } target ||
                    !IsDispatch(target) || target.Parameters.Length != 1 ||
                    target.Parameters[0].Type.ToDisplayString() != "System.Type")
                    return null;
                var literal = (TypeOfExpressionSyntax)call.ArgumentList.Arguments[0].Expression;
                if (ctx.SemanticModel.GetTypeInfo(literal.Type, ct).Type is not { } argument || argument.IsRefLikeType ||
                    argument is INamedTypeSymbol { IsStatic: true } || argument.SpecialType == SpecialType.System_Void ||
                    !ReflectionSymbols.CanName(argument, ctx.SemanticModel.Compilation))
                    return null;
                var peer = target.ContainingType.GetMembers(target.Name).OfType<IMethodSymbol>().FirstOrDefault(m =>
                    IsDispatch(m) && m.Arity == 1 && m.Parameters.IsEmpty && m.IsStatic == target.IsStatic &&
                    m.DeclaredAccessibility == Accessibility.Public);
                if (peer == null)
                    return null;
                var t = peer.TypeParameters[0];
                return t.ConstraintTypes.IsEmpty && !t.HasConstructorConstraint && !t.HasValueTypeConstraint &&
                       !t.HasReferenceTypeConstraint && !t.HasNotNullConstraint && !t.HasUnmanagedTypeConstraint
                    ? peer.Construct(argument) : null;
            }).Where(static method => method != null);
        var catalogs = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetImplementations" } or SimpleNameSyntax { Identifier.ValueText: "GetImplementations" } },
            static (ctx, ct) =>
            {
                var call = (InvocationExpressionSyntax)ctx.Node;
                if (ctx.SemanticModel.GetSymbolInfo(call, ct).Symbol is not IMethodSymbol method ||
                    method.ContainingType.ToDisplayString() != "Soenneker.Gen.Reflection.GeneratedPlans")
                    return null;
                if (method.IsGenericMethod)
                    return method.TypeArguments[0] as INamedTypeSymbol;
                return call.ArgumentList.Arguments.FirstOrDefault()?.Expression is TypeOfExpressionSyntax literal
                    ? ctx.SemanticModel.GetTypeInfo(literal.Type, ct).Type as INamedTypeSymbol : null;
            }).Where(static type => type != null);
        var source = context.CompilationProvider.Combine(catalogs.Collect()).Combine(calls.Collect().Combine(literals.Collect()).Combine(closedMethods.Collect().Combine(bridges.Collect()))).Select(static (input, ct) =>
        {
            var compilation = (CSharpCompilation)input.Left.Left;
            var contracts = input.Left.Right.OfType<INamedTypeSymbol>().ToList();
            var attributeType = compilation.GetTypeByMetadataName(AttributeName);
            if (attributeType == null)
                return null;
            var models = input.Right.Left.Left.SelectMany(items => items).ToList();
            models.AddRange(input.Right.Left.Right.OfType<ITypeSymbol>());
            foreach (var attribute in compilation.Assembly.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() == "Soenneker.Gen.Reflection.GenerateTypeCatalogAttribute" &&
                    attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol contract)
                    contracts.Add(contract);
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType) &&
                    attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is ITypeSymbol model)
                    models.Add(model);
            }

            var concrete = input.Right.Right.Left.Concat(input.Right.Right.Right).OfType<IMethodSymbol>().Distinct<IMethodSymbol>(SymbolEqualityComparer.Default).ToArray();
            foreach (var method in concrete)
            {
                if (IsDispatch(method) && method.TypeArguments.All(t => ReflectionSymbols.CanName(t, compilation)))
                {
                    models.Add(method.ContainingType);
                    models.AddRange(method.TypeArguments);
                }
            }
            var observed = concrete
                .ToLookup(m => m.ContainingType, SymbolEqualityComparer.Default);

            var entries = new List<(ITypeSymbol Type, int Index)>();
            var completeTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var memberAccess = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);
            var methods = new StringBuilder();
            var tables = new StringBuilder();
            var attributes = new AttributeDataEmitter(tables);
            var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            var expanded = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var path = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            string catalog = CatalogEmitter.Emit(contracts, compilation, Visit);
            foreach (var model in models)
                Visit(model);

            void Visit(ITypeSymbol candidate)
            {
                if (!ReflectionSymbols.CanName(candidate, compilation))
                    return;
                if (candidate is IArrayTypeSymbol array)
                {
                    if (seen.Add(array))
                    {
                        entries.Add((array, seen.Count));
                        ShapeEmitter.EmitShapeOnly(methods, array, compilation, seen.Count);
                        VisitValue(array.ElementType);
                    }
                    return;
                }
                if (candidate is INamedTypeSymbol named)
                    VisitNamed(named);
            }

            void VisitNamed(INamedTypeSymbol model)
            {
                ct.ThrowIfCancellationRequested();
                model = model.TupleUnderlyingType ?? model;
                if (!ReflectionSymbols.CanName(model, compilation) || !path.Add(model.OriginalDefinition))
                    return;
                for (var type = model; type != null && type.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface or TypeKind.Enum or TypeKind.Delegate; type = type.BaseType)
                {
                    if (type.IsComImport || type.IsRefLikeType)
                        continue;
                    if (seen.Add(type))
                    {
                        entries.Add((type, seen.Count));
                        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                            ShapeEmitter.EmitShapeOnly(methods, type, compilation, seen.Count);
                        else if (TypePlanEmitter.Emit(methods, type, compilation, seen.Count, observed[type], attributes, memberAccess))
                            completeTypes.Add(type);
                    }
                    if (!type.Locations.Any(l => l.IsInSource) || !expanded.Add(type))
                        continue;
                    foreach (var member in type.GetMembers())
                    {
                        if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public)
                            continue;
                        if (member is IPropertySymbol property)
                        {
                            VisitValue(property.Type);
                            foreach (var parameter in property.Parameters)
                                VisitValue(parameter.Type);
                        }
                        else if (member is IFieldSymbol field)
                            VisitValue(field.Type);
                    }
                }
                path.Remove(model.OriginalDefinition);
            }

            void VisitValue(ITypeSymbol value)
            {
                if (value is IArrayTypeSymbol array) Visit(array);
                if (value is not INamedTypeSymbol named)
                    return;
                foreach (var argument in named.TypeArguments)
                    VisitValue(argument);
                if (named.Locations.Any(l => l.IsInSource) || named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                    Visit(named);
            }

            foreach (var entry in entries)
            {
                if (entry.Type is not INamedTypeSymbol named || named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                    continue;
                bool complete = named.TypeKind == TypeKind.Class && completeTypes.Contains(named);
                for (var parent = named.BaseType; complete && parent != null && parent.SpecialType != SpecialType.System_Object; parent = parent.BaseType)
                    complete = completeTypes.Contains(parent);
                tables.AppendLine($"        private const bool CompleteHierarchy{entry.Index} = {(complete ? "true" : "false")};");
            }

            string registration = entries.Count == 0 ? "" : """
                        private static readonly Func<Type, bool, GeneratedTypePlan?> Provider = Resolve;
                        [global::System.Runtime.CompilerServices.ModuleInitializer]
                        internal static void Register() => GeneratedReflection.RegisterProvider(Provider);
                """;
            return $$"""
                // <auto-generated/>
                #nullable enable
                using System;
                using System.Reflection;
                namespace Soenneker.Gen.Reflection
                {
                    internal static partial class GeneratedPlans
                    {
                {{registration}}

                        internal static partial GeneratedTypePlan? GetPlan(Type type) => Resolve(type, false);
                        private static GeneratedTypePlan? Resolve(Type type, bool declaredOnly)
                        {
                {{Dispatch(entries, compilation.Assembly)}}
                            return null;
                        }
                {{methods}}
                {{FieldViewEmitter.Emit(entries, memberAccess)}}
                {{PropertyViewEmitter.Emit(entries, memberAccess)}}
                {{tables}}
                {{catalog}}
                {{ClosedTypeEmitter.Emit(entries.Select(e => e.Type))}}
                    }
                }
                """;
        });
        context.RegisterSourceOutput(source, static (output, code) =>
        {
            if (code != null)
                output.AddSource("GeneratedMemberRegistrations.g.cs", code);
        });
    }

    private static bool IsDispatch(IMethodSymbol method) =>
        method.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Soenneker.Gen.Reflection.GenerateGenericDispatchAttribute");
    private static string Dispatch(List<(ITypeSymbol Type, int Index)> entries, IAssemblySymbol assembly)
    {
        string Guard(ITypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, assembly) ? "" : "!declaredOnly && ";
        var result = new StringBuilder();
        foreach (var entry in entries.Where(e => e.Type is IArrayTypeSymbol))
            result.AppendLine($"            if ({Guard(entry.Type)}type == typeof({TypePlanEmitter.Name(entry.Type)})) return Plan{entry.Index}.Value;");
        bool useNames = entries.Count > 8;
        if (useNames)
            result.AppendLine("            switch (type.Name) {");
        foreach (var group in entries.Where(e => e.Type is INamedTypeSymbol).GroupBy(e => e.Type.MetadataName))
        {
            if (useNames)
                result.AppendLine($"            case {SymbolDisplay.FormatLiteral(group.Key, true)}:");
            foreach (var entry in group)
                result.AppendLine($"                if ({Guard(entry.Type)}type == typeof({TypePlanEmitter.Name(entry.Type)})) return Plan{entry.Index}.Value;");
            if (useNames)
                result.AppendLine("                break;");
        }
        if (useNames)
            result.AppendLine("            default: break; }");
        return result.ToString();
    }
}
