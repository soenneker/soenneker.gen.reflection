using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class ConstructorSignatureEmitter
{
    internal static void Emit(StringBuilder output, INamedTypeSymbol? type, Compilation compilation)
    {
        if (type == null || type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || type.IsComImport ||
            !type.Locations.Any(l => l.IsInSource)) return;

        bool partial = AttributePresenceEmitter.IsPartial(type);
        var constructors = type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public &&
            !(c.IsImplicitlyDeclared && (partial || type.IsValueType && c.Parameters.IsEmpty)));
        output.AppendLine("            public override bool? HasPublicConstructor(params Type[] parameterTypes) {");
        output.AppendLine("                if (parameterTypes == null) throw new global::System.ArgumentNullException(nameof(parameterTypes));");
        output.AppendLine("                return parameterTypes.Length switch {");
        foreach (var group in constructors.GroupBy(c => c.Parameters.Length))
        {
            var signatures = new List<string>();
            bool complete = !partial;
            foreach (var constructor in group)
            {
                if (constructor.Parameters.Any(p => !ReflectionSymbols.CanName(p.Type, compilation)))
                {
                    complete = false;
                    continue;
                }
                string match = group.Key == 0 ? "true" : string.Join(" && ", constructor.Parameters.Select(p =>
                    $"object.ReferenceEquals(parameterTypes[{p.Ordinal}], {LookupEmitter.ParameterType(p)})"));
                signatures.Add(match);
            }
            if (signatures.Count > 0)
            {
                string test = string.Join(" || ", signatures);
                output.AppendLine($"                    {group.Key} => {test}{(complete ? "" : " ? true : (bool?)null")},");
            }
            else output.AppendLine($"                    {group.Key} => null,");
        }
        output.AppendLine($"                    _ => {(partial ? "null" : "false")} }}; }}");
    }
}
