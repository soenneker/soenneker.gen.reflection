using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class BindingViewEmitter
{
    private const BindingFlags Selection = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                           BindingFlags.Static | BindingFlags.DeclaredOnly | BindingFlags.FlattenHierarchy;

    internal static void Emit(StringBuilder output, string name, string element, List<(BindingFlags Required, bool Inherited, string? Access)> members)
    {
        var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (int mask = 0; mask <= (int)Selection; mask += 2)
        {
            var flags = (BindingFlags)mask;
            var matches = members.Where(f => (flags & f.Required) == f.Required &&
                (!f.Inherited || (flags & BindingFlags.DeclaredOnly) == 0)).Select(f => f.Access).ToArray();
            string key = matches.Any(a => a == null) ? "unavailable" : string.Join(", ", matches);
            if (!groups.TryGetValue(key, out var cases))
                groups.Add(key, cases = new List<int>());
            cases.Add(mask);
        }

        output.AppendLine($"        private static class {name} {{");
        var body = new StringBuilder();
        int view = 0;
        // The most common result becomes the default arm, including when every mask is empty.
        var defaultKey = groups.OrderByDescending(g => g.Value.Count).First().Key;
        foreach (var group in groups)
        {
            string cases = group.Key == defaultKey
                ? "default:" : string.Join(" ", group.Value.Select(v => $"case {v}:"));
            body.Append("                ").Append(cases);
            bool complete = group.Key != "unavailable";
            string value = $"Array.Empty<{element}>()";
            if (complete && group.Key.Length > 0)
            {
                value = $"View{view}.Data";
                output.AppendLine($"            private static class View{view} {{ internal static readonly global::System.Collections.Generic.IReadOnlyList<{element}> Data = Array.AsReadOnly(new {element}[] {{ {group.Key} }}); static View{view}() {{ }} }}");
                view++;
            }
            body.AppendLine($" fields = {value}; return {(complete ? "true" : "false")};");
        }
        output.AppendLine($"            internal static bool TryGet(BindingFlags flags, out global::System.Collections.Generic.IReadOnlyList<{element}> fields) {{");
        output.AppendLine($"                switch ((int)flags & {(int)Selection}) {{");
        output.Append(body);
        output.AppendLine("            } } }");
    }
}
