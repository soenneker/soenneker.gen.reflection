using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System;
using System.Buffers;
using System.Linq;
using System.Text;

namespace Soenneker.Gen.Reflection.Emitters;

/// <summary>
/// Base emitter class providing common functionality for all emitters
/// </summary>
internal static class Emitter
{
    /// <summary>
    /// Adds generated source to the compilation
    /// </summary>
    public static void AddSource(SourceProductionContext context, string fileName, StringBuilder stringBuilder)
    {
        string content = stringBuilder.ToString().Replace("\r\n", "\n");
        context.AddSource(fileName, SourceText.From(content, Encoding.UTF8));
    }

    /// <summary>
    /// Gets the target namespace from the compilation
    /// </summary>
    public static string GetTargetNamespace(Compilation compilation)
    {
        // Use the assembly name as the namespace
        // Dots are valid in namespaces, so we keep them
        string assemblyName = compilation.AssemblyName ?? "GeneratedReflection";

        // Only clean up characters that are invalid in namespaces
        assemblyName = assemblyName.Replace(" ", "").Replace("-", "_");

        return assemblyName;
    }

    /// <summary>
    /// Sanitizes a type name for use in generated class names
    /// </summary>
    public static string SanitizeTypeName(string typeName)
    {
        int first = 0;
        while (first < typeName.Length && typeName[first] is not ('<' or '>' or ',' or ' ' or '.' or '[' or ']' or '?' or '&'))
            first++;

        if (first == typeName.Length)
            return char.IsDigit(typeName[0]) ? "T" + typeName : typeName;

        // The longest replacement is "Nullable". Leave room for a leading digit prefix.
        int capacity = checked(first + (typeName.Length - first) * 8 + 1);
        char[]? rented = null;
        Span<char> buffer = capacity <= 768 ? stackalloc char[capacity] : (rented = ArrayPool<char>.Shared.Rent(capacity));
        try
        {
            typeName.AsSpan(0, first).CopyTo(buffer.Slice(1));
            int offset = first + 1;
            for (int i = first; i < typeName.Length; i++)
            {
                char c = typeName[i];
                switch (c)
                {
                    case '>': case ' ': case '.': case ']': continue;
                    case '<': "Of".AsSpan().CopyTo(buffer.Slice(offset)); offset += 2; break;
                    case ',': "And".AsSpan().CopyTo(buffer.Slice(offset)); offset += 3; break;
                    case '[': "Array".AsSpan().CopyTo(buffer.Slice(offset)); offset += 5; break;
                    case '?': "Nullable".AsSpan().CopyTo(buffer.Slice(offset)); offset += 8; break;
                    case '&': "Ref".AsSpan().CopyTo(buffer.Slice(offset)); offset += 3; break;
                    default: buffer[offset++] = c; break;
                }
            }

            Span<char> result = buffer.Slice(1, offset - 1);
            if (!char.IsDigit(result[0]))
                return result.ToString();

            buffer[0] = 'T';
            return buffer.Slice(0, offset).ToString();
        }
        finally
        {
            if (rented != null)
                ArrayPool<char>.Shared.Return(rented);
        }
    }

    /// <summary>
    /// Gets the type name from a type symbol
    /// </summary>
    public static string GetTypeName(ITypeSymbol typeSymbol)
    {
        if (typeSymbol is IArrayTypeSymbol arrayType)
        {
            return GetTypeName(arrayType.ElementType) + "[]";
        }

        if (typeSymbol is INamedTypeSymbol namedType && namedType.IsGenericType)
        {
            return namedType.Name + "`" + namedType.TypeParameters.Length;
        }
        
        // Handle special cases for built-in types
        return typeSymbol.SpecialType switch
        {
            SpecialType.System_String => "String",
            SpecialType.System_Int32 => "Int32",
            SpecialType.System_Boolean => "Boolean",
            SpecialType.System_Object => "Object",
            SpecialType.System_Void => "Void",
            _ => typeSymbol.Name
        };
    }

    /// <summary>
    /// Formats a type symbol as fully qualified
    /// </summary>
    public static string FormatFullyQualified(ITypeSymbol typeSymbol)
    {
        if (typeSymbol is IArrayTypeSymbol arrayType)
        {
            return FormatFullyQualified(arrayType.ElementType) + "[]";
        }

        if (typeSymbol is INamedTypeSymbol named)
        {
            string ns = named.ContainingNamespace is null || named.ContainingNamespace.IsGlobalNamespace
                ? "global::"
                : "global::" + named.ContainingNamespace.ToDisplayString() + ".";
            string name = named.Name;
            if (named.IsGenericType)
            {
                string args = string.Join(", ", named.TypeArguments.Select(FormatFullyQualified));
                return ns + name + "<" + args + ">";
            }
            return ns + name;
        }

        return typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    }

    /// <summary>
    /// Checks if a type symbol is nullable
    /// </summary>
    public static bool IsNullableType(ITypeSymbol typeSymbol)
    {
        if (typeSymbol is INamedTypeSymbol namedType)
        {
            return namedType.IsGenericType && namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        }
        return false;
    }

    /// <summary>
    /// Gets the underlying type name for nullable types
    /// </summary>
    public static string GetUnderlyingTypeName(ITypeSymbol typeSymbol)
    {
        if (IsNullableType(typeSymbol) && typeSymbol is INamedTypeSymbol namedType)
        {
            ITypeSymbol underlyingType = namedType.TypeArguments[0];
            return $"\"{GetTypeName(underlyingType)}\"";
        }
        return "null";
    }

    /// <summary>
    /// Gets generic type argument names
    /// </summary>
    public static string GetGenericTypeArgumentNames(ITypeSymbol typeSymbol)
    {
        if (typeSymbol is INamedTypeSymbol namedType && namedType.IsGenericType)
        {
            var typeArguments = namedType.TypeArguments;
            var names = new string[typeArguments.Length];
            for (var i = 0; i < typeArguments.Length; i++)
                names[i] = $"\"{GetTypeName(typeArguments[i])}\"";
            return $"new string[] {{ {string.Join(", ", names)} }}";
        }
        return "null";
    }

    /// <summary>
    /// Gets the underlying type ID for nullable types (optimized version)
    /// </summary>
    public static string GetUnderlyingTypeId(ITypeSymbol typeSymbol)
    {
        if (IsNullableType(typeSymbol) && typeSymbol is INamedTypeSymbol namedType)
        {
            ITypeSymbol underlyingType = namedType.TypeArguments[0];
            return $"{(ulong)SymbolEqualityComparer.Default.GetHashCode(underlyingType)}UL";
        }
        return "null";
    }

    /// <summary>
    /// Gets generic type argument IDs (optimized version)
    /// </summary>
    public static string GetGenericTypeArgumentIds(ITypeSymbol typeSymbol)
    {
        if (typeSymbol is INamedTypeSymbol namedType && namedType.IsGenericType)
        {
            var typeArguments = namedType.TypeArguments;
            var ids = new string[typeArguments.Length];
            for (var i = 0; i < typeArguments.Length; i++)
                ids[i] = $"{(ulong)SymbolEqualityComparer.Default.GetHashCode(typeArguments[i])}UL";
            return $"new ulong[] {{ {string.Join(", ", ids)} }}";
        }
        return "null";
    }
}
