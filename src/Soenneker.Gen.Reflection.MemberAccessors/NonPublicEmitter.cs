using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class NonPublicEmitter
{
    private const string UnsafeAccessor = "global::System.Runtime.CompilerServices.UnsafeAccessor";
    private const string Kind = "global::System.Runtime.CompilerServices.UnsafeAccessorKind.";

    internal static string Emit(StringBuilder source, INamedTypeSymbol type, Compilation compilation, int typeIndex, AttributeDataEmitter attributes, Dictionary<ISymbol, string> memberAccess)
    {
        // Private metadata imported from references is incomplete. Generic owners require stubs with matching generic constraints.
        if (!type.Locations.Any(l => l.IsInSource) || type.IsStatic || type.ContainingType?.IsGenericType == true || type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
            return "GeneratedNonPublicMembers.Empty";
        var fields = new List<string>();
        var methods = new List<string>();
        var ctors = new List<string>();
        var methodSymbols = new List<IMethodSymbol>();
        string owner = TypePlanEmitter.Name(type);
        string openOwner = TypePlanEmitter.Name(type.OriginalDefinition);
        string group = $"PrivateAccess{typeIndex}";
        var stubs = new StringBuilder();
        string prefix = "";
        if (type.IsGenericType)
        {
            var parameters = type.OriginalDefinition.TypeParameters;
            if (parameters.Any(p => p.AllowsRefLikeType || p.ConstraintTypes.Any(t => !NameableConstraint(t, compilation))))
                return "GeneratedNonPublicMembers.Empty";
            string definitions = string.Join(", ", parameters.Select(p => "@" + p.Name));
            stubs.AppendLine($"        private static class {group}<{definitions}>");
            foreach (var parameter in parameters)
            {
                var constraints = new List<string>();
                if (parameter.HasUnmanagedTypeConstraint) constraints.Add("unmanaged");
                else if (parameter.HasValueTypeConstraint) constraints.Add("struct");
                else if (parameter.HasReferenceTypeConstraint) constraints.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
                else if (parameter.HasNotNullConstraint) constraints.Add("notnull");
                constraints.AddRange(parameter.ConstraintTypes.Select(TypePlanEmitter.Name));
                if (parameter.HasConstructorConstraint && !parameter.HasValueTypeConstraint && !parameter.HasUnmanagedTypeConstraint)
                    constraints.Add("new()");
                if (constraints.Count != 0)
                    stubs.AppendLine($"            where @{parameter.Name} : {string.Join(", ", constraints)}");
            }
            stubs.AppendLine("        {");
            prefix = $"{group}<{string.Join(", ", type.TypeArguments.Select(TypePlanEmitter.Name))}>.";
        }
        int index = 0;
        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared && member is not IFieldSymbol || member.HasUnsupportedMetadata || ReflectionSymbols.IsObsolete(member))
                continue;
            string stub = $"Access_{typeIndex}_{index++}";
            string invoke = prefix + stub;
            string receiver = member.IsStatic ? $"default({owner})!" : type.IsValueType
                ? $"ref global::System.Runtime.CompilerServices.Unsafe.Unbox<{owner}>(instance!)" : $"({owner})instance!";
            string self = !member.IsStatic && type.IsValueType ? $"ref {openOwner} self" : $"{openOwner} self";
            string literal = SymbolDisplay.FormatLiteral(member.MetadataName, true);
            string isStatic = member.IsStatic ? "true" : "false";

            bool Supported(ITypeSymbol t) => !t.IsRefLikeType && ReflectionSymbols.CanName(t, compilation);
            bool Hidden(ISymbol s) => s.DeclaredAccessibility is Accessibility.Private or Accessibility.Internal
                or Accessibility.Protected or Accessibility.ProtectedAndInternal or Accessibility.ProtectedOrInternal;

            void Stub(string kind, string metadataName, string returnType, string id, string signature)
            {
                stubs.AppendLine($"        [{UnsafeAccessor}({Kind}{kind}, Name = {SymbolDisplay.FormatLiteral(metadataName, true)})]");
                stubs.AppendLine($"        internal static extern {returnType} {id}({signature});");
            }

            if (member is IFieldSymbol f && Hidden(f) && !f.IsFixedSizeBuffer && !f.IsConst && !f.IsVolatile && Supported(f.Type))
            {
                string value = TypePlanEmitter.Name(f.Type);
                Stub(f.IsStatic ? "StaticField" : "Field", f.MetadataName, "ref " + TypePlanEmitter.AnnotatedName(f.OriginalDefinition.Type), stub, self);
                string write = f.IsReadOnly ? "null" : $"static (instance, value) => {invoke}({receiver}) = ({TypePlanEmitter.AnnotatedName(f.Type)})value!";
                memberAccess.Add(f, $"Plan{typeIndex}.Value.NonPublic.Members[{fields.Count}]");
                var extra = TypePlanEmitter.MemberInitializer(f.Type, f.IsReadOnly ? null : item => $"{invoke}({receiver}) = {item}");
                fields.Add($"{TypePlanEmitter.MemberConstructor(f.Type, compilation)}{literal}, typeof({value}), MemberTypes.Field, {isStatic}, static instance => {invoke}({receiver}), {write}){attributes.Initializer(f, compilation, extra)}");
            }
            else if (member is IPropertySymbol p && !p.IsIndexer && !p.ReturnsByRef && !p.ReturnsByRefReadonly && Supported(p.Type))
            {
                string value = TypePlanEmitter.Name(p.Type);
                string getter = "null", setter = "null";
                string kind = p.IsStatic ? "StaticMethod" : "Method";
                if (p.GetMethod is { } get && Hidden(get) && Ordinary(get))
                {
                    Stub(kind, get.MetadataName, TypePlanEmitter.AnnotatedName(p.OriginalDefinition.Type), stub + "Get", self);
                    getter = $"static instance => {invoke}Get({receiver})";
                }
                if (p.SetMethod is { IsInitOnly: false } set && Hidden(set) && Ordinary(set))
                {
                    Stub(kind, set.MetadataName, "void", stub + "Set", $"{self}, {TypePlanEmitter.AnnotatedName(p.OriginalDefinition.Type)} value");
                    setter = $"static (instance, value) => {invoke}Set({receiver}, ({TypePlanEmitter.AnnotatedName(p.Type)})value!)";
                }
                if (getter != "null" || setter != "null")
                {
                    if (p.DeclaredAccessibility != Accessibility.Public)
                        memberAccess.Add(p, $"Plan{typeIndex}.Value.NonPublic.Members[{fields.Count}]");
                    var extra = TypePlanEmitter.MemberInitializer(p.Type, setter == "null" ? null : item => $"{invoke}Set({receiver}, {item})");
                    fields.Add($"{TypePlanEmitter.MemberConstructor(p.Type, compilation)}{literal}, typeof({value}), MemberTypes.Property, {isStatic}, {getter}, {setter}){attributes.Initializer(p, compilation, extra)}");
                }
            }
            else if (member is IMethodSymbol m && Hidden(m) && Ordinary(m) && m.MethodKind is MethodKind.Constructor or MethodKind.Ordinary &&
                     !m.IsGenericMethod && (m.ReturnsVoid || Supported(m.ReturnType)) &&
                     m.Parameters.All(p => p.RefKind == RefKind.None && Supported(p.Type)))
            {
                bool ctor = m.MethodKind == MethodKind.Constructor;
                if (ctor && type.IsAbstract || !ctor && !m.CanBeReferencedByName)
                    continue;
                string result = ctor ? owner : TypePlanEmitter.Name(m.ReturnType);
                var signature = m.OriginalDefinition.Parameters.Select((p, i) => $"{TypePlanEmitter.Name(p.Type)} p{i}").ToList();
                if (ctor)
                {
                    stubs.AppendLine($"        [{UnsafeAccessor}({Kind}Constructor)]");
                    stubs.AppendLine($"        internal static extern {openOwner} {stub}({string.Join(", ", signature)});");
                }
                else
                {
                    signature.Insert(0, self);
                    Stub(m.IsStatic ? "StaticMethod" : "Method", m.MetadataName, TypePlanEmitter.Name(m.OriginalDefinition.ReturnType), stub, string.Join(", ", signature));
                }
                string Call(bool fixedArity)
                {
                    var args = m.Parameters.Select((p, i) =>
                        $"({TypePlanEmitter.AnnotatedName(p.Type)}){(fixedArity ? $"arg{i}" : $"args[{i}]")}!").ToList();
                    if (!ctor) args.Insert(0, receiver);
                    string expression = $"{invoke}({string.Join(", ", args)})";
                    return !ctor && m.ReturnsVoid ? $"{{ {expression}; return null; }}" : expression;
                }
                string? fixedInvoker = m.Parameters.Length is >= 1 and <= 8
                    ? TypePlanEmitter.FixedInvoker(m.Parameters.Length, Call(true)) : null;
                string names = string.Join(", ", m.Parameters.Select(p => SymbolDisplay.FormatLiteral(p.Name, true)));
                string types = string.Join(", ", m.Parameters.Select(p => $"typeof({TypePlanEmitter.Name(p.Type)})"));
                if (!ctor) methodSymbols.Add(m);
                (ctor ? ctors : methods).Add($"new({literal}, typeof({result}), {isStatic}, new string[] {{ {names} }}, new Type[] {{ {types} }}, static (instance, args) => {Call(false)}){attributes.Initializer(m, compilation, fixedInvoker)}");
            }
        }
        if (fields.Count + methods.Count + ctors.Count == 0)
            return "GeneratedNonPublicMembers.Empty";
        if (type.IsGenericType) stubs.AppendLine("        }");
        source.Append(stubs);
        if ((ctors.Count != 0 || methods.Count != 0) && !AttributePresenceEmitter.IsPartial(type))
        {
            source.AppendLine($"        private sealed partial class Plan{typeIndex} {{");
            if (ctors.Count != 0 && ctors.Count == type.InstanceConstructors.Count(c => c.DeclaredAccessibility != Accessibility.Public))
                source.AppendLine("            protected override bool HasCompleteNonPublicConstructors => true;");
            TypePlanEmitter.EmitCompleteMethodGroups(source, type, methodSymbols, false);
            source.AppendLine("        }");
        }
        return $"new GeneratedNonPublicMembers({Array("GeneratedDataMember", fields)}, {Array("GeneratedCall", ctors)}, {Array("GeneratedCall", methods)})";
    }

    private static bool NameableConstraint(ITypeSymbol type, Compilation compilation) =>
        type is ITypeParameterSymbol || type is INamedTypeSymbol named && !ReflectionSymbols.IsObsolete(named) &&
        compilation.IsSymbolAccessibleWithin(named.OriginalDefinition, compilation.Assembly) && named.TypeArguments.All(t => NameableConstraint(t, compilation));
    private static bool Ordinary(IMethodSymbol method) =>
        !method.IsAbstract && !method.IsVirtual && !method.IsOverride && !method.IsConditional && !method.IsVararg &&
        !method.IsPartialDefinition && !method.ReturnsByRef && !method.ReturnsByRefReadonly && !method.HasUnsupportedMetadata &&
        !ReflectionSymbols.IsObsolete(method) && !method.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute");

    private static string Array(string type, List<string> entries) => entries.Count == 0
        ? $"global::System.Array.Empty<{type}>()" : $"new {type}[] {{\n                {string.Join(",\n                ", entries)} }}";
}
