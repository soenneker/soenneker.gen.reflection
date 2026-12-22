using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

[Generator]
public sealed class MemberAccessorsGenerator : IIncrementalGenerator
{
    private const string AttributeName = "Soenneker.Gen.Reflection.GenerateMemberAccessorsAttribute";

    internal static ImmutableArray<IArgumentOperation> InParameterOrder(ImmutableArray<IArgumentOperation> arguments)
    {
        if (arguments.Length < 2)
            return arguments;

        // Roslyn preserves evaluation order. Only out-of-order named arguments need a copy.
        int previous = arguments[0].Parameter?.Ordinal ?? -1;
        for (int i = 1; i < arguments.Length; i++)
        {
            int ordinal = arguments[i].Parameter?.Ordinal ?? -1;
            if (ordinal < previous)
                return ReorderArguments(arguments);
            previous = ordinal;
        }
        return arguments;
    }

    private static ImmutableArray<IArgumentOperation> ReorderArguments(ImmutableArray<IArgumentOperation> arguments)
    {
        if (arguments.Length == 2)
            return ImmutableArray.Create(arguments[1], arguments[0]);

        var ordered = ImmutableArray.CreateBuilder<IArgumentOperation>(arguments.Length);
        ordered.Count = arguments.Length;
        foreach (IArgumentOperation argument in arguments)
        {
            int position = argument.Parameter?.Ordinal ?? -1;
            // Retain stable ordering if a parameter is missing or shared by multiple arguments.
            if ((uint)position >= (uint)arguments.Length || ordered[position] != null)
                return arguments.OrderBy(static arg => arg.Parameter?.Ordinal).ToImmutableArray();

            ordered[position] = argument;
        }
        return ordered.MoveToImmutable();
    }

