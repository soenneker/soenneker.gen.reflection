using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class MemberLookupOrigin
{
    internal static IInvocationOperation? Find(IOperation? receiver, Compilation compilation, CancellationToken ct)
    {
        if (receiver is IInvocationOperation lookup) return lookup;
        if (ReadOnlyInitializer(receiver, compilation, ct) is not IInvocationOperation original ||
            original.TargetMethod.Name is not ("GetField" or "GetProperty" or "GetMethod" or "GetConstructor" or "GetEvent"))
            return null;
        return original;
    }

    internal static string? DescriptorBranches(IInvocationOperation lookup, Compilation compilation, CancellationToken ct, string descriptor,
        Func<INamedTypeSymbol, string, string?> emit)
    {
        if (lookup.Instance is ITypeOfOperation { TypeOperand: INamedTypeSymbol literal })
            return ReflectionSymbols.CanName(literal, compilation) ? emit(literal, $"{descriptor} != null") : null;
        if (lookup.Instance is not { } source || !IsRuntimeType(source, compilation, ct)) return null;
        var branches = new List<string>();
        var model = compilation.GetSemanticModel(source.Syntax.SyntaxTree);
        foreach (var type in RuntimeTypeCandidates.Find(source, model, ct).OfType<INamedTypeSymbol>())
        {
            if (!ReflectionSymbols.CanName(type, compilation)) continue;
            string guard = $"object.ReferenceEquals({descriptor}?.ReflectedType, typeof({TypePlanEmitter.Name(type)}))";
            if (emit(type, guard) is { } branch) branches.Add(branch);
            if (branches.Count > 8) return null;
        }
        return branches.Count == 0 ? null : string.Join("\n", branches);
    }

    // A Type subclass can override member lookup and supply an unrelated descriptor. Only the CLR
    // Type producers below guarantee that ReflectedType identifies the actual lookup receiver.
    private static bool IsRuntimeType(IOperation? value, Compilation compilation, CancellationToken ct, int depth = 0)
    {
        if (depth > 12) return false;
        return value switch
        {
            ITypeOfOperation => true,
            IInvocationOperation { TargetMethod.Name: "GetType", TargetMethod.ContainingType.SpecialType: SpecialType.System_Object,
                Arguments.Length: 0 } => true,
            IConditionalOperation conditional => IsRuntimeType(conditional.WhenTrue, compilation, ct, depth + 1) &&
                IsRuntimeType(conditional.WhenFalse, compilation, ct, depth + 1),
            ISwitchExpressionOperation choice => choice.Arms.All(arm => IsRuntimeType(arm.Value, compilation, ct, depth + 1)),
            ILocalReferenceOperation local => IsRuntimeType(ReadOnlyInitializer(local, compilation, ct), compilation, ct, depth + 1),
            _ => false
        };
    }

    private static IOperation? ReadOnlyInitializer(IOperation? receiver, Compilation compilation, CancellationToken ct)
    {
        if (receiver is not ILocalReferenceOperation { Local.RefKind: RefKind.None } reference ||
            reference.Local.DeclaringSyntaxReferences.Length != 1 ||
            reference.Local.DeclaringSyntaxReferences[0].GetSyntax(ct) is not VariableDeclaratorSyntax { Initializer.Value: { } initializer } declaration)
            return null;
        var model = compilation.GetSemanticModel(declaration.SyntaxTree);
        while (true)
        {
            if (initializer is ParenthesizedExpressionSyntax parentheses) initializer = parentheses.Expression;
            else if (initializer is PostfixUnaryExpressionSyntax postfix && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression)) initializer = postfix.Operand;
            else break;
        }
        // A repeated read can use the same compiled accessor only if the local cannot be assigned
        // a different descriptor, including through a ref alias or a captured write.
        var scope = declaration.Ancestors().OfType<BlockSyntax>().FirstOrDefault() ?? (SyntaxNode)declaration.SyntaxTree.GetRoot(ct);
        foreach (var use in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            ct.ThrowIfCancellationRequested();
            if (use.Identifier.ValueText != reference.Local.Name) continue;
            SyntaxNode node = use;
            while (node.Parent is ParenthesizedExpressionSyntax || node.Parent?.IsKind(SyntaxKind.SuppressNullableWarningExpression) == true)
                node = node.Parent;
            if (node.Parent is MemberAccessExpressionSyntax access && access.Expression == node ||
                node.Parent is ConditionalAccessExpressionSyntax conditional && conditional.Expression == node) continue;
            if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(use, ct).Symbol, reference.Local))
                return null;
        }
        return model.GetOperation(initializer, ct);
    }
}
