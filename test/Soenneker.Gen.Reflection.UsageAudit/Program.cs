using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;

bool listSites = args.Contains("--sites", StringComparer.Ordinal);
var projects = args.Where(a => a != "--sites").ToArray();
if (projects.Length == 0)
{
    Console.Error.WriteLine("Pass one or more restored C# project paths.");
    return 1;
}

MSBuildLocator.RegisterDefaults();
using var workspace = MSBuildWorkspace.Create();
workspace.LoadMetadataForReferencedProjects = true;
var counts = new Dictionary<string, int>(StringComparer.Ordinal);
foreach (string path in projects)
{
    var project = await workspace.OpenProjectAsync(Path.GetFullPath(path));
    var compilation = await project.GetCompilationAsync() ?? throw new InvalidOperationException(project.Name);
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
    if (errors.Length != 0)
    {
        foreach (var error in errors.Take(5))
            Console.Error.WriteLine(error);
        return 2;
    }
    int sites = 0;
    foreach (var document in project.Documents)
    {
        if (document.FilePath == null || document.Folders.FirstOrDefault() == "obj")
            continue;
        var root = await document.GetSyntaxRootAsync();
        var model = await document.GetSemanticModelAsync();
        if (root == null || model == null)
            continue;
        foreach (var name in root.DescendantNodes().OfType<SimpleNameSyntax>())
        {
            var symbol = model.GetSymbolInfo(name).Symbol;
            if (symbol is not (IMethodSymbol or IPropertySymbol))
                continue;
            var owner = symbol.ContainingType?.ToDisplayString();
            bool reflection = owner switch
            {
                "System.Type" or "System.Activator" => true,
                "System.Enum" => symbol.IsStatic,
                "System.Array" => symbol.Name == "CreateInstance",
                "System.Delegate" => symbol.Name is "DynamicInvoke" or "CreateDelegate" or "Method",
                "System.Attribute" => symbol.Name is "GetCustomAttribute" or "GetCustomAttributes" or "IsDefined",
                _ => symbol.ContainingNamespace.ToDisplayString() == "System.Reflection"
            };
            if (!reflection)
                continue;
            var key = $"{owner}.{symbol.Name}";
            counts[key] = counts.GetValueOrDefault(key) + 1;
            if (listSites)
            {
                var line = name.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                Console.WriteLine($"{document.FilePath}:{line}\t{symbol.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)}");
            }
            sites++;
        }
    }
    Console.WriteLine($"{project.Name}\t{sites} sites");
}
foreach (var group in counts.OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal))
    Console.WriteLine($"{group.Value}\t{group.Key}");
Console.WriteLine($"Total\t{counts.Values.Sum()} sites\t{counts.Count} APIs");
return 0;
