using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class MemberEnumerationQueryEmitter
{
    internal static string? Body(IInvocationOperation call, SemanticModel model, CancellationToken ct)
    {
        var method = call.TargetMethod;
        bool constructors = method.Name == "GetConstructors";
        var flags = BindingFlags.Public | BindingFlags.Instance;
        if (!constructors) flags |= BindingFlags.Static;
        if (call.Arguments.Length != 0)
        {
            if (call.Arguments.Length != 1 || call.Arguments[0].Parameter?.Type.ToDisplayString() != "System.Reflection.BindingFlags" ||
                call.Arguments[0].Value.ConstantValue is not { HasValue: true, Value: int bits }) return null;
            flags = (BindingFlags)bits;
        }
        if (method.ReturnType is not IArrayTypeSymbol result) return null;
        if (!OnlyCountObserved(call, model.Compilation)) return null;
        string element = TypePlanEmitter.Name(result.ElementType);
        var annotation = method.GetAttributes().FirstOrDefault(a =>
            a.AttributeClass?.ToDisplayString() == "System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembersAttribute");
        string preserve = annotation?.ConstructorArguments.FirstOrDefault().Value is int required
            ? $"[global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers((global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes){required})] " : "";
        string signature = $"{element}[] $method({preserve}this global::System.Type receiver" +
            (call.Arguments.IsEmpty ? ")" : ", global::System.Reflection.BindingFlags bindingAttr)");
        var branches = new List<string>();
        foreach (var type in RuntimeTypeCandidates.Find(call.Instance, model, ct).OfType<INamedTypeSymbol>())
        {
            if (!ReflectionSymbols.CanName(type, model.Compilation) || !HasKnownDeclarations(type, ct)) continue;
            var kind = method.Name switch
            {
                "GetMethods" => MemberTypes.Method, "GetProperties" => MemberTypes.Property, "GetFields" => MemberTypes.Field,
                "GetConstructors" => MemberTypes.Constructor, _ => MemberTypes.Event
            };
            if ((flags & BindingFlags.NonPublic) != 0 && !SupportsNonPublic(kind)) continue;
            if (NeedsDeclaredOnly(type, kind) && (flags & BindingFlags.DeclaredOnly) == 0) continue;
            int count = Counts(type, kind, flags);
            string value = count == 0 ? $"global::System.Array.Empty<{element}>()" : $"new {element}[{count}]";
            if (call.Instance is ITypeOfOperation) return signature + " => " + value + ";";
            branches.Add($"            if (object.ReferenceEquals(receiver, typeof({TypePlanEmitter.Name(type)}))) return {value};");
            if (branches.Count > 8) return null;
        }
        return branches.Count == 0 ? null : signature + " {\n" + string.Join("\n", branches) +
            $"\n            return receiver.{method.Name}({(call.Arguments.IsEmpty ? "" : "bindingAttr")}); }}";
    }

    internal static void EmitPlanCounts(StringBuilder output, INamedTypeSymbol type)
    {
        if (!HasKnownDeclarations(type, default)) return;
        output.AppendLine("            public override bool TryGetMemberCount(MemberTypes kind, BindingFlags flags, out int count) {");
        output.AppendLine("                count = 0;");
        output.AppendLine("                switch (kind) {");
        foreach (var kind in new[] { MemberTypes.Method, MemberTypes.Constructor, MemberTypes.Property, MemberTypes.Field, MemberTypes.Event })
        {
            string guard = NeedsDeclaredOnly(type, kind) ? " when (flags & BindingFlags.DeclaredOnly) != 0" : "";
            output.AppendLine($"                    case MemberTypes.{kind}{guard}:");
            if (!SupportsNonPublic(kind))
                output.AppendLine("                        if ((flags & BindingFlags.NonPublic) != 0) return false;");
            EmitCount(BindingFlags.Public | BindingFlags.Instance);
            EmitCount(BindingFlags.Public | BindingFlags.Static);
            if (SupportsNonPublic(kind))
            {
                EmitCount(BindingFlags.NonPublic | BindingFlags.Instance);
                EmitCount(BindingFlags.NonPublic | BindingFlags.Static);
            }

            void EmitCount(BindingFlags mask)
            {
                int amount = Counts(type, kind, mask);
                if (amount != 0)
                    output.AppendLine($"                        if ((flags & (BindingFlags){(int)mask}) == (BindingFlags){(int)mask}) count += {amount};");
            }
            output.AppendLine("                        return true;");
        }
        output.AppendLine("                    default: return false; } }");
    }

    private static bool HasKnownDeclarations(INamedTypeSymbol type, CancellationToken ct) =>
        type.DeclaringSyntaxReferences.Length == 1 && type.DeclaringSyntaxReferences[0].GetSyntax(ct) is ClassDeclarationSyntax declaration &&
        !declaration.Modifiers.Any(SyntaxKind.PartialKeyword) && !declaration.Members.Any(m => m is ExtensionBlockDeclarationSyntax);

    private static bool NeedsDeclaredOnly(INamedTypeSymbol type, MemberTypes kind) =>
        kind != MemberTypes.Constructor && (kind == MemberTypes.Method || type.BaseType?.SpecialType != SpecialType.System_Object);

    private static bool SupportsNonPublic(MemberTypes kind) => kind is MemberTypes.Property or MemberTypes.Event;

    private static int Counts(INamedTypeSymbol type, MemberTypes kind, BindingFlags flags)
    {
        int count = 0;
        foreach (var symbol in type.GetMembers())
        {
            var mask = (symbol.DeclaredAccessibility == Accessibility.Public ? BindingFlags.Public : BindingFlags.NonPublic) |
                (symbol.IsStatic ? BindingFlags.Static : BindingFlags.Instance);
            if ((flags & mask) != mask) continue;
            var category = symbol switch
            {
                IPropertySymbol => MemberTypes.Property, IFieldSymbol => MemberTypes.Field, IEventSymbol => MemberTypes.Event,
                IMethodSymbol { MethodKind: MethodKind.Constructor } => MemberTypes.Constructor,
                IMethodSymbol { MethodKind: not (MethodKind.StaticConstructor or MethodKind.Destructor) } => MemberTypes.Method,
                _ => (MemberTypes)0
            };
            if (category == kind) count++;
        }
        return count;
    }

    private static bool OnlyCountObserved(IInvocationOperation call, Compilation compilation)
    {
        if (call.Parent is IPropertyReferenceOperation
            { Property.Name: "Length" or "LongLength", Property.ContainingType.SpecialType: SpecialType.System_Array }) return true;
        IOperation? parent = call.Parent;
        if (parent is IConversionOperation { IsImplicit: true, OperatorMethod: null }) parent = parent.Parent;
        if (parent is not IArgumentOperation { Parent: IInvocationOperation query } ||
            query.TargetMethod is not { IsStatic: true, Name: "Any" or "Count", Parameters.Length: 1 } method) return false;
        return method.ContainingAssembly.Name is "System.Linq" or "System.Core" &&
            SymbolEqualityComparer.Default.Equals(method.ContainingType, compilation.GetTypeByMetadataName("System.Linq.Enumerable"));
    }

}
