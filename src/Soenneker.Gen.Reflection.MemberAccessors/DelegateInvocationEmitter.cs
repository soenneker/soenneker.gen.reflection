using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class DelegateInvocationEmitter
{
    internal static string? Body(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.TypeKind != TypeKind.Delegate || type.DelegateInvokeMethod is not { } method ||
            !ReflectionSymbols.CanName(type, compilation) || method.ReturnsByRef || method.ReturnsByRefReadonly ||
            method.HasUnsupportedMetadata || method.IsVararg || !method.ReturnsVoid && (method.ReturnType.IsRefLikeType || !ReflectionSymbols.CanName(method.ReturnType, compilation)) ||
            method.Parameters.Any(p => p.RefKind is not (RefKind.None or RefKind.Ref or RefKind.In or RefKind.Out) ||
                p.Type.IsRefLikeType || !ReflectionSymbols.CanName(p.Type, compilation)))
            return null;

        string owner = TypePlanEmitter.Name(type);
        var code = new StringBuilder();
        string arity = method.Parameters.IsEmpty ? "(arguments == null || arguments.Length == 0)" : $"arguments is {{ Length: {method.Parameters.Length} }}";
        string writable = method.Parameters.Any(p => p.RefKind != RefKind.None) ? " && arguments!.GetType() == typeof(object[])" : "";
        code.AppendLine($"            if (callback.GetType() != typeof({owner}) || !({arity}{writable})) {{ result = null; return false; }}");
        var arguments = new List<string>();
        var copyBack = new StringBuilder();
        foreach (var p in method.Parameters)
        {
            string value = "value" + p.Ordinal;
            string local = "arg" + p.Ordinal;
            string slot = $"arguments![{p.Ordinal}]";
            var test = p.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                ? nullable.TypeArguments[0] : p.Type;
            string preserveDefaultBinding = test.IsReferenceType && (!test.IsSealed || TypePlanEmitter.Name(test) == "global::System.Reflection.Missing")
                ? $" || object.ReferenceEquals({value}, global::System.Type.Missing)" : "";
            code.AppendLine($"            object? {value} = {slot};");
            code.AppendLine($"            if (({value} != null && {value} is not {TypePlanEmitter.Name(test)}){preserveDefaultBinding}) {{ result = null; return false; }}");
            string parameterType = TypePlanEmitter.AnnotatedName(p.Type);
            var localType = p.RefKind == RefKind.Out && p.Type.IsReferenceType ? p.Type.WithNullableAnnotation(NullableAnnotation.Annotated) : p.Type;
            code.AppendLine($"            {TypePlanEmitter.AnnotatedName(localType)} {local} = {value} == null ? default! : ({parameterType}){value};");
            string modifier = p.RefKind switch { RefKind.Out => "out ", RefKind.Ref => "ref ", RefKind.In => "in ", _ => "" };
            arguments.Add(modifier + local);
            if (p.RefKind != RefKind.None || p.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
                copyBack.AppendLine($"            {slot} = {local};");
        }
        string delegateType = TypePlanEmitter.AnnotatedName(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
        string invocation = $"(({delegateType})callback)({string.Join(", ", arguments)})";
        string invoke = method.ReturnsVoid ? invocation + "; result = null;" : "result = " + invocation + ";";
        code.AppendLine($"            try {{ {invoke} }}");
        code.AppendLine("            catch (global::System.Exception e) { throw new global::System.Reflection.TargetInvocationException(e); }");
        // The CLR also reboxes by-value Nullable<T> arguments during successful copy-back.
        code.Append(copyBack).AppendLine("            return true;");
        return code.ToString();
    }
}
