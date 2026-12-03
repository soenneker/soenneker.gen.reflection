using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

internal static class InterceptionCoverage
{
    internal static async Task Report(Project project, Compilation compilation, bool listSites)
    {
        var counts = new Dictionary<(string Operation, string Member, bool Intercepted), int>();
        int generatedApiSites = 0;
        foreach (var document in project.Documents)
        {
            var tree = await document.GetSyntaxTreeAsync();
            if (tree == null || !compilation.ContainsSyntaxTree(tree) || document.FilePath == null ||
                Path.GetRelativePath(project.FilePath == null ? "." : Path.GetDirectoryName(project.FilePath)!, document.FilePath)
                    .Split(Path.DirectorySeparatorChar).Contains("obj", StringComparer.OrdinalIgnoreCase)) continue;
            var model = compilation.GetSemanticModel(tree);
            var root = await tree.GetRootAsync();
            foreach (var node in root.DescendantNodes(n => n is not InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } invocation ||
                model.GetOperation(invocation) is not INameOfOperation))
            {
                ISymbol? symbol;
                string operation;
                bool intercepted = false;
                if (node is InvocationExpressionSyntax call)
                {
                    symbol = model.GetSymbolInfo(call).Symbol;
                    if (symbol is not IMethodSymbol) continue;
                    operation = "call";
                }
                else if (node is SimpleNameSyntax name && model.GetSymbolInfo(name).Symbol is IPropertySymbol property)
                {
                    operation = "property";
                    symbol = property;
                }
                else continue;

                if (symbol.ContainingNamespace.ToDisplayString() == "Soenneker.Gen.Reflection" &&
                    (symbol.ContainingAssembly.Name == "Soenneker.Gen.Reflection.Runtime" ||
                     SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, compilation.Assembly)))
                    generatedApiSites++;
                if (!IsReflection(symbol)) continue;
                if (node is InvocationExpressionSyntax invocation)
                    intercepted = model.GetInterceptorMethod(invocation)?.ContainingNamespace.ToDisplayString() == "Soenneker.Gen.Reflection.Interceptors";
                var key = (operation, symbol.ContainingType.ToDisplayString() + "." + symbol.Name, intercepted);
                counts[key] = counts.GetValueOrDefault(key) + 1;
                if (listSites)
                    Console.WriteLine($"{document.FilePath}:{node.GetLocation().GetLineSpan().StartLinePosition.Line + 1}\t{key.Item2}\t{(intercepted ? "intercepted" : "CLR")}");
            }
        }

        int total = counts.Values.Sum();
        int matched = counts.Where(row => row.Key.Intercepted).Sum(row => row.Value);
        Console.WriteLine($"{project.Name}: {matched}/{total} direct CLR reflection call and property sites intercepted");
        Console.WriteLine($"{generatedApiSites} explicit generated-reflection API call and property sites");
        Console.WriteLine("sites\tintercepted\tkind\tmember");
        foreach (var group in counts.GroupBy(row => (row.Key.Operation, row.Key.Member)).OrderByDescending(g => g.Sum(r => r.Value)).ThenBy(g => g.Key.Member, StringComparer.Ordinal))
            Console.WriteLine($"{group.Sum(r => r.Value)}\t{group.Where(r => r.Key.Intercepted).Sum(r => r.Value)}\t{group.Key.Operation}\t{group.Key.Member}");
    }

    private static bool IsReflection(ISymbol member)
    {
        var type = member.ContainingType;
        var ns = type.ContainingNamespace.ToDisplayString();
        if (type.ContainingAssembly.Identity.PublicKeyToken.IsDefaultOrEmpty) return false;
        var assembly = type.ContainingAssembly.Name;
        if (assembly is not ("mscorlib" or "netstandard" or "System" or "System.Runtime" or "System.Private.CoreLib") &&
            !assembly.StartsWith("System.Reflection", StringComparison.Ordinal)) return false;
        if (ns == "System.Reflection" || ns.StartsWith("System.Reflection.", StringComparison.Ordinal)) return true;
        if (ns != "System") return false;
        return type.Name switch
        {
            "Type" or "Activator" or "Attribute" => true,
            "Enum" => member.IsStatic,
            "Object" => member.Name == "GetType",
            "Array" => member.Name is "GetValue" or "SetValue" or "CreateInstance",
            "Delegate" => member.Name is "DynamicInvoke" or "CreateDelegate" or "Method",
            "Nullable" => member.Name == "GetUnderlyingType",
            _ => false
        };
    }
}
