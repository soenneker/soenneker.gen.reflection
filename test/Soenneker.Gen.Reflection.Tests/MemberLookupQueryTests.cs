using System;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class MemberLookupQueryTests
{
    public static string Echo(string value, int repeat) => string.Concat(value, repeat);

    [Test]
    public void Static_lookup_preserves_CLR_method_identity_metadata_and_invocation()
    {
        var type = typeof(MemberLookupQueryTests);
        Func<string, MethodInfo?> original = type.GetMethod;
        var found = type.GetMethod(nameof(Echo))!;
        ReferenceEquals(found, original(nameof(Echo))).Should().BeTrue();
        found.ReflectedType.Should().Be(type);
        found.GetParameters()[1].Name.Should().Be("repeat");
        found.Invoke(null, ["test", 3]).Should().Be("test3");
        typeof(MemberLookupQueryTests).GetMethod(nameof(Echo))!.GetParameters().Length.Should().Be(2);
        Func<string, MethodInfo?> genericOriginal = typeof(MethodLookupOwner<string>).GetMethod;
        var generic = typeof(MethodLookupOwner<string>).GetMethod("Identity")!;
        ReferenceEquals(generic, genericOriginal("Identity")).Should().BeTrue();
        generic.GetParameters()[0].ParameterType.Should().Be(typeof(string));
        typeof(ParameterModel).GetMethod("Directions")!.GetParameters().LongLength.Should().Be(3);
        Expression<Func<int>> expression = () => typeof(MemberLookupQueryTests).GetMethod(nameof(Echo))!.GetParameters().Length;
        expression.Compile()().Should().Be(2);
    }

    [Test]
    public void Missing_names_respect_scope_inheritance_and_custom_runtime_receivers()
    {
        typeof(DerivedBindingModel).GetMethod("Twice").Should().BeNull();
        var inherited = typeof(DerivedBindingModel).GetMethod("Twice", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)!;
        inherited.ReflectedType.Should().Be(typeof(DerivedBindingModel));
        typeof(MemberLookupQueryTests).GetProperty("Missing").Should().BeNull();
        typeof(MemberLookupQueryTests).GetField("Missing").Should().BeNull();
        typeof(MemberLookupQueryTests).GetEvent("Missing").Should().BeNull();

        static MethodInfo? Lookup(Type unknown, bool known)
        {
            var type = known ? typeof(MemberLookupQueryTests) : unknown;
            return type.GetMethod("Format");
        }
        Lookup(typeof(DelegateBindingModel), true).Should().BeNull();
        Action ambiguous = () => Lookup(new TypeDelegator(typeof(DelegateBindingModel)), false);
        ambiguous.Should().ThrowExactly<AmbiguousMatchException>();
        Action invalid = () => Lookup(null!, false);
        invalid.Should().ThrowExactly<NullReferenceException>();
    }
}
