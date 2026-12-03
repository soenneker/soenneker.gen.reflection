using System;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ProviderOwnershipTests
{
    [Test]
    public void Declaring_assembly_precedes_a_newer_import_and_unrelated_providers_skip_the_owner_lookup()
    {
        var target = typeof(ProviderOwnershipTests);
        var owned = new GeneratedTypePlan(target, [], [], [], [], [], true);
        var imported = new GeneratedTypePlan(target, [], [], [], [], [], false);
        int unrelatedOwnerQueries = 0;

        Func<Type, bool, GeneratedTypePlan?> owner = (type, _) => type == target ? owned : null;
        Func<Type, bool, GeneratedTypePlan?> importer = (type, declaredOnly) =>
        {
            if (type != target) return null;
            if (!declaredOnly) return imported;
            unrelatedOwnerQueries++;
            return null;
        };

        GeneratedReflection.RegisterProvider(owner, null, null, target.Assembly);
        GeneratedReflection.RegisterProvider(importer, null, null, typeof(string).Assembly);
        GeneratedReflection.GetPlan(target).Should().BeSameAs(owned);
        unrelatedOwnerQueries.Should().Be(0);
        GC.KeepAlive(owner);
        GC.KeepAlive(importer);
    }
}
