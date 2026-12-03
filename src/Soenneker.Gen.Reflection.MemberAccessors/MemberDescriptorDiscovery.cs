using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class MemberDescriptorDiscovery
{
    internal static ImmutableArray<ISymbol> Find(IOperation? argument, SemanticModel model, CancellationToken ct, ITypeSymbol[]? genericArguments)
    {
        var symbols = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        Visit(argument);
        return symbols.ToImmutableArray();

        void Visit(IOperation? value)
        {
            ct.ThrowIfCancellationRequested();
            switch (value)
            {
                case IInvocationOperation { TargetMethod.Name: "GetProperty" or "GetField" or "GetMethod" or "GetConstructor" or "GetMethods" or "GetConstructors" or "GetProperties" or "GetFields" } lookup
                    when lookup.TargetMethod.ContainingType.ToDisplayString() == "System.Type":
                    if (genericArguments != null && GenericLookupDiscovery.FromLookup(lookup, genericArguments, model.Compilation, ct) is { } specialization)
                        symbols.Add(specialization);
                    symbols.UnionWith(RuntimeTypeCandidates.Find(lookup.Instance, model.Compilation.GetSemanticModel(lookup.Syntax.SyntaxTree), ct));
                    break;
                case IConversionOperation { OperatorMethod: null } conversion:
                    Visit(conversion.Operand);
                    break;
                case IPropertyReferenceOperation { Property.Name: "GetMethod" or "SetMethod", Property.ContainingType.MetadataName: "PropertyInfo" } accessor:
                    Visit(accessor.Instance);
                    break;
                case IPropertyReferenceOperation { Property.Name: "Method", Property.ContainingType.SpecialType: SpecialType.System_Delegate } callback:
                    Visit(callback.Instance);
                    break;
                case IDelegateCreationOperation creation:
                    Visit(creation.Target);
                    break;
                case IMethodReferenceOperation reference:
                    symbols.Add(reference.Method.ContainingType);
                    break;
                case IArrayElementReferenceOperation array:
                    Visit(array.ArrayReference);
                    break;
                case IInvocationOperation { TargetMethod.Name: "GetGetMethod" or "GetSetMethod", TargetMethod.ContainingType.MetadataName: "PropertyInfo" } accessorCall:
                    Visit(accessorCall.Instance);
                    break;
                case IInvocationOperation { TargetMethod.Name: "MakeGenericMethod", TargetMethod.ContainingType.MetadataName: "MethodInfo" } close:
                    Visit(close.Instance);
                    if (GenericLookupDiscovery.FromDescriptor(close, model.Compilation, ct) is { } method)
                        symbols.Add(method);
                    break;
                case IConditionalOperation conditional:
                    Visit(conditional.WhenTrue);
                    Visit(conditional.WhenFalse);
                    break;
                case ILocalReferenceOperation local:
                    VisitStorage(local.Local);
                    break;
                case IFieldReferenceOperation field:
                    VisitStorage(field.Field);
                    break;
            }
        }

        void VisitStorage(ISymbol symbol)
        {
            if (!visited.Add(symbol)) return;
            var syntax = symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(ct);
            if (syntax is ForEachStatementSyntax loop)
                VisitExpression(loop.Expression);
            if (syntax is not VariableDeclaratorSyntax declaration) return;
            if (declaration.Initializer != null) VisitExpression(declaration.Initializer.Value);

            if (symbol is IFieldSymbol field)
            {
                foreach (var part in field.ContainingType.DeclaringSyntaxReferences)
                    VisitAssignments(part.GetSyntax(ct), symbol);
            }
            else
            {
                var scope = declaration.Ancestors().OfType<BlockSyntax>().FirstOrDefault() ?? (SyntaxNode)declaration.SyntaxTree.GetRoot(ct);
                VisitAssignments(scope, symbol);
            }
        }

        void VisitAssignments(SyntaxNode scope, ISymbol symbol)
        {
            var semantics = model.Compilation.GetSemanticModel(scope.SyntaxTree);
            foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                var name = assignment.Left is MemberAccessExpressionSyntax access ? access.Name : assignment.Left as SimpleNameSyntax;
                if (name?.Identifier.ValueText == symbol.Name && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
                    SymbolEqualityComparer.Default.Equals(semantics.GetSymbolInfo(assignment.Left, ct).Symbol, symbol))
                    VisitExpression(assignment.Right);
            }
        }

        void VisitExpression(ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax || expression.IsKind(SyntaxKind.SuppressNullableWarningExpression))
                expression = expression is ParenthesizedExpressionSyntax p ? p.Expression : ((PostfixUnaryExpressionSyntax)expression).Operand;
            Visit(model.Compilation.GetSemanticModel(expression.SyntaxTree).GetOperation(expression, ct));
        }
    }
}
