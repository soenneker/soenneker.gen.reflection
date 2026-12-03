using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class TypePlanEmitter
{
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.ExpandValueTuple);
    internal static string Name(ITypeSymbol type) => type.ToDisplayString(TypeFormat);
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);
    private static string Bool(bool value) => value ? "true" : "false";

    internal static void Emit(StringBuilder output, StringBuilder registrations, INamedTypeSymbol type, Compilation compilation, int index)
    {
        string owner = Name(type);
        var members = new StringBuilder();
        var constructors = new StringBuilder();
        var methods = new StringBuilder();
        var events = new StringBuilder();
        // Other generators may supply fields, required properties, or constructors to partial types.
        bool partial = type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword));
        bool complete = !partial && type.Locations.Any(l => l.IsInSource) &&
            !type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax { ParameterList: not null });
        bool required = false;
        for (var parent = type; parent != null && !required; parent = parent.BaseType)
            required = parent.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true });

        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol method)
            {
                bool ctor = method.MethodKind == MethodKind.Constructor;
                if (ctor && (type.IsAbstract || partial || required && !HasAttribute(method, "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute")))
                    continue;
                if ((ctor || method.MethodKind == MethodKind.Ordinary) && Callable(method, compilation))
                    EmitCall(ctor ? constructors : methods, type, method, ctor);
            }
            else if (member is IFieldSymbol or IPropertySymbol)
            {
                if (member is IFieldSymbol { AssociatedSymbol: IPropertySymbol })
                    continue;
                bool usable = EmitMember(members, type, member, compilation);
                if (!member.IsStatic && !usable)
                    complete = false;
            }
            else if (member is IEventSymbol e)
            {
                if (!e.IsStatic)
                    complete = false;
                if (!Accessible(e) || !e.CanBeReferencedByName || e.IsStatic && (e.IsAbstract || e.IsVirtual) ||
                    e.AddMethod == null || !Accessible(e.AddMethod) || e.RemoveMethod == null || !Accessible(e.RemoveMethod) ||
                    !Representable(e.Type, compilation))
                    continue;
                string access = $"{Receiver(type, e.IsStatic)}.@{e.Name}";
                string handler = Name(e.Type);
                events.AppendLine($"                new({Literal(e.Name)}, typeof({handler}), {Bool(e.IsStatic)}, static (instance, d) => {access} += ({handler})d, static (instance, d) => {access} -= ({handler})d),");
            }
        }

        registrations.AppendLine($"            GeneratedReflection.Register(typeof({owner}), Plan{index});");
        registrations.AppendLine($"            GeneratedMemberAccessors.Register(typeof({owner}), Resolver{index});");
        output.AppendLine($"        private static readonly Lazy<GeneratedTypePlan> Plan{index} = new(Create{index});");
        output.AppendLine($"        private static readonly MemberAccessorResolver Resolver{index} = static info => {{ var member = Plan{index}.Value.GetMember(info.Name, info.MemberType); return (member?.Getter, member?.Setter); }};");
        output.AppendLine($"        private static GeneratedTypePlan Create{index}() => new(typeof({owner}),");
        Array(output, "GeneratedDataMember", members);
        Array(output, "GeneratedCall", constructors);
        Array(output, "GeneratedCall", methods);
        Array(output, "GeneratedEvent", events);
        Array(output, "GeneratedAttributeData", AttributeDataEmitter.Emit(type, compilation));
        output.AppendLine($"            {Bool(complete)});");
    }

    private static void Array(StringBuilder output, string type, StringBuilder items)
    {
        if (items.Length == 0)
            output.AppendLine($"            global::System.Array.Empty<{type}>(),");
        else
            output.AppendLine($"            new {type}[] {{").Append(items).AppendLine("            },");
    }

    private static string Receiver(INamedTypeSymbol type, bool isStatic)
    {
        string owner = Name(type);
        if (isStatic)
            return owner;
        return type.IsValueType ? $"global::System.Runtime.CompilerServices.Unsafe.Unbox<{owner}>(instance!)" : $"(({owner})instance!)";
    }

    private static bool EmitMember(StringBuilder members, INamedTypeSymbol type, ISymbol symbol, Compilation compilation)
    {
        if (!Accessible(symbol) || !symbol.CanBeReferencedByName || type.GetMembers(symbol.Name).Length != 1 ||
            symbol.IsStatic && (symbol.IsAbstract || symbol.IsVirtual))
            return false;
        bool read, write, complete;
        ITypeSymbol value;
        string kind;
        switch (symbol)
        {
            case IPropertySymbol p when !p.IsIndexer && !p.ReturnsByRef && !p.ReturnsByRefReadonly:
                value = p.Type;
                read = p.GetMethod != null && Accessible(p.GetMethod);
                write = p.SetMethod != null && Accessible(p.SetMethod) && !p.SetMethod.IsInitOnly;
                complete = read && (p.SetMethod == null || write);
                kind = "Property";
                break;
            case IFieldSymbol f when !f.IsFixedSizeBuffer:
                value = f.Type;
                read = true;
                write = !f.IsReadOnly && !f.IsConst;
                complete = true;
                kind = "Field";
                break;
            default:
                return false;
        }
        if (!Representable(value, compilation) || !read && !write)
            return false;
        string access = $"{Receiver(type, symbol.IsStatic)}.@{symbol.Name}";
        string getter = read ? $"static instance => {access}" : "null";
        string setter = write ? $"static (instance, value) => {access} = ({Name(value)})value!" : "null";
        members.AppendLine($"                new({Literal(symbol.Name)}, typeof({Name(value)}), MemberTypes.{kind}, {Bool(symbol.IsStatic)}, {getter}, {setter}),");
        return complete;
    }

    private static bool Accessible(ISymbol symbol) => symbol.DeclaredAccessibility == Accessibility.Public &&
        !symbol.HasUnsupportedMetadata && !ReflectionSymbols.IsObsolete(symbol);

    private static bool Representable(ITypeSymbol type, Compilation compilation) =>
        !type.IsRefLikeType && ReflectionSymbols.CanName(type, compilation);

    private static bool HasAttribute(ISymbol symbol, string name) => symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == name);

    private static bool Callable(IMethodSymbol m, Compilation compilation) =>
        Accessible(m) && (m.MethodKind == MethodKind.Constructor || m.CanBeReferencedByName) &&
        !m.IsGenericMethod && !m.ReturnsByRef && !m.ReturnsByRefReadonly && !m.IsConditional && !m.IsVararg &&
        !(m.IsStatic && (m.IsAbstract || m.IsVirtual)) && !m.IsPartialDefinition &&
        !HasAttribute(m, "System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute") &&
        (m.ReturnsVoid || Representable(m.ReturnType, compilation)) &&
        m.Parameters.All(p => p.RefKind is RefKind.None or RefKind.Ref or RefKind.Out or RefKind.In && Representable(p.Type, compilation));

    private static void EmitCall(StringBuilder output, INamedTypeSymbol owner, IMethodSymbol method, bool ctor)
    {
        var parameters = method.Parameters;
        string names = parameters.IsEmpty ? "global::System.Array.Empty<string>()" :
            $"new string[] {{ {string.Join(", ", parameters.Select(p => Literal(p.Name)))} }}";
        string types = parameters.IsEmpty ? "global::System.Type.EmptyTypes" :
            $"new Type[] {{ {string.Join(", ", parameters.Select(p => $"typeof({Name(p.Type)})" + (p.RefKind == RefKind.None ? "" : ".MakeByRefType()")))} }}";
        string target = ctor ? $"new {Name(owner)}" : $"{Receiver(owner, method.IsStatic)}.@{method.Name}";
        var locals = new StringBuilder();
        var copyBack = new StringBuilder();
        var arguments = new string[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            string cast = $"({Name(p.Type)})args[{i}]!";
            if (p.RefKind == RefKind.None)
            {
                arguments[i] = cast;
                continue;
            }
            string modifier = p.RefKind == RefKind.Out ? "out" : p.RefKind == RefKind.Ref ? "ref" : "in";
            arguments[i] = $"{modifier} p{i}";
            locals.Append($"{Name(p.Type)} p{i} = {(p.RefKind == RefKind.Out ? "default!" : cast)}; ");
            if (p.RefKind != RefKind.In)
                copyBack.Append($"args[{i}] = p{i}; ");
        }
        string call = $"{target}({string.Join(", ", arguments)})";
        bool returns = ctor || !method.ReturnsVoid;
        if (locals.Length != 0 || !returns)
        {
            string body = returns ? $"return {call};" : $"{call}; return null;";
            if (copyBack.Length != 0)
                body = $"try {{ {body} }} finally {{ {copyBack} }}";
            call = $"{{ {locals}{body} }}";
        }
        string bind = TypedDelegate(owner, method, ctor, returns);
        output.AppendLine($"                new({Literal(method.MetadataName)}, typeof({Name(ctor ? owner : method.ReturnType)}), {Bool(method.IsStatic)}, {names}, {types}, static (instance, args) => {call}, {bind}),");
    }

    private static string TypedDelegate(INamedTypeSymbol owner, IMethodSymbol method, bool ctor, bool returns)
    {
        bool receiver = !ctor && !method.IsStatic;
        int arity = method.Parameters.Length + (receiver ? 1 : 0);
        if (arity > 16 || receiver && owner.IsValueType || method.Parameters.Any(p => p.RefKind != RefKind.None))
            return "null";

        var nullableFormat = TypeFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
        var types = method.Parameters.Select(p => p.Type.ToDisplayString(nullableFormat)).ToList();
        var args = method.Parameters.Select((_, i) => $"p{i}").ToList();
        string target = ctor ? $"new {Name(owner)}" : $"{(receiver ? "instance" : Name(owner))}.@{method.Name}";
        string call = $"{target}({string.Join(", ", args)})";
        if (receiver)
        {
            types.Insert(0, Name(owner));
            args.Insert(0, "instance");
        }
        if (returns)
            types.Add(ctor ? Name(owner) : method.ReturnType.ToDisplayString(nullableFormat));
        string genericArgs = types.Count == 0 ? "" : $"<{string.Join(", ", types)}>";
        string signature = $"global::System.{(returns ? "Func" : "Action")}{genericArgs}";
        return $"static () => ({signature})(static ({string.Join(", ", args)}) => {call})";
    }}
