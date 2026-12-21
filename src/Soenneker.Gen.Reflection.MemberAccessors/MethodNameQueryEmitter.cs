using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class MethodNameQueryEmitter
{
    internal static void Emit(StringBuilder output, List<(ITypeSymbol Type, int Index)> entries, Dictionary<ISymbol, string> accessors, Compilation compilation)
    {
        foreach (var (symbol, index) in entries)
        {
            if (symbol is not INamedTypeSymbol type || !CompleteDeclaration(type, compilation)) continue;
            var methods = new List<(IMethodSymbol Method, bool Inherited)>();
            var overridden = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            bool complete = true;
            for (var owner = type; owner != null; owner = owner.BaseType)
            {
                if (owner.SpecialType != SpecialType.System_Object && !CompleteDeclaration(owner, compilation))
                {
                    complete = false;
                    break;
                }
                bool inherited = !SymbolEqualityComparer.Default.Equals(owner, type);
                foreach (var member in owner.GetMembers())
                {
                    if (member is not IMethodSymbol method || method.DeclaredAccessibility != Accessibility.Public || method.MethodKind is MethodKind.Constructor or MethodKind.StaticConstructor ||
                        overridden.Contains(method)) continue;
                    methods.Add((method, inherited));
                    for (var parent = method.OverriddenMethod; parent != null; parent = parent.OverriddenMethod)
                        overridden.Add(parent);
                }
            }
            var groups = methods.GroupBy(m => m.Method.MetadataName).Where(g => g.Any(m => accessors.ContainsKey(m.Method))).ToArray();
            if (groups.Length == 0) continue;
            output.AppendLine($"        private sealed partial class Plan{index} {{");
            output.AppendLine("            public override bool TryGetMethod(string name, BindingFlags flags, int? parameterCount, out GeneratedCall? method) {");
            output.AppendLine("                if (name == null) throw new ArgumentNullException(nameof(name));");
            output.AppendLine("                method = null;");
            output.AppendLine("                if ((flags & (BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase)) != BindingFlags.Public) return false;");
            if (!complete) output.AppendLine("                if ((flags & BindingFlags.DeclaredOnly) == 0) return false;");
            output.AppendLine("                switch (name) {");
            foreach (var group in groups)
            {
                string literal = SymbolDisplay.FormatLiteral(group.Key, true);
                if (group.Count() == 1)
                {
                    var only = group.First();
                    EmitSingle(output, accessors, literal, $"parameterCount is null or {only.Method.Parameters.Length}", only);
                    continue;
                }
                var arities = group.GroupBy(m => m.Method.Parameters.Length).ToArray();
                if (arities.Length > 1)
                    EmitSelection(output, accessors, literal, "parameterCount == null", group.ToArray());
                foreach (var arity in arities)
                {
                    var condition = arities.Length == 1 ? $"parameterCount is null or {arity.Key}" : $"parameterCount == {arity.Key}";
                    EmitSelection(output, accessors, literal, condition, arity.ToArray());
                }
            }
            output.AppendLine("                    default: return false; } } }");
        }
    }

    private static void EmitSingle(StringBuilder output, Dictionary<ISymbol, string> accessors, string literal, string countCondition,
        (IMethodSymbol Method, bool Inherited) candidate)
    {
        if (!accessors.TryGetValue(candidate.Method, out var descriptor)) return;
        BindingFlags required = candidate.Method.IsStatic ? BindingFlags.Static : BindingFlags.Instance;
        if (candidate.Inherited && candidate.Method.IsStatic) required |= BindingFlags.FlattenHierarchy;
        int mask = (int)(required | (candidate.Inherited ? BindingFlags.DeclaredOnly : 0));
        output.AppendLine($"                    case {literal} when ({countCondition}) && ((int)flags & {mask}) == {(int)required}:");
        output.AppendLine($"                        method = {descriptor}; return true;");
    }

    private static void EmitSelection(StringBuilder output, Dictionary<ISymbol, string> accessors, string literal, string countCondition,
        (IMethodSymbol Method, bool Inherited)[] candidates)
    {
        if (candidates.Length == 1)
        {
            EmitSingle(output, accessors, literal, countCondition, candidates[0]);
            return;
        }

        // Resolve each scope at build time, including overload sets which cannot produce a unique result.
        var maskFlags = BindingFlags.Static | BindingFlags.Instance;
        if (candidates.Any(m => m.Inherited)) maskFlags |= BindingFlags.DeclaredOnly;
        if (candidates.Any(m => m.Inherited && m.Method.IsStatic)) maskFlags |= BindingFlags.FlattenHierarchy;
        var cases = new Dictionary<string, List<int>>();
        for (int flags = 0; flags <= (int)maskFlags; flags++)
        {
            if ((flags & ~(int)maskFlags) != 0) continue;
            IMethodSymbol? selected = null;
            foreach (var candidate in candidates)
            {
                BindingFlags required = candidate.Method.IsStatic ? BindingFlags.Static : BindingFlags.Instance;
                if (((BindingFlags)flags & required) == 0) continue;
                if (candidate.Inherited && (((BindingFlags)flags & BindingFlags.DeclaredOnly) != 0 ||
                    (candidate.Method.IsStatic && ((BindingFlags)flags & BindingFlags.FlattenHierarchy) == 0))) continue;
                if (selected is not null)
                {
                    selected = null;
                    break;
                }
                selected = candidate.Method;
            }
            if (selected is null || !accessors.TryGetValue(selected, out var accessor)) continue;
            if (!cases.TryGetValue(accessor, out var values)) cases.Add(accessor, values = new List<int>());
            values.Add(flags);
        }
        if (cases.Count == 0) return;
        output.AppendLine($"                    case {literal} when {countCondition}:");
        output.AppendLine($"                        switch ((int)flags & {(int)maskFlags}) {{");
        foreach (var pair in cases)
            output.AppendLine($"                            case {string.Join(" or ", pair.Value)}: method = {pair.Key}; return true;");
        output.AppendLine("                            default: return false; }");
    }

    private static bool CompleteDeclaration(INamedTypeSymbol type, Compilation compilation) =>
        SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) && type.DeclaringSyntaxReferences.Length != 0 &&
        !type.DeclaringSyntaxReferences.Any(r => r.GetSyntax() is TypeDeclarationSyntax d && d.Modifiers.Any(SyntaxKind.PartialKeyword));
}
