using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Soenneker.Gen.Reflection.Emitters;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ArrayActivationAotSuppressor : DiagnosticSuppressor
{
    private static readonly SuppressionDescriptor DirectAllocation = new("SGRSP001", "IL3050",
        "The array activation interceptor emits a statically typed array allocation.");

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions => ImmutableArray.Create(DirectAllocation);

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            var location = diagnostic.Location;
            if (location.SourceTree is not { } tree) continue;
            var node = tree.GetRoot(context.CancellationToken).FindNode(location.SourceSpan, getInnermostNodeForTie: true);
            var invocation = node.FirstAncestorOrSelf<InvocationExpressionSyntax>();
            if (invocation == null) continue;
            var model = context.GetSemanticModel(tree);
            if (model.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol
                { Name: "CreateInstance", ContainingType.SpecialType: SpecialType.System_Array }) continue;
            var interceptor = model.GetInterceptorMethod(invocation, context.CancellationToken);
            if (interceptor?.ContainingType is not { Name: "ArrayActivation", IsFileLocal: true } owner ||
                owner.ContainingNamespace.ToDisplayString() != "Soenneker.Gen.Reflection.Interceptors" ||
                !owner.DeclaringSyntaxReferences.Any(r => System.IO.Path.GetFileName(r.SyntaxTree.FilePath) == "GeneratedArrayActivationInterceptors.g.cs") ||
                interceptor.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.RequiresDynamicCodeAttribute"))
                continue;
            context.ReportSuppression(Suppression.Create(DirectAllocation, diagnostic));
        }
    }
}
