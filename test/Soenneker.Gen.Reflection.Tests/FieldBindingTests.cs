using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class FieldBindingTests
{
    private FieldInfo _selected = null!;
    public string Message = "field";

    private void SelectDescriptor()
    {
        _selected = typeof(FieldBindingTests).GetField(nameof(Message))!;
    }

    [Test]
    public void Field_descriptors_assigned_in_a_different_method_request_a_plan()
    {
        SelectDescriptor();
        var read = GeneratedReflection.ResolveFieldGetter(_selected);
        read.Should().NotBeNull();
        read!(this).Should().Be("field");
    }

    [Test]
    public void Bound_field_access_preserves_box_identity_and_CLR_conversions()
    {
        var field = typeof(BoxedFieldModel).GetField(nameof(BoxedFieldModel.Number))!;
        var read = GeneratedReflection.ResolveFieldGetter(field)!;
        var write = GeneratedReflection.ResolveFieldSetter(field)!;
        object box = new BoxedFieldModel();
        write(box, 7);
        read(box).Should().Be(7);
        write(box, (short)42);
        ((BoxedFieldModel)box).Number.Should().Be(42);
        write(box, null);
        read(box).Should().Be(0);
        Action wrongTarget = () => read("wrong");
        wrongTarget.Should().ThrowExactly<ArgumentException>();
        Action nullTarget = () => write(null, 42);
        nullTarget.Should().ThrowExactly<TargetException>();
    }

    [Test]
    public void Static_reads_and_writes_preserve_initialization_errors()
    {
        var field = typeof(FailingFieldInitializer).GetField("Number")!;
        var getter = GeneratedReflection.ResolveFieldGetter(field)!;
        var setter = GeneratedReflection.ResolveFieldSetter(field)!;
        Action read = () => getter(null);
        Action write = () => setter(null, 7);
        read.Should().ThrowExactly<TargetInvocationException>().WithInnerException<TypeInitializationException>();
        write.Should().ThrowExactly<TargetInvocationException>().WithInnerException<TypeInitializationException>();

        var literal = typeof(FieldSelectionModel).GetField("Second")!;
        GeneratedReflection.ResolveFieldSetter(literal).Should().BeNull();
        GeneratedReflection.ResolveFieldGetter(literal)!(new object()).Should().Be("derived");
    }
}
