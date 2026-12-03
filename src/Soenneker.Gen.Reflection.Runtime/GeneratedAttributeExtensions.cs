using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

public static class GeneratedAttributeExtensions
{
    private static IReadOnlyList<GeneratedAttributeData> Select(IGeneratedAttributeProvider provider, bool inherit) =>
        inherit && provider is IGeneratedInheritedAttributeProvider inherited ? inherited.InheritedAttributes : provider.Attributes;

    /// <summary>Tests the declared metadata without constructing attributes.</summary>
    public static bool IsDefined<T>(this IGeneratedAttributeProvider provider) where T : Attribute => IsDefined<T>(provider, false);

    public static bool IsDefined<T>(this IGeneratedAttributeProvider provider, bool inherit) where T : Attribute
    {
        var attributes = Select(provider, inherit);
        for (int i = 0; i < attributes.Count; i++)
            if (typeof(T).IsAssignableFrom(attributes[i].AttributeType))
                return true;
        return false;
    }

    /// <summary>Constructs a fresh instance of the single matching declared attribute. Multiple matches throw AmbiguousMatchException.</summary>
    public static T? GetCustomAttribute<T>(this IGeneratedAttributeProvider provider) where T : Attribute =>
        GetCustomAttribute<T>(provider, false);

    public static T? GetCustomAttribute<T>(this IGeneratedAttributeProvider provider, bool inherit) where T : Attribute
    {
        var attributes = Select(provider, inherit);
        GeneratedAttributeData? match = null;
        for (int i = 0; i < attributes.Count; i++)
        {
            var attribute = attributes[i];
            if (!typeof(T).IsAssignableFrom(attribute.AttributeType))
                continue;
            if (match != null)
                throw new AmbiguousMatchException();
            match = attribute;
        }
        return (T?)match?.CreateInstance();
    }

    /// <summary>Constructs fresh instances of matching attributes, in declaration and then base declaration order.</summary>
    public static T[] GetCustomAttributes<T>(this IGeneratedAttributeProvider provider, bool inherit = false) where T : Attribute
    {
        var attributes = Select(provider, inherit);
        int count = 0;
        for (int i = 0; i < attributes.Count; i++)
            if (typeof(T).IsAssignableFrom(attributes[i].AttributeType))
                count++;
        if (count == 0)
            return Array.Empty<T>();

        var matches = new T[count];
        int index = 0;
        for (int i = 0; i < attributes.Count; i++)
            if (typeof(T).IsAssignableFrom(attributes[i].AttributeType))
                matches[index++] = (T)attributes[i].CreateInstance();
        return matches;
    }
}
