using System;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class EnumParseTests
{
    [Test]
    public void Typed_string_and_span_parsing_preserves_aliases_numbers_flags_and_errors()
    {
        Enum.Parse<EnumQueryAlias>("Negative").Should().Be(EnumQueryAlias.Negative);
        Enum.Parse<EnumQueryAlias>("negative".AsSpan(), true).Should().Be(EnumQueryAlias.Negative);
        Enum.TryParse<EnumQueryAlias>("Zero".AsSpan(), out var alias).Should().BeTrue();
        alias.Should().Be(EnumQueryAlias.None);
        Enum.TryParse<AttributeTargets>("Class, Method", true, out var flags).Should().BeTrue();
        flags.Should().Be(AttributeTargets.Class | AttributeTargets.Method);
        Enum.Parse<EnumQueryAlias>("  -4 ").Should().Be(EnumQueryAlias.Negative);
        Enum.TryParse<EnumQueryAlias>((string?)null, out alias).Should().BeFalse();
        alias.Should().Be(default(EnumQueryAlias));
        Action overflow = () => Enum.Parse<EnumQueryAlias>("999999");
        overflow.Should().ThrowExactly<OverflowException>();
    }

    [Test]
    public void Runtime_type_and_case_collisions_match_the_CLR()
    {
        Func<Type, string, bool, object> clr = Enum.Parse;
        Type selected = typeof(EnumCaseVariants);
        foreach (var name in new[] { "Item", "ITEM", "item" })
        {
            Enum.Parse(selected, name, true).Should().Be(clr(selected, name, true));
            Enum.TryParse(selected, name.AsSpan(), true, out object? result).Should().BeTrue();
            result.Should().Be(clr(selected, name, true));
        }
        selected = typeof(DayOfWeek);
        Enum.Parse(selected, "Friday".AsSpan()).Should().Be(DayOfWeek.Friday);
        Enum.TryParse(selected, "invalid", out object? missing).Should().BeFalse();
        missing.Should().BeNull();
    }
}