    private static bool HasAccessorsAttribute(ITypeParameterSymbol parameter)
    {
        foreach (var attribute in parameter.GetAttributes())
            if (attribute.AttributeClass is { Name: "GenerateMemberAccessorsAttribute" } type && type.ToDisplayString() == AttributeName)
                return true;
        return false;
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output => output.AddSource("GeneratedPlans.Api.g.cs", """
            #nullable enable
            namespace Soenneker.Gen.Reflection
            {
                internal static partial class GeneratedPlans
                {
                    internal static GeneratedTypePlan? GetPlan<[GenerateMemberAccessors] T>() => GetPlan(typeof(T));
                    internal static partial GeneratedTypePlan? GetPlan([GenerateMemberAccessors] global::System.Type type);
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
                    return (Models: ImmutableArray<ITypeSymbol>.Empty, Owner: (INamedTypeSymbol?)null);

                ImmutableArray<ITypeSymbol>.Builder? models = null;
                for (int i = 0; i < parameters.Length && i < name.TypeArgumentList.Arguments.Count; i++)
                {
                    if (HasAccessorsAttribute(parameters[i]) &&
                        ctx.SemanticModel.GetTypeInfo(name.TypeArgumentList.Arguments[i], ct).Type is ITypeSymbol model)
                        (models ??= ImmutableArray.CreateBuilder<ITypeSymbol>()).Add(model);
                }
                var owner = symbol as INamedTypeSymbol;
                return (Models: models?.ToImmutable() ?? ImmutableArray<ITypeSymbol>.Empty, Owner: owner is { IsUnboundGenericType: false } && !owner.DeclaringSyntaxReferences.IsEmpty ? owner : null);
            }).Where(static items => !items.Models.IsEmpty || items.Owner != null);

        var runtimeRequests = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression: SimpleNameSyntax name } && name.Identifier.ValueText.StartsWith("Resolve", System.StringComparison.Ordinal) ||
                node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } && access.Name.Identifier.ValueText.StartsWith("Resolve", System.StringComparison.Ordinal),
            static (ctx, ct) =>
            {
                if (ctx.SemanticModel.GetSymbolInfo(ctx.Node, ct).Symbol is not IMethodSymbol method)
                    return ImmutableArray<ISymbol>.Empty;
                if (method.Name is "ResolveStaticGetter" or "ResolveInstanceGetter" or "ResolveSetter" or "ResolveFieldGetter" or "ResolveFieldSetter" or "ResolveCall" or "ResolveGenericCall" &&
                    method.ContainingType.ToDisplayString() == "Soenneker.Gen.Reflection.GeneratedReflection" &&
                    ctx.SemanticModel.GetOperation(ctx.Node, ct) is IInvocationOperation resolver)
                {
                    var descriptor = resolver.Arguments.First(a => a.Parameter?.Ordinal == 0).Value;
                    return MemberDescriptorDiscovery.Find(descriptor, ctx.SemanticModel, ct, method.Name == "ResolveGenericCall"
                        ? GenericLookupDiscovery.ObservedArguments(resolver.Arguments.First(a => a.Parameter?.Ordinal == 1).Value, ctx.SemanticModel.Compilation, ct) : null);
                }

                if (method.Name == "ResolveWithCheckedSetter" && method.ContainingType.ToDisplayString() == "Soenneker.Gen.Reflection.GeneratedMemberAccessors" &&
                    ctx.SemanticModel.GetOperation(ctx.Node, ct) is IInvocationOperation access)
                    return MemberDescriptorDiscovery.Find(access.Arguments.First(a => a.Parameter?.Ordinal == 0).Value, ctx.SemanticModel, ct, null);

                return ImmutableArray<ISymbol>.Empty;
            }).Where(static types => !types.IsEmpty);

        // Explicit type arguments also cover method groups. Inferred calls have no GenericName node.
        var closedMethods = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is GenericNameSyntax ||
                node is InvocationExpressionSyntax { Expression: IdentifierNameSyntax or MemberAccessExpressionSyntax { Name: IdentifierNameSyntax } },
            static (ctx, ct) => ctx.SemanticModel.GetSymbolInfo(ctx.Node, ct).Symbol is
                IMethodSymbol { IsGenericMethod: true, MethodKind: MethodKind.Ordinary or MethodKind.LocalFunction } method ? method : null)
            .Where(static method => method != null);
        GenericDispatchInterceptors.Register(context, calls.Where(static site => site.Owner != null)
            .Select(static (site, _) => (ISymbol)site.Owner!).Collect(), closedMethods.Collect());
        var bridges = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 },
            static (ctx, ct) => GenericBridgeDiscovery.Resolve(ctx, ct)).Where(static methods => !methods.IsDefaultOrEmpty);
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
        var lookups = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetGenericMethod" or "TryInvokeGeneric" }
                or IdentifierNameSyntax { Identifier.ValueText: "GetGenericMethod" or "TryInvokeGeneric" } },
            static (ctx, ct) => GenericLookupDiscovery.Resolve(ctx, ct)).Where(static method => method != null);
        var requestedModels = calls.Collect().Combine(RuntimeModelDiscovery.Create(context))
            .Select(static (input, _) => (Models: input.Left.SelectMany(site => site.Models).Concat(input.Right).ToImmutableArray(), Owners: input.Left.Select(site => site.Owner).OfType<ISymbol>().ToImmutableArray()));
        var source = context.CompilationProvider.Combine(catalogs.Collect()).Combine(requestedModels.Combine(runtimeRequests.Collect()).Combine(closedMethods.Collect().Combine(bridges.Collect()))).Combine(lookups.Collect()).Select(static (combined, ct) =>
        {
            var (input, requestedMethods) = combined;
            var compilation = (CSharpCompilation)input.Left.Left;
            var contracts = input.Left.Right.OfType<INamedTypeSymbol>().ToList();
            var attributeType = compilation.GetTypeByMetadataName(AttributeName);
            if (attributeType == null)
                return null;
            var models = input.Right.Left.Left.Models.ToList();
            var runtimeSymbols = input.Right.Left.Right.SelectMany(items => items).ToArray();
            models.AddRange(runtimeSymbols.OfType<ITypeSymbol>());
            foreach (var attribute in compilation.Assembly.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() == "Soenneker.Gen.Reflection.GenerateTypeCatalogAttribute" &&
                    attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is INamedTypeSymbol contract)
                    contracts.Add(contract);
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType) &&
                    attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is ITypeSymbol model)
                    models.Add(model);
            }

            models.AddRange(RuntimeModelDiscovery.Specializations(models, input.Right.Left.Left.Owners.Concat(input.Right.Right.Left.OfType<ISymbol>()), compilation, ct));

            var peers = input.Right.Right.Right.SelectMany(methods => methods).Distinct<IMethodSymbol>(SymbolEqualityComparer.Default);
            var registered = models.Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)
                .Where(t => DispatchArgument(t, compilation)).ToArray();
            models.AddRange(requestedMethods.OfType<IMethodSymbol>().Select(m => m.ContainingType));
            var bridged = peers.SelectMany(peer => SymbolEqualityComparer.Default.Equals(peer, peer.ConstructedFrom)
                ? registered.Where(t => GenericConstraints.Accepts(peer.TypeParameters[0], t, compilation)).Select(t => peer.Construct(t)) : new[] { peer });
            var concrete = input.Right.Right.Left.OfType<IMethodSymbol>().Where(m => m.MethodKind == MethodKind.Ordinary).Concat(bridged).Concat(requestedMethods.OfType<IMethodSymbol>()).Concat(runtimeSymbols.OfType<IMethodSymbol>())
                .Distinct<IMethodSymbol>(SymbolEqualityComparer.Default).ToArray();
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

            var coreLibrary = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
            var collectionsLibrary = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1")?.ContainingAssembly;

            var entries = new List<(ITypeSymbol Type, int Index)>();
            var completeTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var memberAccess = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);
            var methods = new StringBuilder();
            var tables = new StringBuilder();
            var attributes = new AttributeDataEmitter(tables);
            var seen = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            var expanded = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            var path = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
            // Expand explicit roots before incidental dispatch types so member discovery is independent of visit order.
            foreach (var root in registered)
                VisitRoot(root);

            string catalog = CatalogEmitter.Emit(contracts, compilation, candidate => Visit(candidate, compilation.Assembly));
            foreach (var model in models)
                Visit(model, compilation.Assembly);

            void VisitRoot(ITypeSymbol root)
            {
                if (root is IArrayTypeSymbol array) VisitRootArgument(array.ElementType);
                if (root is INamedTypeSymbol named)
                    foreach (var argument in ShapeEmitter.GenericArguments(named))
                        VisitRootArgument(argument);
                Visit(root, root.ContainingAssembly);
            }

            void VisitRootArgument(ITypeSymbol argument)
            {
                if (argument is IArrayTypeSymbol || argument is INamedTypeSymbol named &&
                    (named.IsGenericType || IsModelAssembly(named.ContainingAssembly)))
                    VisitRoot(argument);
            }

            bool IsModelAssembly(IAssemblySymbol assembly) =>
                !SymbolEqualityComparer.Default.Equals(assembly, coreLibrary) &&
                !SymbolEqualityComparer.Default.Equals(assembly, collectionsLibrary);

            void Visit(ITypeSymbol candidate, IAssemblySymbol? graphAssembly)
            {
                if (!ReflectionSymbols.CanName(candidate, compilation))
                    return;
                if (candidate is IArrayTypeSymbol array)
                {
                    if (seen.Add(array))
                    {
                        entries.Add((array, seen.Count));
                        ShapeEmitter.EmitShapeOnly(methods, array, compilation, seen.Count);
                    }
                    VisitValue(array.ElementType, graphAssembly);
                    return;
                }
                if (candidate is INamedTypeSymbol named)
                    VisitNamed(named, graphAssembly);
            }

            void VisitNamed(INamedTypeSymbol model, IAssemblySymbol? graphAssembly)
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
                    if (!InGraph(type, graphAssembly) || !expanded.Add(type))
                        continue;
                    foreach (var member in type.GetMembers())
                    {
                        if (member.IsStatic || member.DeclaredAccessibility != Accessibility.Public)
                            continue;
                        if (member is IPropertySymbol property)
                        {
                            VisitValue(property.Type, type.ContainingAssembly);
                            foreach (var parameter in property.Parameters)
                                VisitValue(parameter.Type, type.ContainingAssembly);
                        }
                        else if (member is IFieldSymbol field)
                            VisitValue(field.Type, type.ContainingAssembly);
                        else if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } ctor)
                            foreach (var parameter in ctor.Parameters)
                                VisitValue(parameter.Type, type.ContainingAssembly);
                    }
                }
                path.Remove(model.OriginalDefinition);
            }

            bool InGraph(INamedTypeSymbol type, IAssemblySymbol? graphAssembly) =>
                SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) ||
                SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, graphAssembly) && IsModelAssembly(type.ContainingAssembly);

            void VisitValue(ITypeSymbol value, IAssemblySymbol? graphAssembly)
            {
                if (value is IArrayTypeSymbol array) Visit(array, graphAssembly);
                if (value is not INamedTypeSymbol named)
                    return;
                for (var enclosing = named; enclosing != null; enclosing = enclosing.ContainingType)
                    foreach (var argument in enclosing.TypeArguments)
                        VisitValue(argument, graphAssembly);
                if (InGraph(named, graphAssembly) || named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                    Visit(named, graphAssembly);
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

            string registrationCheck = entries.Count == 0 ? """
                            bool needed = false;
                            EnableObservedRegistration(ref needed);
                            if (!needed && invokers == null) return;
                """ : "";
            string header = $$"""
                // <auto-generated/>
                #nullable enable
                using System;
                using System.Reflection;
                namespace Soenneker.Gen.Reflection
                {
                    internal static partial class GeneratedPlans
                    {
                        private static class ProviderDelegates
                        {
                            internal static readonly Func<Type, bool, GeneratedTypePlan?> Plans = Resolve;
                            internal static readonly Func<Type, Type[], Type?> ClosedTypes = static (definition, arguments) => GetClosedType(definition, arguments);
                        }

                        internal static Type? FindOtherClosedType(Type definition, Type[] arguments) =>
                            GeneratedReflection.GetClosedTypeFromOtherProviders(definition, arguments, ProviderDelegates.ClosedTypes);

                        static partial void GetDelegateInvokers(ref Func<Type, GeneratedDelegateInvoker?>? invokers);
                        static partial void EnableObservedRegistration(ref bool needed);
                        [global::System.Runtime.CompilerServices.ModuleInitializer]
                        internal static void Register()
                        {
                            Func<Type, GeneratedDelegateInvoker?>? invokers = null;
                            GetDelegateInvokers(ref invokers);
                {{registrationCheck}}
                            GeneratedReflection.RegisterProvider(ProviderDelegates.Plans, ProviderDelegates.ClosedTypes, invokers, typeof(ProviderDelegates).Assembly);
                        }

                        internal static partial GeneratedTypePlan? GetPlan(Type type) => Resolve(type, false);
                        private static GeneratedTypePlan? Resolve(Type type, bool declaredOnly)
                        {
                {{Dispatch(entries, compilation.Assembly)}}
                            return null;
                        }

                """;

            // Keep the source file's line endings, including when the compiler host runs on another OS.
            string newline = header.EndsWith("\r\n", System.StringComparison.Ordinal) ? "\r\n" : "\n";
            methods.Insert(0, header);
            methods.Append(newline);
            MethodNameQueryEmitter.Emit(methods, entries, memberAccess, compilation);
            methods.Append(newline);
            FieldViewEmitter.Emit(methods, entries, memberAccess, compilation);
            methods.Append(newline);
            PropertyViewEmitter.Emit(methods, entries, memberAccess, compilation);
            methods.Append(newline).Append(tables).Append(newline).Append(catalog).Append(newline);
            methods.Append(ClosedTypeEmitter.Emit(entries.Select(e => e.Type)));
            methods.Append(newline).Append("    }").Append(newline).Append('}');
            return methods.ToString();
        });
        context.RegisterSourceOutput(source, static (output, code) =>
        {
            if (code != null)
                output.AddSource("GeneratedMemberRegistrations.g.cs", code);
        });
    }

    internal static bool DispatchArgument(ITypeSymbol type, Compilation compilation) =>
        !type.IsRefLikeType && type.SpecialType != SpecialType.System_Void && type is not INamedTypeSymbol { IsStatic: true } &&
        ReflectionSymbols.CanName(type, compilation) && (type is not INamedTypeSymbol { TypeKind: TypeKind.Interface } contract ||
            !contract.AllInterfaces.Concat(new[] { contract }).Any(i => i.GetMembers().Any(m => m.IsStatic && m.IsAbstract)));

    internal static bool IsDispatch(IMethodSymbol method) =>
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
