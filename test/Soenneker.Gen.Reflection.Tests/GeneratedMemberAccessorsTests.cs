using AwesomeAssertions;

[assembly: Soenneker.Gen.Reflection.GenerateMemberAccessors(typeof(Soenneker.Gen.Reflection.Tests.FastAccessModel))]

namespace Soenneker.Gen.Reflection.Tests;

public class GeneratedMemberAccessorsTests
{
    [Test]
    public void Resolve_preserves_member_kind_and_write_accessibility()
    {
        var model = new FastAccessModel();
        var field = typeof(FastAccessModel).GetField(nameof(model.Field))!;
        var access = GeneratedMemberAccessors.Resolve(field);
        access.Setter!(model, 19);
        access.Getter!(model).Should().Be(19);
        GeneratedMemberAccessors.Resolve(field).Setter.Should().BeSameAs(access.Setter);
        var readOnly = typeof(FastAccessModel).GetProperty(nameof(model.ReadOnly))!;
        GeneratedMemberAccessors.Resolve(readOnly).Setter.Should().BeNull();
        GeneratedMemberAccessors.Resolve(typeof(string).GetProperty(nameof(string.Length))!).Getter.Should().BeNull();
    }
}
