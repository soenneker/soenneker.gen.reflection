using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class LookupEmitter
{
    internal static void Emit(StringBuilder output, List<ISymbol> members, List<IMethodSymbol> methods,
        List<IMethodSymbol> constructors, List<IPropertySymbol> indexers)
    {
        output.AppendLine("            public override GeneratedDataMember? GetMember(string name, MemberTypes kind) => name switch {");
        for (int i = 0; i < members.Count; i++)
        {
            var m = members[i];
            string kind = m is IFieldSymbol ? "Field" : "Property";
            output.AppendLine($"                {Literal(m.Name)} when kind == MemberTypes.{kind} => MembersTable.Items[{i}],");
        }
        output.AppendLine("                _ => null };");

        EmitNamed(output, "GeneratedCall? GetMethod(string name, params Type[] parameterTypes)", "Methods",
            methods.Select((m, i) => (m, i)).Where(e => !e.m.IsGenericMethod)
                .Select(e => (e.m.MetadataName, e.i, Parameters(e.m.Parameters))));
        EmitNamed(output, "GeneratedCall? GetGenericMethod(string name, Type[] genericArguments, params Type[] parameterTypes)", "Methods",
            methods.Select((m, i) => (m, i)).Where(e => e.m.IsGenericMethod)
                .Select(e => (e.m.MetadataName, e.i, Types("genericArguments", e.m.TypeArguments, TypeOf) + " && " + Parameters(e.m.Parameters))));
        EmitNamed(output, "GeneratedCall? GetGenericMethod(string name, Type genericArgument)", "Methods",
            methods.Select((m, i) => (m, i)).Where(e => e.m.TypeArguments.Length == 1 && e.m.Parameters.IsEmpty)
                .Select(e => (e.m.MetadataName, e.i, $"genericArgument == {TypeOf(e.m.TypeArguments[0])}")));
        EmitNamed(output, "GeneratedIndexer? GetIndexer(string name, params Type[] parameterTypes)", "Indexers",
            indexers.Select((p, i) => (p.MetadataName, i, Parameters(p.Parameters))));

        output.AppendLine("            public override GeneratedCall? GetConstructor(params Type[] parameterTypes) {");
        for (int i = 0; i < constructors.Count; i++)
            output.AppendLine($"                if ({Parameters(constructors[i].Parameters)}) return ConstructorsTable.Items[{i}];");
        output.AppendLine("                return null; }");

        EmitConstructorQueries(output, constructors);

        // Each candidate participates only in the overload for its own arity.
        // These branches compare the caller's Type arguments directly without building a signature array.
        for (int arity = 1; arity <= ArgumentLists.Length; arity++)
        {
            string arguments = ArgumentLists[arity - 1];
            if (methods.Any(m => !m.IsGenericMethod && m.Parameters.Length == arity))
                EmitNamed(output, $"GeneratedCall? GetMethod(string name, {arguments})", "Methods",
                    methods.Select((m, i) => (m, i)).Where(e => !e.m.IsGenericMethod && e.m.Parameters.Length == arity)
                        .Select(e => (e.m.MetadataName, e.i, Match(e.m.Parameters))));
            if (indexers.Any(p => p.Parameters.Length == arity))
                EmitNamed(output, $"GeneratedIndexer? GetIndexer(string name, {arguments})", "Indexers",
                    indexers.Select((p, i) => (p, i)).Where(e => e.p.Parameters.Length == arity)
                        .Select(e => (e.p.MetadataName, e.i, Match(e.p.Parameters))));

            if (!constructors.Any(c => c.Parameters.Length == arity))
                continue;
            output.AppendLine($"            public override GeneratedCall? GetConstructor({arguments}) {{");
            for (int i = 0; i < constructors.Count; i++)
                if (constructors[i].Parameters.Length == arity)
                    output.AppendLine($"                if ({Match(constructors[i].Parameters)}) return ConstructorsTable.Items[{i}];");
            output.AppendLine("                return null; }");
        }
    }

    private static void EmitConstructorQueries(StringBuilder output, List<IMethodSymbol> constructors)
    {
        var signatures = constructors.Select(c => c.Parameters.Select(p =>
            p.RefKind == RefKind.None && p.Type is INamedTypeSymbol { IsGenericType: true } named
                ? TypeOf(named.ConstructUnboundGenericType()) : null).ToArray()).ToArray();

        output.AppendLine("            public override GeneratedCall? GetConstructorByGenericParameter(Type definition) {");
        var seen = new HashSet<string>();
        for (int i = 0; i < signatures.Length; i++)
            if (signatures[i].Length == 1 && signatures[i][0] is { } definition && seen.Add(definition))
                output.AppendLine($"                if (object.ReferenceEquals(definition, {definition})) return ConstructorsTable.Items[{i}];");
        output.AppendLine("                return null; }");

        output.AppendLine("            public override GeneratedCall? GetFirstConstructorWithoutGenericParameter(Type definition) {");
        if (signatures.Length != 0)
        {
            // Only definitions present on the first constructor can affect the result.
            foreach (var excluded in signatures[0].OfType<string>().Distinct())
            {
                int next = System.Array.FindIndex(signatures, signature => !signature.Contains(excluded));
                string result = next < 0 ? "null" : $"ConstructorsTable.Items[{next}]";
                output.AppendLine($"                if (object.ReferenceEquals(definition, {excluded})) return {result};");
            }
        }
        output.AppendLine(signatures.Length == 0 ? "                return null; }" : "                return ConstructorsTable.Items[0]; }");
    }

    private static void EmitNamed(StringBuilder output, string signature, string collection, IEnumerable<(string Name, int Index, string Condition)> entries)
    {
        output.AppendLine($"            public override {signature} {{");
        output.AppendLine("                switch (name) {");
        foreach (var group in entries.GroupBy(e => e.Name))
        {
            output.AppendLine($"                case {Literal(group.Key)}:");
            foreach (var entry in group)
                output.AppendLine($"                    if ({entry.Condition}) return {collection}Table.Items[{entry.Index}];");
            output.AppendLine("                    return null;");
        }
        output.AppendLine("                default: return null; } }");
    }

    private static string Literal(string name) => SymbolDisplay.FormatLiteral(name, true);
    private static string TypeOf(ITypeSymbol type) => $"typeof({TypePlanEmitter.Name(type)})";
    private static readonly string[] ArgumentLists =
    {
        "Type first", "Type first, Type second", "Type first, Type second, Type third", "Type first, Type second, Type third, Type fourth"
    };

    private static readonly string[] ArgumentNames = { "first", "second", "third", "fourth" };

    private static string Match(ImmutableArray<IParameterSymbol> parameters)
    {
        string first = "first == " + ParameterType(parameters[0]);
        if (parameters.Length == 1) return first;
        var condition = new StringBuilder(first);
        for (int i = 1; i < parameters.Length; i++)
            condition.Append(" && ").Append(ArgumentNames[i]).Append(" == ").Append(ParameterType(parameters[i]));
        return condition.ToString();
    }

    private static string Parameters(ImmutableArray<IParameterSymbol> parameters) =>
        Types("parameterTypes", parameters, ParameterType);

    internal static string ParameterType(IParameterSymbol parameter) =>
        TypeOf(parameter.Type) + (parameter.RefKind == RefKind.None ? "" : ".MakeByRefType()");

    private static string Types<T>(string array, ImmutableArray<T> types, System.Func<T, string> format)
    {
        if (types.IsEmpty) return array + ".Length == 0";
        if (types.Length == 1) return array + ".Length == 1 && " + array + "[0] == " + format(types[0]);

        var condition = new StringBuilder(array);
        condition.Append(".Length == ").Append(types.Length);
        for (int i = 0; i < types.Length; i++)
            condition.Append(" && ").Append(array).Append('[').Append(i).Append("] == ").Append(format(types[i]));
        return condition.ToString();
    }
}
