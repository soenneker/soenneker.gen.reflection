using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class RuntimeTypeCandidates
{
    internal static IEnumerable<ITypeSymbol> Find(IOperation? argument, SemanticModel model, CancellationToken ct,
        System.Action<IParameterSymbol>? forwarded = null)
    {
        var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var topDeclarations = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var calls = new Stack<(IMethodSymbol Method, ImmutableArray<IArgumentOperation> Arguments)>();
        int remainingHelperNodes = 256;
        int remainingProjections = 64;
        var runtimeType = model.Compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly.GetTypeByMetadataName("System.Type");
        var types = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var directTypes = types;
        Visit(argument);
        return types;

        void Visit(IOperation? value)
        {
            ct.ThrowIfCancellationRequested();
            if (calls.Count != 0 && --remainingHelperNodes < 0) return;
            switch (value)
            {
                case ITypeOfOperation literal:
                    types.Add(Substitute(literal.TypeOperand));
                    break;
                case IInvocationOperation { TargetMethod.Name: "GetType", TargetMethod.ContainingType.SpecialType: SpecialType.System_Object,
                    Instance.Type: { } receiver }:
                    types.Add(Substitute(receiver is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                        ? nullable.TypeArguments[0] : receiver));
                    break;
                case IInvocationOperation { Arguments.Length: 0, TargetMethod.Name: "GetElementType" or "GetGenericArguments" or "GetInterfaces" } query
                    when SymbolEqualityComparer.Default.Equals(query.TargetMethod.ContainingType, runtimeType):
                    VisitTypeQuery(query.Instance, query.TargetMethod.Name);
                    break;
                case IPropertyReferenceOperation { Property.Name: "BaseType" } baseProperty
                    when SymbolEqualityComparer.Default.Equals(baseProperty.Property.ContainingType, runtimeType):
                    VisitTypeQuery(baseProperty.Instance, "BaseType");
                    break;
                case IInvocationOperation invocation when SymbolEqualityComparer.Default.Equals(invocation.Type, runtimeType) ||
                    invocation.Type is IArrayTypeSymbol arrayType && SymbolEqualityComparer.Default.Equals(arrayType.ElementType, runtimeType):
                    VisitHelper(invocation.TargetMethod, invocation.TargetMethod.OriginalDefinition, invocation.Arguments);
                    break;
                case IPropertyReferenceOperation { Property: { IsIndexer: false, GetMethod: { } getter } } property
                    when SymbolEqualityComparer.Default.Equals(property.Type, runtimeType) ||
                         property.Type is IArrayTypeSymbol items && SymbolEqualityComparer.Default.Equals(items.ElementType, runtimeType):
                    VisitHelper(getter, property.Property.OriginalDefinition, property.Arguments);
                    break;
                case IParameterReferenceOperation parameter when visited.Add(parameter.Parameter):
                    bool mapped = false;
                    foreach (var frame in calls)
                    {
                        if (!SymbolEqualityComparer.Default.Equals(parameter.Parameter.ContainingSymbol, frame.Method.OriginalDefinition)) continue;
                        var argument = frame.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == parameter.Parameter.Ordinal);
                        mapped = true;
                        Visit(argument?.Value);
                        break;
                    }
                    if (!mapped && ReferenceEquals(types, directTypes) && SymbolEqualityComparer.Default.Equals(parameter.Type, runtimeType))
                        forwarded?.Invoke(parameter.Parameter.OriginalDefinition);
                    visited.Remove(parameter.Parameter);
                    break;
                case IConditionalAccessInstanceOperation instance:
                    // The placeholder in the non-null branch denotes the receiver of the nearest ?. expression.
                    for (IOperation branch = instance; branch.Parent != null; branch = branch.Parent)
                    {
                        if (branch.Parent is not IConditionalAccessOperation access || !ReferenceEquals(branch, access.WhenNotNull)) continue;
                        Visit(access.Operation);
                        break;
                    }
                    break;
                case IConditionalOperation conditional:
                    Visit(conditional.WhenTrue);
                    Visit(conditional.WhenFalse);
                    break;
                case ISwitchExpressionOperation choice:
                    foreach (var arm in choice.Arms) Visit(arm.Value);
                    break;
                case ICoalesceOperation coalesce:
                    Visit(coalesce.Value);
                    Visit(coalesce.WhenNull);
                    break;
                case IConversionOperation { OperatorMethod: null } conversion:
                    Visit(conversion.Operand);
                    break;
                case IParenthesizedOperation parenthesized:
                    Visit(parenthesized.Operand);
                    break;
                case IArrayElementReferenceOperation element:
                    Visit(element.ArrayReference);
                    break;
                case IArrayCreationOperation array:
                    Visit(array.Initializer);
                    break;
                case IArrayInitializerOperation initializer:
                    foreach (var item in initializer.ElementValues) Visit(item);
                    break;
                case ICollectionExpressionOperation collection:
                    foreach (var item in collection.Elements) Visit(item);
                    break;
                case ISpreadOperation spread:
                    Visit(spread.Operand);
                    break;
                case ILocalReferenceOperation local when (calls.Count != 0 || topDeclarations.Add(local.Local)) && visited.Add(local.Local):
                    VisitDeclaration(local.Local);
                    visited.Remove(local.Local);
                    break;
                case IFieldReferenceOperation field when field.Field.IsReadOnly && (calls.Count != 0 || topDeclarations.Add(field.Field)) && visited.Add(field.Field):
                    VisitDeclaration(field.Field);
                    visited.Remove(field.Field);
                    break;
            }
        }

        void VisitTypeQuery(IOperation? receiver, string name)
        {
            if (remainingProjections-- <= 0) return;
            // The same local may supply both an element and an unmodified type in one expression.
            // Revisit its initializer for each projection while retaining the active cycle guards.
            var results = types;
            var declarations = topDeclarations;
            types = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
            topDeclarations = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            Visit(receiver);
            var receivers = types;
            types = results;
            topDeclarations = declarations;
            foreach (var type in receivers)
            {
                switch (name)
                {
                    case "BaseType" when type.BaseType is { } parent:
                        types.Add(parent);
                        break;
                    case "GetElementType" when type is IArrayTypeSymbol array:
                        types.Add(array.ElementType);
                        break;
                    case "GetGenericArguments":
                        for (var owner = type as INamedTypeSymbol; owner != null; owner = owner.ContainingType)
                            types.UnionWith(owner.TypeArguments);
                        break;
                    case "GetInterfaces":
                        types.UnionWith(type.AllInterfaces);
                        break;
                }
            }
        }

        ITypeSymbol Substitute(ITypeSymbol type)
        {
            foreach (var frame in calls)
                type = ModelTypeArguments.Apply(type, frame.Method, model.Compilation);
            return type;
        }

        void VisitHelper(IMethodSymbol method, ISymbol declarationSymbol, ImmutableArray<IArgumentOperation> arguments)
        {
            if (calls.Count >= 6 || remainingHelperNodes <= 0 || declarationSymbol.DeclaringSyntaxReferences.IsEmpty || !visited.Add(declarationSymbol)) return;
            calls.Push((method, arguments));
            foreach (var reference in declarationSymbol.DeclaringSyntaxReferences)
            {
                var declaration = reference.GetSyntax(ct);
                var sourceModel = declaration.SyntaxTree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(declaration.SyntaxTree);
                var (expression, body) = declaration switch
                {
                    MethodDeclarationSyntax m => (m.ExpressionBody?.Expression, m.Body),
                    LocalFunctionStatementSyntax f => (f.ExpressionBody?.Expression, f.Body),
                    PropertyDeclarationSyntax p => GetterBody(p),
                    _ => (null, null)
                };
                if (expression != null && remainingHelperNodes-- > 0) VisitExpression(sourceModel, expression);
                if (body == null) continue;
                foreach (var node in body.DescendantNodes(n => n is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)))
                {
                    ct.ThrowIfCancellationRequested();
                    if (--remainingHelperNodes < 0) break;
                    if (node is ReturnStatementSyntax { Expression: { } result }) VisitExpression(sourceModel, result);
                }
            }
            calls.Pop();
            visited.Remove(declarationSymbol);
        }

        static (ExpressionSyntax?, BlockSyntax?) GetterBody(PropertyDeclarationSyntax property)
        {
            var getter = property.AccessorList?.Accessors.FirstOrDefault(a => a.Keyword.ValueText == "get");
            return (property.ExpressionBody?.Expression ?? getter?.ExpressionBody?.Expression ?? property.Initializer?.Value, getter?.Body);
        }

        void VisitExpression(SemanticModel sourceModel, ExpressionSyntax expression)
        {
            // Roslyn attaches the operation to the operand of these syntax-only wrappers.
            while (true)
            {
                if (expression is ParenthesizedExpressionSyntax parentheses) expression = parentheses.Expression;
                else if (expression is PostfixUnaryExpressionSyntax postfix && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression))
                    expression = postfix.Operand;
                else break;
            }
            Visit(sourceModel.GetOperation(expression, ct));
        }

        void VisitDeclaration(ISymbol symbol)
        {
            foreach (var reference in symbol.DeclaringSyntaxReferences)
            {
                var node = reference.GetSyntax(ct);
                var sourceModel = model.SyntaxTree == node.SyntaxTree ? model : model.Compilation.GetSemanticModel(node.SyntaxTree);
                if (node is ForEachStatementSyntax loop)
                {
                    VisitExpression(sourceModel, loop.Expression);
                    continue;
                }
                if (node is not VariableDeclaratorSyntax declaration) continue;
                if (declaration.Initializer is { } initializer) VisitExpression(sourceModel, initializer.Value);
                if (symbol is not ILocalSymbol) continue;
                // These are possible specializations. Each invocation still checks the actual Type at runtime.
                var scope = declaration.Ancestors().OfType<BlockSyntax>().FirstOrDefault() ?? (SyntaxNode)declaration.SyntaxTree.GetRoot(ct);
                foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
                    if (assignment.Left is IdentifierNameSyntax id && id.Identifier.ValueText == symbol.Name &&
                        SymbolEqualityComparer.Default.Equals(sourceModel.GetSymbolInfo(id, ct).Symbol, symbol))
                        VisitExpression(sourceModel, assignment.Right);
            }
        }
    }
}
