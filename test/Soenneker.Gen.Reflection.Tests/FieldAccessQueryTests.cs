using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class FieldAccessQueryTests
{
    [Test]
    public void Runtime_type_choice_can_select_static_or_boxed_instance_storage()
    {
        object box = new BoxedFieldModel();
        object? Assign(bool useStatic)
        {
            Type type = useStatic ? typeof(FailingFieldInitializer) : typeof(BoxedFieldModel);
            var field = type.GetField("Number")!;
            field.SetValue(box, 15);
            return field.GetValue(box);
        }

        Assign(false).Should().Be(15);
        ((BoxedFieldModel)box).Number.Should().Be(15);
        Action fail = () => Assign(true);
        fail.Should().ThrowExactly<TargetInvocationException>().WithInnerException<TypeInitializationException>();
    }

    [Test]
    public void Static_fields_use_their_declaring_storage_and_ignore_the_receiver()
    {
        const BindingFlags inherited = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        int previous = FieldSelectionBase.Total;
        int previousThreadCount = FieldSelectionModel.ThreadCount;
        try
        {
            typeof(FieldSelectionModel).GetField("Total", inherited)!.SetValue(new object(), 35);
            FieldSelectionBase.Total.Should().Be(35);
            typeof(FieldSelectionModel).GetField("Total", inherited)!.GetValue(null).Should().Be(35);
            typeof(FieldSelectionModel).GetField("ThreadCount")!.SetValue(null, 4);
            FieldSelectionModel.ThreadCount.Should().Be(4);
            typeof(FieldSelectionModel).GetField("Second")!.GetValue(null).Should().Be("derived");
            Action changeConstant = () => typeof(FieldSelectionModel).GetField("Second")!.SetValue(null, "other");
            changeConstant.Should().ThrowExactly<System.FieldAccessException>();
        }
        finally
        {
            FieldSelectionBase.Total = previous;
            FieldSelectionModel.ThreadCount = previousThreadCount;
        }
    }

    [Test]
    public void Repeated_reads_use_the_initialized_member_and_preserve_reassigned_or_aliased_locals()
    {
        var model = new FieldSelectionModel { Text = "inherited", Value = "other" };
        var fixedField = typeof(FieldSelectionModel).GetField("Text")!;
        fixedField.GetValue(model).Should().Be("inherited");
        fixedField.SetValue(model, "updated");
        model.Text.Should().Be("updated");

        var changed = typeof(FieldSelectionModel).GetField("Text")!;
        Action redirect = () => changed = typeof(FieldSelectionModel).GetField("Value")!;
        redirect();
        changed.GetValue(model).Should().Be("other");

        var aliased = typeof(FieldSelectionModel).GetField("Text")!;
        ref var alternate = ref aliased;
        alternate = typeof(FieldSelectionModel).GetField("Value")!;
        aliased.SetValue(model, "redirected");
        model.Value.Should().Be("redirected");
        model.Text.Should().Be("updated");
    }

    [Test]
    public void Field_writes_mutate_the_original_box_and_preserve_CLR_conversions()
    {
        object box = new BoxedFieldModel();
        typeof(BoxedFieldModel).GetField("Number")!.SetValue(box, 23);
        ((BoxedFieldModel)box).Number.Should().Be(23);
        typeof(BoxedFieldModel).GetField("Number")!.SetValue(box, (short)12);
        typeof(BoxedFieldModel).GetField("Number")!.GetValue(box).Should().Be(12);
        typeof(BoxedFieldModel).GetField("Number")!.SetValue(box, null);
        ((BoxedFieldModel)box).Number.Should().Be(0);
        typeof(BoxedFieldModel).GetField("Optional")!.SetValue(box, 43);
        ((BoxedFieldModel)box).Optional.Should().Be(43);
        typeof(BoxedFieldModel).GetField("Optional")!.SetValue(box, null);
        ((BoxedFieldModel)box).Optional.Should().BeNull();
        Action invalid = () => typeof(BoxedFieldModel).GetField("Number")!.SetValue(box, "invalid");
        invalid.Should().ThrowExactly<ArgumentException>();
        Action wrong = () => typeof(BoxedFieldModel).GetField("Number")!.GetValue(new object());
        wrong.Should().ThrowExactly<ArgumentException>();
    }

    [Test]
    public void Static_initialization_failure_preserves_the_reflection_exception_chain()
    {
        Action read = () => typeof(FailingFieldInitializer).GetField("Number")!.GetValue(null);
        read.Should().ThrowExactly<TargetInvocationException>().WithInnerException<TypeInitializationException>();
        Action write = () => typeof(FailingFieldInitializer).GetField("Number")!.SetValue(new object(), 4);
        write.Should().ThrowExactly<TargetInvocationException>().WithInnerException<TypeInitializationException>();
    }
}
