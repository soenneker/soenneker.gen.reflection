using System.Linq;
using System.Runtime.CompilerServices;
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
    // Use reference identity so nullability, tuple element names and aliases aren't conflated.
    private static readonly ConditionalWeakTable<ITypeSymbol, string> Names = new();
    private static readonly ConditionalWeakTable<ITypeSymbol, string> AnnotatedNames = new();

    internal static string AnnotatedName(ITypeSymbol type) =>
        AnnotatedNames.GetValue(type, static symbol => symbol.ToDisplayString(NullableFormat));

    internal static string Name(ITypeSymbol type) => type is INamedTypeSymbol { IsUnboundGenericType: true, OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }
        ? "global::System.Nullable<>" : Names.GetValue(type, static symbol => symbol.ToDisplayString(TypeFormat));
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);
    private static string Bool(bool value) => value ? "true" : "false";

    internal static bool Emit(StringBuilder output, INamedTypeSymbol type, Compilation compilation, int index, IEnumerable<IMethodSymbol> observed, AttributeDataEmitter attributes, Dictionary<ISymbol, string> memberAccess)
    {
        string owner = Name(type);
        var members = new List<string>();
        var memberOrder = new List<ISymbol>();
        var methodOrder = new List<IMethodSymbol>();
        var ctorOrder = new List<IMethodSymbol>();
        var indexerOrder = new List<IPropertySymbol>();
        var constructors = new List<string>();
        var methods = new List<string>();
        var events = new List<string>();
        var indexers = new List<string>();
        // Other generators may supply fields, required properties, or constructors to partial types.
        bool partial = type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword));
        bool complete = !partial && type.Locations.Any(l => l.IsInSource) &&
            !type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax { ParameterList: not null });
        bool required = false;
        for (var parent = type; parent != null && !required; parent = parent.BaseType)
            required = parent.GetMembers().Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true });

        void AppendPropertyMethods(IPropertySymbol property, string? indexerEntry)
        {
            Append(property.GetMethod, "Getter");
            if (property.SetMethod is { IsInitOnly: false } setter)
                Append(setter, "Setter");

            void Append(IMethodSymbol? accessor, string name)
            {
                if (accessor == null || !Accessible(accessor))
                    return;
                string entry = indexerEntry == null ? BuildCall(type, accessor, false, compilation, attributes) : $"{indexerEntry}.{name}!";
                methods.Add(entry);
                methodOrder.Add(accessor);
            }
        }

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
                    (ctor ? constructors : methods).Add(BuildCall(type, method, ctor, compilation, attributes));
                    (ctor ? ctorOrder : methodOrder).Add(method);
                }
            }
            else if (member is IPropertySymbol { IsIndexer: true } indexer)
            {
                complete = false; // An ordinary object setter cannot supply index arguments.
                int start = indexers.Count;
                EmitIndexer(indexers, type, indexer, compilation, attributes);
                if (indexers.Count != start)
                {
                    AppendPropertyMethods(indexer, $"IndexersTable.Items[{indexerOrder.Count}]");
                    indexerOrder.Add(indexer);
                }
            }
            else if (member is IFieldSymbol or IPropertySymbol)
            {
                if (member is IFieldSymbol { AssociatedSymbol: IPropertySymbol })
                    continue;
                int start = members.Count;
                bool usable = EmitMember(members, type, member, compilation, attributes);
                if (members.Count != start)
                {
                    memberOrder.Add(member);
                    if (member is IPropertySymbol property)
                        AppendPropertyMethods(property, null);
                }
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
                events.Add($"new({Literal(e.Name)}, typeof({handler}), {Bool(e.IsStatic)}, static (instance, d) => {access} += ({handler})d, static (instance, d) => {access} -= ({handler})d){attributes.Initializer(e, compilation)}");
            }
        }

        foreach (var method in observed)
            if (method.TypeArguments.All(t => Representable(t, compilation)) && Callable(method, compilation))
            {
                methods.Add(BuildCall(type, method, false, compilation, attributes));
                methodOrder.Add(method);
            }
        var nonPublic = NonPublicEmitter.Emit(output, type, compilation, index, attributes, memberAccess);
        output.AppendLine($"        private sealed partial class Plan{index} : GeneratedCompiledTypePlan");
        output.AppendLine("        {");
        output.AppendLine($"        internal static readonly GeneratedTypePlan Value = new Plan{index}();");
        output.AppendLine($"        static Plan{index}() {{ }}");
        output.AppendLine($"        private Plan{index}() : base(typeof({owner}), {Bool(complete)}) {{ }}");
        for (int i = 0; i < memberOrder.Count; i++)
            memberAccess.Add(memberOrder[i], $"Plan{index}.MembersTable.Items[{i}]");
        for (int i = 0; i < indexerOrder.Count; i++)
            memberAccess.Add(indexerOrder[i], $"Plan{index}.IndexersTable.Items[{i}]");
        output.AppendLine($"        public override bool TryGetProperties(BindingFlags flags, out global::System.Collections.Generic.IReadOnlyList<GeneratedProperty> properties) => PropertyViews{index}.TryGet(flags, out properties);");
        output.AppendLine($"        public override bool TryGetFields(BindingFlags flags, out global::System.Collections.Generic.IReadOnlyList<GeneratedDataMember> fields) => FieldViews{index}.TryGet(flags, out fields);");
        output.AppendLine($"        public override bool HasCompleteInstanceHierarchy => CompleteHierarchy{index};");
        MemberEnumerationQueryEmitter.EmitPlanCounts(output, type);
        Table(output, "GeneratedDataMember", "Members", members);
        if (!partial && type.TypeKind == TypeKind.Class && !type.IsAbstract && type.Locations.Any(l => l.IsInSource) &&
            type.InstanceConstructors.Count(c => c.DeclaredAccessibility == Accessibility.Public) == ctorOrder.Count)
        {
            output.AppendLine("            public override bool HasCompletePublicConstructors => true;");
            if (type.InstanceConstructors.Length == ctorOrder.Count)
                output.AppendLine("            public override bool HasCompleteInstanceConstructors => true;");
        }
        if (!partial && type.Locations.Any(location => location.IsInSource))
        {
            EmitCompleteMethodGroups(output, type, methodOrder, true);
            GenericMethodBindingEmitter.Emit(output, type, methodOrder);
        }
        if (ConstructorDispatchEmitter.Body(type, compilation) is { } activation)
        {
            output.AppendLine("        public override bool TryCreateInstance(object?[] arguments, out object? instance) {");
            output.AppendLine("            global::System.ArgumentNullException.ThrowIfNull(arguments);");
            output.AppendLine("            if (arguments.Length == 0) return TryCreateInstance(out instance);");
            output.Append(activation).AppendLine("        }");
        }
        Table(output, "GeneratedCall", "Constructors", constructors);
        Table(output, "GeneratedCall", "Methods", methods);
        for (int i = 0; i < methodOrder.Count; i++)
            if (!methodOrder[i].IsGenericMethod)
                memberAccess.Add(methodOrder[i], $"Plan{index}.MethodsTable.Items[{i}]");
        if (type.TypeKind == TypeKind.Delegate && methodOrder.Count != 0)
            output.AppendLine("            public override GeneratedCall DelegateInvoke => MethodsTable.Items[0];");
        if (type.TypeKind == TypeKind.Delegate && DelegateInvocationEmitter.Body(type, compilation) is { } delegateBody)
        {
            output.AppendLine("        public override bool TryDynamicInvoke(global::System.Delegate callback, object?[]? arguments, out object? result) {");
            output.AppendLine(delegateBody);
            output.AppendLine("        }");
        }
        Table(output, "GeneratedEvent", "Events", events);
        Table(output, "GeneratedIndexer", "Indexers", indexers);
        if (nonPublic != "GeneratedNonPublicMembers.Empty")
            Holder(output, "GeneratedNonPublicMembers", "NonPublic", nonPublic);
        var table = attributes.Table(type.GetAttributes(), compilation);
        if (table != null)
            output.AppendLine($"            public override global::System.Collections.Generic.IReadOnlyList<GeneratedAttributeData> Attributes => {table};");
        if (attributes.InheritedTable(type, compilation, table) is { } inherited)
            output.AppendLine($"            public override global::System.Collections.Generic.IReadOnlyList<GeneratedAttributeData> InheritedAttributes => {inherited};");
        NestedTypeQueryEmitter.EmitPlan(output, type, compilation);
        ShapeEmitter.Emit(output, type, compilation);
        if (type.EnumUnderlyingType != null) EnumEmitter.Emit(output, type);
        var genericCalls = methodOrder.Where(m => m.Arity == 1 && m.Parameters.IsEmpty).ToArray();
        if (genericCalls.Length != 0)
        {
            output.AppendLine("            public override bool TryInvokeGeneric(string name, Type genericArgument, object? instance, out object? result) {");
            output.AppendLine("                switch (name) {");
            foreach (var group in genericCalls.GroupBy(m => m.MetadataName))
            {
                output.AppendLine($"                case {Literal(group.Key)}:");
                foreach (var method in group)
                {
                    string direct = CallExpression(type, method, false, Receiver(type, method.IsStatic), System.Array.Empty<string>());
                    string invoke = method.ReturnsVoid ? direct + "; result = null;" : "result = " + direct + ";";
                    output.AppendLine($"                    if (object.ReferenceEquals(genericArgument, typeof({Name(method.TypeArguments[0])}))) {{ {invoke} return true; }}");
                }
                output.AppendLine("                    break;");
            }
            output.AppendLine("                } result = null; return false; }");
        }
        LookupEmitter.Emit(output, memberOrder, methodOrder, ctorOrder, indexerOrder);
        output.AppendLine("        }");
        return complete;
    }

    private static void Table(StringBuilder output, string elementType, string name, List<string> items)
    {
        if (items.Count == 0)
            return;
        string list = $"global::System.Collections.Generic.IReadOnlyList<{elementType}>";
        output.AppendLine($"            public override {list} {name} => {name}Table.Data;");
        output.AppendLine($"            internal static class {name}Table {{");
        output.AppendLine($"                internal static readonly {elementType}[] Items = new {elementType}[] {{");
        foreach (string item in items)
            output.Append("                ").Append(item).AppendLine(",");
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

    private static bool EmitMember(List<string> members, INamedTypeSymbol type, ISymbol symbol, Compilation compilation, AttributeDataEmitter attributes)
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
        string setter = write ? $"static (instance, value) => {access} = ({AnnotatedName(value)})value!" : "null";
        var extra = MemberInitializer(value, write ? item => $"{access} = {item}" : null);
        if (read && symbol is IPropertySymbol { IsStatic: true })
            extra += $", StaticPropertyGetter = static () => {{ try {{ return {access}; }} catch (global::System.Exception error) {{ throw new global::System.Reflection.TargetInvocationException(error); }} }}";
        if (read && symbol is IPropertySymbol { IsStatic: false })
            extra += $", InstancePropertyGetter = static instance => {{ if (instance is not {Name(type)}) throw new global::System.Reflection.TargetException(); try {{ return {access}; }} catch (global::System.Exception error) {{ throw new global::System.Reflection.TargetInvocationException(error); }} }}";
        members.Add($"{MemberConstructor(value, compilation)}{Literal(symbol.Name)}, typeof({Name(value)}), MemberTypes.{kind}, {Bool(symbol.IsStatic)}, {getter}, {setter}){attributes.Initializer(symbol, compilation, extra)}");
        return complete;
    }

    internal static string MemberConstructor(ITypeSymbol type, Compilation compilation)
    {
        if (type is IArrayTypeSymbol array)
        {
            var leaf = ShapeEmitter.InnermostElement(array);
            return $"new GeneratedArrayDataMember(typeof({Name(array.ElementType)}), {array.Rank}, {Bool(array.IsSZArray)}, typeof({Name(leaf)}), {ShapeEmitter.Traits(leaf)}, ";
        }
        if (type is not INamedTypeSymbol { IsGenericType: true } named) return "new(";
        var args = ShapeEmitter.GenericArguments(named);
        return args.Count is 1 or 2 && args.All(arg => MemberAccessorsGenerator.DispatchArgument(arg, compilation))
            ? $"new GeneratedDataMember<{string.Join(", ", args.Select(Name))}>(" : "new(";
    }

    internal static string MemberInitializer(ITypeSymbol type, System.Func<string, string>? assign)
    {
        string traits = "ValueTypeTraits = " + ShapeEmitter.Traits(type);
        if (type is INamedTypeSymbol { IsGenericType: true } generic)
            traits += $", GenericTypeDefinition = typeof({Name(generic.ConstructUnboundGenericType())})";
        if (assign == null) return traits;
        var nullable = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } named ? named.TypeArguments[0] : null;
        string clear = type.IsReferenceType || nullable != null ? $"if (value is null) {{ {assign("default!")}; return true; }} " : "";
        return traits + $", CheckedSetter = static (instance, value) => {{ if (value is {AnnotatedName((nullable ?? type).WithNullableAnnotation(NullableAnnotation.NotAnnotated))} item) {{ {assign("item")}; return true; }} {clear}return false; }}";
    }

    private static bool Accessible(ISymbol symbol) => symbol.DeclaredAccessibility == Accessibility.Public &&
        !symbol.HasUnsupportedMetadata && !ReflectionSymbols.IsObsolete(symbol);

    private static bool Representable(ITypeSymbol type, Compilation compilation) =>
        !type.IsRefLikeType && ReflectionSymbols.CanName(type, compilation);

    private static bool HasAttribute(ISymbol symbol, string name)
    {
        foreach (var attribute in symbol.GetAttributes())
            if (attribute.AttributeClass?.ToDisplayString() == name)
                return true;
        return false;
    }

    private static bool Callable(IMethodSymbol m, Compilation compilation) =>
        Accessible(m) && (m.MethodKind == MethodKind.Constructor || m.CanBeReferencedByName) &&
        !m.ReturnsByRef && !m.ReturnsByRefReadonly && !m.IsConditional && !m.IsVararg &&
        !(m.IsStatic && (m.IsAbstract || m.IsVirtual)) && !m.IsPartialDefinition &&
        !HasAttribute(m, "System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute") &&
        (m.ReturnsVoid || Representable(m.ReturnType, compilation)) &&
        m.Parameters.All(p => p.RefKind is RefKind.None or RefKind.Ref or RefKind.Out or RefKind.In && Representable(p.Type, compilation));

    private static void EmitIndexer(List<string> output, INamedTypeSymbol owner, IPropertySymbol property, Compilation compilation, AttributeDataEmitter attributes)
    {
        if (!Accessible(property) || property.IsStatic || property.ReturnsByRef || property.ReturnsByRefReadonly ||
            !Representable(property.Type, compilation) || property.Parameters.Any(p => p.RefKind != RefKind.None || !Representable(p.Type, compilation)))
            return;
        string getter = property.GetMethod is { } get && Accessible(get) ? BuildCall(owner, get, false, compilation, attributes) : "null";
        string setter = property.SetMethod is { IsInitOnly: false } set && Accessible(set) ? BuildCall(owner, set, false, compilation, attributes) : "null";
        if (getter != "null" || setter != "null")
            output.Add($"new({Literal(property.MetadataName)}, typeof({Name(property.Type)}), {getter}, {setter}){attributes.Initializer(property, compilation)}");
    }

    private static string CallExpression(INamedTypeSymbol owner, IMethodSymbol method, bool ctor, string receiver, string[] args)
    {
        if (method.AssociatedSymbol is IPropertySymbol property)
        {
            string access = property.IsIndexer ? $"{receiver}[{string.Join(", ", args.Take(property.Parameters.Length))}]" : $"{receiver}.@{property.Name}";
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
        string names, types;
        if (parameters.IsEmpty)
        {
            names = "global::System.Array.Empty<string>()";
            types = "global::System.Type.EmptyTypes";
        }
        else if (parameters.Length == 1)
        {
            IParameterSymbol parameter = parameters[0];
            names = $"new string[] {{ {Literal(parameter.Name)} }}";
            types = $"new Type[] {{ typeof({Name(parameter.Type)}){(parameter.RefKind == RefKind.None ? "" : ".MakeByRefType()")} }}";
        }
        else
        {
            names = $"new string[] {{ {string.Join(", ", parameters.Select(p => Literal(p.Name)))} }}";
            types = $"new Type[] {{ {string.Join(", ", parameters.Select(p => $"typeof({Name(p.Type)})" + (p.RefKind == RefKind.None ? "" : ".MakeByRefType()")))} }}";
        }

        StringBuilder? locals = null;
        StringBuilder? copyBack = null;
        var arguments = parameters.IsEmpty ? System.Array.Empty<string>() : new string[parameters.Length];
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
            (locals ??= new StringBuilder()).Append($"{AnnotatedName(localType)} p{i} = {(p.RefKind == RefKind.Out ? "default!" : cast)}; ");
            if (p.RefKind != RefKind.In)
                (copyBack ??= new StringBuilder()).Append($"args[{i}] = p{i}; ");
        }
        string call = CallExpression(owner, method, ctor, Receiver(owner, method.IsStatic), arguments);
        bool returns = ctor || !method.ReturnsVoid;
        if (locals != null || !returns)
        {
            string body = returns ? $"return {call};" : $"{call}; return null;";
            if (copyBack != null)
                body = $"try {{ {body} }} finally {{ {copyBack} }}";
            call = $"{{ {locals}{body} }}";
        }
        string bind = TypedDelegate(owner, method, ctor, returns);
        string genericTypes = method.IsGenericMethod
            ? $", new Type[] {{ {string.Join(", ", method.TypeArguments.Select(t => $"typeof({Name(t)})"))} }}" : "";
        string? fixedArityInvoker = null;
        if (parameters.Length is >= 1 and <= 8 && parameters.All(p => p.RefKind == RefKind.None))
        {
            for (int i = 0; i < parameters.Length; i++)
                arguments[i] = $"({AnnotatedName(parameters[i].Type)})arg{i}!";
            string direct = CallExpression(owner, method, ctor, Receiver(owner, method.IsStatic), arguments);
            if (!returns)
                direct = $"{{ {direct}; return null; }}";
            fixedArityInvoker = FixedInvoker(parameters.Length, direct);
        }
        return $"new({Literal(method.MetadataName)}, typeof({Name(ctor ? owner : method.ReturnType)}), {Bool(method.IsStatic)}, {names}, {types}, static (instance, args) => {call}, {bind}{genericTypes}){attributes.Initializer(method, compilation, fixedArityInvoker)}";
    }

    internal static void EmitCompleteMethodGroups(StringBuilder output, INamedTypeSymbol type, IEnumerable<IMethodSymbol> methods, bool publicMethods)
    {
        var emitted = new HashSet<IMethodSymbol>(methods, SymbolEqualityComparer.Default);
        if (emitted.Count == 0) return;
        var names = type.GetMembers().OfType<IMethodSymbol>()
            .Where(m => (m.DeclaredAccessibility == Accessibility.Public) == publicMethods && !m.IsGenericMethod)
            .GroupBy(m => m.MetadataName).Where(group => group.All(emitted.Contains))
            .Select(group => Literal(group.Key)).ToArray();
        if (publicMethods)
        {
            var declarations = type.GetMembers().OfType<IMethodSymbol>()
                .Where(m => m.DeclaredAccessibility == Accessibility.Public && !m.IsGenericMethod)
                .ToLookup(m => m.MetadataName);
            var unique = methods.Select((method, index) => (method, index))
                .Where(entry => !entry.method.IsGenericMethod && declarations[entry.method.MetadataName].Count() == 1).ToArray();
            if (unique.Length != 0)
            {
                output.AppendLine("            protected override GeneratedCall? BindUniquePublicMethod(string name) => name switch {");
                foreach (var entry in unique)
                    output.AppendLine($"                {Literal(entry.method.MetadataName)} => MethodsTable.Items[{entry.index}],");
                output.AppendLine("                _ => null };");
            }
        }
        if (names.Length != 0)
            output.AppendLine($"            protected override bool HasComplete{(publicMethods ? "Public" : "NonPublic")}MethodGroup(string name) => name is {string.Join(" or ", names)};");
    }

    internal static string FixedInvoker(int arity, string body) => arity <= 4
        ? $"FixedArityInvoker = static (instance, arg0, arg1, arg2, arg3) => {body}"
        : $"ExtendedArityInvoker = static (instance, arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7) => {body}";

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
