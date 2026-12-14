using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class BindingViewEmitter
{
    private const BindingFlags Selection = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                                           BindingFlags.Static | BindingFlags.DeclaredOnly | BindingFlags.FlattenHierarchy;

    internal static void EmitNamed(StringBuilder output, int index, string kind,
        List<(BindingFlags Required, bool Inherited, string? Access, string? Name, string? ValueType)> members)
    {
        string descriptor = kind == "Property" ? "GeneratedProperty" : "GeneratedDataMember";
        bool property = kind == "Property";
        string signature = property ? "Type? returnType, Type[]? indexTypes, " : "";
        string arguments = property ? "returnType, indexTypes, " : "";
        output.AppendLine($"        private sealed partial class Plan{index} {{");
        output.AppendLine($"            public override bool TryGet{kind}(string name, BindingFlags flags, {signature}out {descriptor}? result) {{");
        string fallback = $"return base.TryGet{kind}(name, flags, {arguments}out result);";
        output.AppendLine("                if (name == null) throw new ArgumentNullException(nameof(name));");
        output.AppendLine($"                if ((flags & BindingFlags.IgnoreCase) != 0) {fallback}");
        var unknowns = members.Where(m => m.Name == null).Select(m => (m.Required, m.Inherited)).Distinct().ToArray();
        foreach (var unknown in unknowns)
            output.AppendLine($"                if ({Selected(unknown.Required, unknown.Inherited)}) {fallback}");
        output.AppendLine("                result = null;");
        var groups = members.Where(m => m.Name != null).ToLookup(m => m.Name);
        bool hasCandidates = property && groups.Any(g => g.Count() == 1 && g.First().Access != null);
        if (hasCandidates) output.AppendLine("                GeneratedProperty selected;");
        output.AppendLine("                switch (name) {");
        foreach (var group in groups)
        {
            var candidate = group.First();
            output.AppendLine($"                case {SymbolDisplay.FormatLiteral(group.Key!, true)}:");
            if (group.Count() != 1)
            {
                output.AppendLine($"                    {fallback}");
                continue;
            }
            output.AppendLine($"                    if ({Selected(candidate.Required, candidate.Inherited)}) {{");
            if (candidate.Access == null) output.AppendLine("                        return false;");
            else if (property) output.AppendLine($"                        selected = {candidate.Access}; break;");
            else output.AppendLine($"                        result = {candidate.Access};");
            output.AppendLine("                    } return true;");
        }
        output.AppendLine("                default: return true; }");
        if (hasCandidates)
        {
            output.AppendLine("                if ((returnType == null && indexTypes == null) || MatchesProperty(selected, returnType, indexTypes)) result = selected;");
            output.AppendLine("                return true;");
        }
        output.AppendLine("            }");
        output.AppendLine($"            public override bool TryGet{kind}Type(string name, BindingFlags flags, out Type? valueType) {{");
        output.AppendLine("                if (name == null) throw new ArgumentNullException(nameof(name));");
        string typeFallback = $"return base.TryGet{kind}Type(name, flags, out valueType);";
        output.AppendLine($"                if ((flags & BindingFlags.IgnoreCase) != 0) {typeFallback}");
        foreach (var unknown in unknowns)
            output.AppendLine($"                if ({Selected(unknown.Required, unknown.Inherited)}) {typeFallback}");
        output.AppendLine("                valueType = null; switch (name) {");
        foreach (var group in groups)
        {
            var candidate = group.First();
            output.AppendLine($"                case {SymbolDisplay.FormatLiteral(group.Key!, true)}:");
            if (group.Count() != 1 || candidate.ValueType == null)
                output.AppendLine($"                    {typeFallback}");
            else
                output.AppendLine($"                    if ({Selected(candidate.Required, candidate.Inherited)}) valueType = typeof({candidate.ValueType}); return true;");
        }
        output.AppendLine("                default: return true; } } }");
    }

    private static string Selected(BindingFlags required, bool inherited)
    {
        int mask = (int)(required | (inherited ? BindingFlags.DeclaredOnly : 0));
        return $"((int)flags & {mask}) == {(int)required}";
    }

    internal static void Emit(StringBuilder output, string name, string element, List<(BindingFlags Required, bool Inherited, string? Access, string? Name, string? ValueType)> members)
    {
        var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        // Flags unused by every member cannot change the selected view.
        BindingFlags relevant = 0;
        foreach (var member in members)
            relevant |= member.Required | (member.Inherited ? BindingFlags.DeclaredOnly : 0);

        var keys = new string?[(int)Selection + 1];
        var matches = new StringBuilder();
        for (int mask = 0; mask <= (int)Selection; mask += 2)
        {
            var flags = (BindingFlags)mask & relevant;
            string key = keys[(int)flags] ??= BuildKey(flags);
            if (!groups.TryGetValue(key, out var cases))
                groups.Add(key, cases = new List<int>());
            cases.Add(mask);
        }

        string BuildKey(BindingFlags flags)
        {
            matches.Clear();
            foreach (var member in members)
            {
                if ((flags & member.Required) != member.Required ||
                    (member.Inherited && (flags & BindingFlags.DeclaredOnly) != 0))
                    continue;
                if (member.Access == null) return "unavailable";
                if (matches.Length != 0) matches.Append(", ");
                matches.Append(member.Access);
            }
            return matches.ToString();
        }

        output.AppendLine($"        private static class {name} {{");
        var body = new StringBuilder();
        int view = 0;
        // The most common result becomes the default arm, including when every mask is empty.
        string defaultKey = "";
        int largest = 0;
        foreach (var group in groups)
        {
            if (group.Value.Count <= largest) continue;
            defaultKey = group.Key;
            largest = group.Value.Count;
        }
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
