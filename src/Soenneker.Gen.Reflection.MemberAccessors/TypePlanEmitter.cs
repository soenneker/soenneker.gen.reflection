using System.Linq;
using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class TypePlanEmitter
{
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.ExpandValueTuple);
    private static readonly SymbolDisplayFormat NullableFormat =
        TypeFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
    private static string AnnotatedName(ITypeSymbol type) => type.ToDisplayString(NullableFormat);

    internal static string Name(ITypeSymbol type) => type is INamedTypeSymbol { IsUnboundGenericType: true, OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }
        ? "global::System.Nullable<>" : type.ToDisplayString(TypeFormat);
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);
    private static string Bool(bool value) => value ? "true" : "false";

    internal static bool Emit(StringBuilder output, INamedTypeSymbol type, Compilation compilation, int index, IEnumerable<IMethodSymbol> observed, AttributeDataEmitter attributes, Dictionary<ISymbol, string> memberAccess)
    {
        string owner = Name(type);
        var members = new StringBuilder();
        var memberOrder = new List<ISymbol>();
        var methodOrder = new List<IMethodSymbol>();
        var ctorOrder = new List<IMethodSymbol>();
        var indexerOrder = new List<IPropertySymbol>();
        var constructors = new StringBuilder();
        var methods = new StringBuilder();
        var events = new StringBuilder();
        var indexers = new StringBuilder();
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
                if (type.TypeKind == TypeKind.Delegate && method.MethodKind != MethodKind.DelegateInvoke)
                    continue;
                if (ctor && (type.IsAbstract || partial || required && !HasAttribute(method, "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute")))
                    continue;
                if ((ctor || method.MethodKind is MethodKind.Ordinary or MethodKind.DelegateInvoke) && !method.IsGenericMethod && Callable(method, compilation))
                {
                    (ctor ? constructors : methods).AppendLine($"                {BuildCall(type, method, ctor, compilation, attributes)},");
                    (ctor ? ctorOrder : methodOrder).Add(method);
                }
            }
            else if (member is IPropertySymbol { IsIndexer: true } indexer)
            {
                complete = false; // An ordinary object setter cannot supply index arguments.
                int start = indexers.Length;
                EmitIndexer(indexers, type, indexer, compilation, attributes);
                if (indexers.Length != start) indexerOrder.Add(indexer);
            }
            else if (member is IFieldSymbol or IPropertySymbol)
            {
                if (member is IFieldSymbol { AssociatedSymbol: IPropertySymbol })
                    continue;
                int start = members.Length;
                bool usable = EmitMember(members, type, member, compilation, attributes);
                if (members.Length != start) memberOrder.Add(member);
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
                events.AppendLine($"                new({Literal(e.Name)}, typeof({handler}), {Bool(e.IsStatic)}, static (instance, d) => {access} += ({handler})d, static (instance, d) => {access} -= ({handler})d){attributes.Initializer(e, compilation)},");
            }
        }

        foreach (var method in observed)
            if (method.TypeArguments.All(t => Representable(t, compilation)) && Callable(method, compilation))
            {
                methods.AppendLine($"                {BuildCall(type, method, false, compilation, attributes)},");
                methodOrder.Add(method);
            }
        var nonPublic = NonPublicEmitter.Emit(output, type, compilation, index, attributes, memberAccess);
        output.AppendLine($"        private sealed class Plan{index} : GeneratedCompiledTypePlan");
        output.AppendLine("        {");
        output.AppendLine($"        internal static readonly GeneratedTypePlan Value = new Plan{index}();");
        output.AppendLine($"        static Plan{index}() {{ }}");
        output.AppendLine($"        private Plan{index}() : base(typeof({owner}), {Bool(complete)}) {{ }}");
        for (int i = 0; i < memberOrder.Count; i++)
            memberAccess.Add(memberOrder[i], $"Plan{index}.Value.Members[{i}]");
        for (int i = 0; i < indexerOrder.Count; i++)
            memberAccess.Add(indexerOrder[i], $"Plan{index}.Value.Indexers[{i}]");
        output.AppendLine($"        public override bool TryGetProperties(BindingFlags flags, out global::System.Collections.Generic.IReadOnlyList<GeneratedProperty> properties) => PropertyViews{index}.TryGet(flags, out properties);");
        output.AppendLine($"        public override bool TryGetFields(BindingFlags flags, out global::System.Collections.Generic.IReadOnlyList<GeneratedDataMember> fields) => FieldViews{index}.TryGet(flags, out fields);");
        output.AppendLine($"        public override bool HasCompleteInstanceHierarchy => CompleteHierarchy{index};");
        Table(output, "GeneratedDataMember", "Members", members);
        if (!partial && type.TypeKind == TypeKind.Class && !type.IsAbstract && type.Locations.Any(l => l.IsInSource) &&
            type.InstanceConstructors.Count(c => c.DeclaredAccessibility == Accessibility.Public) == ctorOrder.Count)
            output.AppendLine("            public override bool HasCompletePublicConstructors => true;");
        Table(output, "GeneratedCall", "Constructors", constructors);
        Table(output, "GeneratedCall", "Methods", methods);
        if (type.TypeKind == TypeKind.Delegate && methodOrder.Count != 0)
            output.AppendLine("            public override GeneratedCall DelegateInvoke => MethodsTable.Items[0];");
        Table(output, "GeneratedEvent", "Events", events);
        Table(output, "GeneratedIndexer", "Indexers", indexers);
        if (nonPublic != "GeneratedNonPublicMembers.Empty")
            Holder(output, "GeneratedNonPublicMembers", "NonPublic", nonPublic);
        var table = attributes.Table(type.GetAttributes(), compilation);
        if (table != null)
            output.AppendLine($"            public override global::System.Collections.Generic.IReadOnlyList<GeneratedAttributeData> Attributes => {table};");
        if (attributes.InheritedTable(type, compilation, table) is { } inherited)
            output.AppendLine($"            public override global::System.Collections.Generic.IReadOnlyList<GeneratedAttributeData> InheritedAttributes => {inherited};");
        ShapeEmitter.Emit(output, type, compilation);
        if (type.EnumUnderlyingType != null) EnumEmitter.Emit(output, type);
        LookupEmitter.Emit(output, memberOrder, methodOrder, ctorOrder, indexerOrder);
        output.AppendLine("        }");
        return complete;
    }

    private static void Table(StringBuilder output, string elementType, string name, StringBuilder items)
    {
        if (items.Length == 0)
            return;
        string list = $"global::System.Collections.Generic.IReadOnlyList<{elementType}>";
        output.AppendLine($"            public override {list} {name} => {name}Table.Data;");
        output.AppendLine($"            private static class {name}Table {{");
        output.AppendLine($"                internal static readonly {elementType}[] Items = new {elementType}[] {{");
        output.Append(items);
        output.AppendLine("                };");
        output.AppendLine($"                internal static readonly {list} Data = global::System.Array.AsReadOnly(Items);");
        output.AppendLine($"                static {name}Table() {{ }}");
        output.AppendLine("            }");
    }

    internal static void Holder(StringBuilder output, string type, string name, string expression)
    {
        output.AppendLine($"            public override {type} {name} => {name}Table.Data;");
        output.AppendLine($"            private static class {name}Table {{");
        output.AppendLine($"                internal static readonly {type} Data = {expression};");
        output.AppendLine($"                static {name}Table() {{ }}");
        output.AppendLine("            }");
    }

    private static string Receiver(INamedTypeSymbol type, bool isStatic)
    {
        string owner = AnnotatedName(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
        if (isStatic)
            return owner;
        return type.IsValueType ? $"global::System.Runtime.CompilerServices.Unsafe.Unbox<{owner}>(instance!)" : $"(({owner})instance!)";
    }

    private static bool EmitMember(StringBuilder members, INamedTypeSymbol type, ISymbol symbol, Compilation compilation, AttributeDataEmitter attributes)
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
        members.AppendLine($"                new({Literal(symbol.Name)}, typeof({Name(value)}), MemberTypes.{kind}, {Bool(symbol.IsStatic)}, {getter}, {setter}){attributes.Initializer(symbol, compilation)},");
        return complete;
    }

    private static bool Accessible(ISymbol symbol) => symbol.DeclaredAccessibility == Accessibility.Public &&
        !symbol.HasUnsupportedMetadata && !ReflectionSymbols.IsObsolete(symbol);

    private static bool Representable(ITypeSymbol type, Compilation compilation) =>
        !type.IsRefLikeType && ReflectionSymbols.CanName(type, compilation);

    private static bool HasAttribute(ISymbol symbol, string name) => symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == name);

    private static bool Callable(IMethodSymbol m, Compilation compilation) =>
        Accessible(m) && (m.MethodKind == MethodKind.Constructor || m.CanBeReferencedByName) &&
        !m.ReturnsByRef && !m.ReturnsByRefReadonly && !m.IsConditional && !m.IsVararg &&
        !(m.IsStatic && (m.IsAbstract || m.IsVirtual)) && !m.IsPartialDefinition &&
        !HasAttribute(m, "System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute") &&
        (m.ReturnsVoid || Representable(m.ReturnType, compilation)) &&
        m.Parameters.All(p => p.RefKind is RefKind.None or RefKind.Ref or RefKind.Out or RefKind.In && Representable(p.Type, compilation));

    private static void EmitIndexer(StringBuilder output, INamedTypeSymbol owner, IPropertySymbol property, Compilation compilation, AttributeDataEmitter attributes)
    {
        if (!Accessible(property) || property.IsStatic || property.ReturnsByRef || property.ReturnsByRefReadonly ||
            !Representable(property.Type, compilation) || property.Parameters.Any(p => p.RefKind != RefKind.None || !Representable(p.Type, compilation)))
            return;
        string getter = property.GetMethod is { } get && Accessible(get) ? BuildCall(owner, get, false, compilation, attributes) : "null";
        string setter = property.SetMethod is { IsInitOnly: false } set && Accessible(set) ? BuildCall(owner, set, false, compilation, attributes) : "null";
        if (getter != "null" || setter != "null")
            output.AppendLine($"                new({Literal(property.MetadataName)}, typeof({Name(property.Type)}), {getter}, {setter}){attributes.Initializer(property, compilation)},");
    }

    private static string CallExpression(INamedTypeSymbol owner, IMethodSymbol method, bool ctor, string receiver, string[] args)
    {
        if (method.AssociatedSymbol is IPropertySymbol { IsIndexer: true } property)
        {
            string access = $"{receiver}[{string.Join(", ", args.Take(property.Parameters.Length))}]";
            return method.MethodKind == MethodKind.PropertySet ? $"{access} = {args[args.Length - 1]}" : access;
        }
        string target = ctor ? $"new {Name(owner)}" : $"{receiver}.@{method.Name}";
        if (method.IsGenericMethod)
            target += $"<{string.Join(", ", method.TypeArguments.Select(AnnotatedName))}>";
        return $"{target}({string.Join(", ", args)})";
    }

    private static string BuildCall(INamedTypeSymbol owner, IMethodSymbol method, bool ctor, Compilation compilation, AttributeDataEmitter attributes)
    {
        var parameters = method.Parameters;
        string names = parameters.IsEmpty ? "global::System.Array.Empty<string>()" :
            $"new string[] {{ {string.Join(", ", parameters.Select(p => Literal(p.Name)))} }}";
        string types = parameters.IsEmpty ? "global::System.Type.EmptyTypes" :
            $"new Type[] {{ {string.Join(", ", parameters.Select(p => $"typeof({Name(p.Type)})" + (p.RefKind == RefKind.None ? "" : ".MakeByRefType()")))} }}";

        var locals = new StringBuilder();
        var copyBack = new StringBuilder();
        var arguments = new string[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            string cast = $"({AnnotatedName(p.Type)})args[{i}]!";
            if (p.RefKind == RefKind.None)
            {
                arguments[i] = cast;
                continue;
            }
            string modifier = p.RefKind == RefKind.Out ? "out" : p.RefKind == RefKind.Ref ? "ref" : "in";
            arguments[i] = $"{modifier} p{i}";
            // An out parameter annotated MaybeNullWhen can assign null even when its declared type is nonnullable.
            var localType = p.RefKind == RefKind.Out && p.Type.IsReferenceType ? p.Type.WithNullableAnnotation(NullableAnnotation.Annotated) : p.Type;
            locals.Append($"{AnnotatedName(localType)} p{i} = {(p.RefKind == RefKind.Out ? "default!" : cast)}; ");
            if (p.RefKind != RefKind.In)
                copyBack.Append($"args[{i}] = p{i}; ");
        }
        string call = CallExpression(owner, method, ctor, Receiver(owner, method.IsStatic), arguments);
        bool returns = ctor || !method.ReturnsVoid;
        if (locals.Length != 0 || !returns)
        {
            string body = returns ? $"return {call};" : $"{call}; return null;";
            if (copyBack.Length != 0)
                body = $"try {{ {body} }} finally {{ {copyBack} }}";
            call = $"{{ {locals}{body} }}";
        }
        string bind = TypedDelegate(owner, method, ctor, returns);
        string genericTypes = method.IsGenericMethod
            ? $", new Type[] {{ {string.Join(", ", method.TypeArguments.Select(t => $"typeof({Name(t)})"))} }}" : "";
        string? fixedArityInvoker = null;
        if (parameters.Length is >= 1 and <= 4 && parameters.All(p => p.RefKind == RefKind.None))
        {
            var directArgs = parameters.Select((p, i) => $"({AnnotatedName(p.Type)})arg{i}!").ToArray();
            string direct = CallExpression(owner, method, ctor, Receiver(owner, method.IsStatic), directArgs);
            if (!returns)
                direct = $"{{ {direct}; return null; }}";
            fixedArityInvoker = $"FixedArityInvoker = static (instance, arg0, arg1, arg2, arg3) => {direct}";
        }
        return $"new({Literal(method.MetadataName)}, typeof({Name(ctor ? owner : method.ReturnType)}), {Bool(method.IsStatic)}, {names}, {types}, static (instance, args) => {call}, {bind}{genericTypes}){attributes.Initializer(method, compilation, fixedArityInvoker)}";
    }

    private static string TypedDelegate(INamedTypeSymbol owner, IMethodSymbol method, bool ctor, bool returns)
    {
        bool receiver = !ctor && !method.IsStatic;
        int arity = method.Parameters.Length + (receiver ? 1 : 0);
        if (arity > 16 || receiver && owner.IsValueType || method.Parameters.Any(p => p.RefKind != RefKind.None))
            return "null";

        var types = method.Parameters.Select(p => AnnotatedName(p.Type)).ToList();
        var args = method.Parameters.Select((_, i) => $"p{i}").ToList();
        string call = CallExpression(owner, method, ctor, receiver ? "instance" : Name(owner), args.ToArray());
        if (receiver)
        {
            types.Insert(0, AnnotatedName(owner.WithNullableAnnotation(NullableAnnotation.NotAnnotated)));
            args.Insert(0, "instance");
        }
        if (returns)
            types.Add(ctor ? Name(owner) : AnnotatedName(method.ReturnType));
        string genericArgs = types.Count == 0 ? "" : $"<{string.Join(", ", types)}>";
        string signature = $"global::System.{(returns ? "Func" : "Action")}{genericArgs}";
        return $"static () => ({signature})(static ({string.Join(", ", args)}) => {call})";
    }
}
