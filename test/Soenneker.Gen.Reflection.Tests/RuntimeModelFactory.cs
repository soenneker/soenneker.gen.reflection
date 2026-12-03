using System.Collections.Generic;
using Soenneker.Gen.Reflection.Tests.Types;

namespace Soenneker.Gen.Reflection.Tests;

internal static class RuntimeModelFactory<T>
{
    internal static class Nested<U>
    {
        internal static GeneratedTypePlan? Plan() => GeneratedReflection.GetPlan<GenericDestDto<KeyValuePair<T, U>>>();
    }

    internal static GeneratedTypePlan? Get() => GeneratedReflection.GetPlan<GenericDestDto<T[]>>();
    internal static GeneratedTypePlan? Get<U>() => GeneratedReflection.GetPlan(typeof(GenericSourceDto<KeyValuePair<T, U>>));
}
