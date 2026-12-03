using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.MSBuild;

bool listSites = args.Contains("--sites", StringComparer.Ordinal);
bool coverage = args.Contains("--coverage", StringComparer.Ordinal);
var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
var projects = new List<string>();
foreach (var argument in args.Where(a => a is not ("--sites" or "--coverage")))
{
    int separator = argument.IndexOf('=');
    if (separator > 0 && !File.Exists(argument))
        properties[argument[..separator]] = argument[(separator + 1)..];
    else
        projects.Add(argument);
}
if (projects.Count == 0)
{
    Console.Error.WriteLine("Pass one or more restored C# project paths.");
    return 1;
}

MSBuildLocator.RegisterDefaults();
using var workspace = MSBuildWorkspace.Create(properties);
workspace.LoadMetadataForReferencedProjects = true;
var counts = new Dictionary<string, int>(StringComparer.Ordinal);
foreach (string path in projects)
{
    var project = await workspace.OpenProjectAsync(Path.GetFullPath(path));
    var compilation = await project.GetCompilationAsync() ?? throw new InvalidOperationException(project.Name);
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error ||
        coverage && d.Id is ("CS8785" or "CS8784" or "CS8032" or "CS9057")).ToArray();
    if (errors.Length != 0)
    {
        foreach (var error in errors.Take(5))
            Console.Error.WriteLine(error);
        return 2;
    }
    if (coverage)
    {
        var failures = workspace.Diagnostics.Where(d => d.Kind == WorkspaceDiagnosticKind.Failure).ToArray();
        if (failures.Length != 0)
        {
            foreach (var failure in failures) Console.Error.WriteLine(failure.Message);
            return 2;
        }
        await InterceptionCoverage.Report(project, compilation, listSites);
        continue;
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
if (coverage) return 0;
foreach (var group in counts.OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal))
    Console.WriteLine($"{group.Value}\t{group.Key}");
Console.WriteLine($"Total\t{counts.Values.Sum()} sites\t{counts.Count} APIs");
return 0;
