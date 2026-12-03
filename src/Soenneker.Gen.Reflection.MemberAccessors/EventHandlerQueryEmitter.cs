using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Soenneker.Gen.Reflection.Emitters;

internal static class EventHandlerQueryEmitter
{
    internal static string? Body(IInvocationOperation call, Compilation compilation, CancellationToken ct)
    {
        var framework = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly;
        if (!SymbolEqualityComparer.Default.Equals(call.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Reflection.EventInfo")) ||
            MemberLookupOrigin.Find(call.Instance, compilation, ct) is not { TargetMethod.Name: "GetEvent", Instance: not null } lookup ||
            !SymbolEqualityComparer.Default.Equals(lookup.TargetMethod.ContainingType, framework.GetTypeByMetadataName("System.Type")) ||
            !MemberLookupQueryEmitter.TryReadLookup(lookup, out var name, out var flags)) return null;

        bool add = call.TargetMethod.Name == "AddEventHandler";
        string? branches = MemberLookupOrigin.DescriptorBranches(lookup, compilation, ct, "info",
            (type, guard) => Branch(type, name, flags, add, guard, compilation, ct));
        return branches == null ? null :
            $"void $method(this global::System.Reflection.EventInfo info, object? target, global::System.Delegate? handler) {{\n" +
            branches + $"            info!.{call.TargetMethod.Name}(target, handler); }}";
    }

    private static string? Branch(INamedTypeSymbol type, string name, System.Reflection.BindingFlags flags, bool add,
        string guard, Compilation compilation, CancellationToken ct)
    {
        if (MemberLookupQueryEmitter.FindMatches(type, name, "GetEvent", flags, compilation, ct) is not { Count: 1 } matches ||
            matches[0] is not IEventSymbol member || !member.CanBeReferencedByName || member.IsWindowsRuntimeEvent ||
            !ReflectionSymbols.CanName(member.ContainingType, compilation) || !ReflectionSymbols.CanName(member.Type, compilation) ||
            ReflectionSymbols.IsObsolete(member)) return null;

        var accessor = add ? member.AddMethod : member.RemoveMethod;
        if (accessor?.DeclaredAccessibility != Accessibility.Public || ReflectionSymbols.IsObsolete(accessor)) return null;
        string owner = TypePlanEmitter.Name(member.ContainingType);
        string handler = TypePlanEmitter.Name(member.Type);
        bool boxed = !member.IsStatic && member.ContainingType.IsValueType;
        if (boxed && (member.ContainingType.IsRefLikeType || !ReflectionSymbols.CanUnbox(compilation))) return null;
        if (!member.IsStatic) guard += boxed ? $" && target is {owner}" : $" && target is {owner} instance";
        string receiver = member.IsStatic ? owner : boxed ? $"global::System.Runtime.CompilerServices.Unsafe.Unbox<{owner}>(target!)" : "instance";
        return $"            {{ if ({guard} && (handler is null || handler is {handler})) {{\n" +
            $"                try {{ {receiver}.@{member.Name} {(add ? "+=" : "-=")} ({handler})handler!; return; }}\n" +
            "                catch (global::System.Exception error) { throw new global::System.Reflection.TargetInvocationException(error); }\n" +
            "            } }\n";
    }
}
