[![](https://img.shields.io/nuget/v/soenneker.gen.reflection.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.gen.reflection/)
[![](https://img.shields.io/github/actions/workflow/status/soenneker/soenneker.gen.reflection/publish-package.yml?style=for-the-badge)](https://github.com/soenneker/soenneker.gen.reflection/actions/workflows/publish-package.yml)
[![](https://img.shields.io/nuget/dt/soenneker.gen.reflection.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.gen.reflection/)
[![](https://img.shields.io/github/actions/workflow/status/soenneker/soenneker.gen.reflection/codeql.yml?label=CodeQL&style=for-the-badge)](https://github.com/soenneker/soenneker.gen.reflection/actions/workflows/codeql.yml)

# Soenneker.Gen.Reflection

A C# source generator for named member access and lightweight type metadata.

## Install

Add the package directly to each project containing generated reflection calls:

```bash
dotnet add package Soenneker.Gen.Reflection
```

Source generators do not flow transitively through ordinary project references.

## Accessors for reflection-based libraries

A library that receives a runtime `PropertyInfo` or `FieldInfo` can reference this package and call `GeneratedMemberAccessors.Resolve(member)` once while binding its model. The returned getter and setter use ordinary object-based delegates. Either can be null. The library can use its existing accessor for each missing delegate.

Mark a model type parameter with `[GenerateMemberAccessors]` on the library API, including its interface declaration when callers use an interface. For example, `Generate<[GenerateMemberAccessors] T>()` allows the registration generator in the consuming project to discover `Generate<Customer>()`. Callers can also register a specific closed type using `[assembly: GenerateMemberAccessors(typeof(Customer))]`. The registration generator flows through the package’s buildTransitive assets.

Registration covers public instance fields and non-indexed properties on the selected class and its base classes. Read-only and init-only members receive getters when available. Public fields and properties on source models also discover nested source types, including array and generic collection elements. Register external nested types explicitly. Registration supplies delegates for member access. The library still owns discovery, construction, and fallback for runtime-only types.
## Compiled type plans

```csharp
var plan = GeneratedReflection.GetPlan<Customer>()!;
var constructor = plan.GetConstructor(typeof(string))!;
object customer = constructor.Invoke(null, "Ada")!;
var name = plan.GetMember("Name", System.Reflection.MemberTypes.Property);
object? value = name?.Getter?.Invoke(customer);
var update = plan.GetMethod("UpdateAddress", typeof(string));
update?.Invoke(customer, "Main Street");
```

`GetPlan<T>()` and `GetPlan(typeof(Customer))` request generation. For a runtime `Type`, the compiler also discovers candidate models from expressions such as `model.GetType()`, local initializers, and conditional choices. Apply `[GenerateMemberAccessors]` to a `Type` parameter on a library API to request plans in the calling project. Calls through local functions and source methods can forward a model parameter, including closed type arguments supplied to a generic wrapper. A runtime type with no generated plan returns null. Each participating assembly publishes one weakly held resolver. The shared API prefers a plan emitted by the declaring assembly. Within the calling project, `GeneratedPlans.GetPlan<T>()` goes directly to its generated dispatch code. Capture a constructor, method or accessor when repeatedly operating on the same member. For supported signatures, `GetDelegate<Func<Customer, int, int>>()` returns a typed open delegate that takes the customer and an integer argument, avoiding an argument array and boxing. By-reference parameters and value-type instance methods use `Invoke`.

For a model from a referenced assembly, requesting the root also discovers same-assembly models used by its public instance fields, properties, and constructor parameters, including array elements and generic arguments. For example, requesting an order can also generate the plan for the line items in its list.

Passing one through four individual parameter types to `GetMethod`, `GetConstructor`, or `GetIndexer` uses
generated signature checks. For supported calls, passing one through four ordinary arguments to `Invoke`
also avoids creating an argument array. For `ref` or `out`, pass an array to receive updated arguments.
`call.GetParameter(i)` exposes the name, type, direction, optional status, attributes, and boxed default value.
`plan.HasCompletePublicConstructors` identifies source classes whose public constructors are fully represented.

For a closed delegate type, `plan.DelegateInvoke` exposes its compiled invocation signature. Call
`plan.DelegateInvoke!.Invoke(callback, arguments)` to invoke an existing delegate with boxed arguments,
including multicast delegates and supported by-reference signatures. A typed caller can bind the open
delegate once with `GetDelegate`. Plans also expose `IsInstanceOfType(value)` and `CreateArray(length)`
for runtime type tests and one-dimensional array allocation. To resolve a registered closed generic type,
use `GeneratedPlans.GetClosedType(typeof(Dictionary<,>), keyType, valueType)`. The arguments use CLR
order, including enclosing type arguments for nested types. An unavailable combination returns null.

Enable `<SoennekerReflectionInterceptGenericDispatch>true</SoennekerReflectionInterceptGenericDispatch>` in the calling project to specialize paired methods such as `object Generate(Type type)` and `T Generate<T>()`. Mark the generic method with `[GenerateGenericDispatch]` and the equivalent, nonvirtual class overload with `[GenerateGenericDispatch(AllowDirectCall = true)]`. A call with a known type literal invokes the generic overload directly. A runtime argument with up to eight observed compatible types uses identity checks and calls the original overload on a miss. Calls inside expression trees retain the original method.

Enable `<SoennekerReflectionInterceptGenericTypes>true</SoennekerReflectionInterceptGenericTypes>` in a project to compile ordinary `Type.MakeGenericType` calls. A supported literal call emits the closed `typeof` directly. Calls with runtime arguments check the closed generic types observed in participating projects and fall back to the original virtual method on a miss. Enable the option in the calling library and in consuming projects that supply closed types. Libraries such as AutoBogus that only need the runtime plans and interceptors can set `<SoennekerReflectionGenerateMetadata>false</SoennekerReflectionGenerateMetadata>` to avoid exporting duplicate legacy metadata types into the consumer. The shared `GeneratedReflection.GetClosedType(definition, arguments)` API queries those registrations without constructing missing types or caching query results.

Enable `<SoennekerReflectionInterceptTypeQueries>true</SoennekerReflectionInterceptTypeQueries>` to compile supported calls on a literal `typeof(...)` receiver. This covers generic arguments and definitions, array element types and ranks, array type construction, enum underlying types, and instance checks. Each nonempty `GetGenericArguments()` result is a fresh writable array, including when a caller mutates a previous result. Queries with unsupported operands retain their usual CLR behavior.

`Enum.Parse` and `Enum.TryParse` can compile exact enum names to constants for string and span inputs. The generator handles closed generic calls and runtime type arguments whose possible enum types are visible at the call site. Inputs such as numbers, comma-separated flags, and names requiring case folding retain CLR parsing behavior.

The same option compiles `Enum.ToObject` for integral overloads and boxed values of the observed enum's underlying type. Generated conversions preserve truncation and return a fresh box. Other boxed inputs use the CLR overload. It also compiles `Enum.GetNames`, `GetValues`, `GetValuesAsUnderlyingType`, `GetName`, and `IsDefined`, including the corresponding instance methods on `Type`. Closed generic calls use the enum constants directly. Open generic helpers and runtime `Type` arguments dispatch to enums declared in the calling project or observed there through `typeof` or an enum query. Other enum types use the CLR. Queries that select a name among aliases use the CLR to preserve its choice. Returned arrays retain their normal mutability.

Enable `<SoennekerReflectionInterceptArrayAccess>true</SoennekerReflectionInterceptArrayAccess>` to compile `Array.GetValue` and `SetValue` for array types used in the project. Fixed indices and index arrays support both `int` and `long`. The generated code indexes matching arrays directly. Reads through `Array` still box value-type elements as required by the return type. Writes requiring a CLR conversion and unknown shapes fall back to the original overload.

A generated field or property exposes `ValueTypeTraits` for testing CLR type categories without inspecting the member's type at runtime. Its `CheckedSetter` delegate combines the type check and assignment. It returns false for an incompatible value and accepts null for reference and nullable types.

Plans enumerate supported public **declared** fields, properties, constructors, ordinary methods and events. Accessors and invokers use direct C# calls, including boxed struct mutation and static members. Method lookup uses exact parameter types. For by-reference parameters use `MakeByRefType()` and pass a reusable object array to receive updates. Event descriptors expose `Add` and `Remove`. The `Attributes` list includes representable declared attributes, their constructor signatures and arguments, and named arguments, without running attribute constructors. Unsupported attribute constants and inaccessible attribute types are omitted. Target exceptions propagate directly.

Use the indexer’s metadata name (usually `Item`) and its index parameter types to select an overload. `Setter` takes the assigned value after the indices. Binding a typed delegate once avoids argument arrays and boxing on subsequent calls.

```csharp
var item = GeneratedReflection.GetPlan<List<int>>()!.GetIndexer("Item", typeof(int))!;
var set = item.Setter!.GetDelegate<Action<List<int>, int, int>>()!;
set(values, 0, 42);
```
Open method definitions, ref-like and pointer signatures, and runtime binder conversions require other APIs. Construction is omitted for source partial types and for constructors that cannot satisfy required members. `HasCompleteInstanceAccessors` lets libraries distinguish source types whose declared instance fields and properties can all be bound from the plan.

## What is stored at runtime

A plan holds fixed metadata for a type selected during compilation. Each category (members, constructors, methods, events, indexers, type relationships, and attributes) initializes on first use through CLR static initialization. Successful calls and misses do not insert lookup results into a dictionary. Compiled lookup uses emitted type, name, and signature checks. Attribute factories construct a fresh instance for every request.

The shared runtime API holds a weak reference to one resolver per participating assembly for cross-library calls such as AutoBogus binding a model from an application. The assembly-local `GeneratedPlans` API bypasses that list. The old explicit per-type registration APIs still accept earlier generator output. The separate lightweight metadata API also retains its manual registry APIs. The named-access extensions can use runtime reflection for an unknown member.

## Non-public declarations and generic calls

```csharp
var plan = GeneratedPlans.GetPlan<Customer>()!;
var setter = plan.NonPublic.GetMember("Sequence", System.Reflection.MemberTypes.Property)?.Setter;
setter?.Invoke(customer, 42);
```

Non-public plans include eligible explicitly declared fields, property accessors, constructors, and ordinary methods of source classes and structs. Generated .NET `UnsafeAccessor` stubs target the declaring type. Closed generic owners use matching generic constraints. Public lookup preserves public accessor visibility. Non-public virtual methods, generic methods, indexers, init-only setters, by-reference method parameters, static class owners and types nested inside generic owners are outside this path. Private declarations in referenced binaries are not discovered.

The generator specializes public generic methods on selected types when it sees a concrete C# call or an explicit closed method group. `GetGenericMethod("Echo", new[] { typeof(int) }, typeof(int))` retrieves the generated call to `Echo<int>(int)`. A library with a parameterless generic method and a same-name `Type` overload can annotate both with `[GenerateGenericDispatch]`. A call to the annotated overload with a `typeof(Customer)` argument then emits the matching unconstrained single-type-argument call. Libraries can retrieve it with `GeneratedReflection.GetGenericMethod(typeof(Owner), "Method", runtimeType)`. AutoBogus uses this for `Generate(Type)`.

For field enumeration, `plan.TryGetFields(flags, out var fields)` returns a shared read-only list for a complete
selection. Field order follows the metadata available to the compiler. Reference assemblies can order fields differently from their runtime implementations. The selection respects visibility, instance/static scope, `DeclaredOnly`, and `FlattenHierarchy`. Use
`TryGetField(name, flags, out var field)` for a named lookup, including `IgnoreCase` and derived field hiding.
A complete search can return an empty list or a null field. A false result signals that runtime metadata is
needed, for example when requesting private fields from a reference assembly.

`TryGetProperties(flags, out var properties)` selects ordinary properties and indexers, including inherited
properties. Each descriptor exposes its declaring type and either `Member` or `Indexer`. Named lookup
accepts an optional exact return type and exact index parameter types. An ambiguous name throws
`AmbiguousMatchException`. As with fields, a false result requests fallback for an incomplete selection.

### Generic methods selected at runtime

For a parameterless method with one generic argument, `GeneratedReflection.TryInvokeGeneric(typeof(Factory), "Create", modelType, factory, out var result)` calls an observed specialization directly. A bound plan exposes the same operation. A successful method can return null. Target exceptions propagate directly.

For methods taking ordinary parameters, `GeneratedReflection.GetGenericMethod(typeof(Factory), "Convert", [typeof(int), typeof(string)], [typeof(int)])` looks up the exact closed signature across participating assemblies. A literal signature requests generation when the generator can validate the type arguments and bind the direct C# call. A runtime signature retrieves an existing specialization. Use the returned descriptor to invoke the method or bind a typed delegate.

When a pair of overloads uses `[GenerateGenericDispatch]`, a call to the type-taking overload with a runtime variable also requests specializations for the models registered by that consuming project.

### Existing DynamicInvoke calls

Set `<SoennekerReflectionInterceptDelegates>true</SoennekerReflectionInterceptDelegates>` in a project that calls `Delegate.DynamicInvoke`. The generator emits typed invocation code for supported delegate signatures. A receiver declared as `Delegate` can use a concrete delegate type observed in that project or a plan registered by the consumer. Enable the same option in a consuming project to publish its observed delegate signatures, including when the invocation lives in another assembly. This generates the invoker without a full reflection plan for the delegate or its base classes.

Calls retain multicast order, wrap target exceptions, and update argument arrays after successful invocation. Runtime conversions, unsupported signatures, and unregistered delegate types fall through to the original overload. For a library that owns its fallback, `GeneratedReflection.TryDynamicInvoke(callback, arguments, out result)` returns false when CLR binding is needed.

## Activator and array call sites

Set `<SoennekerReflectionInterceptActivation>true</SoennekerReflectionInterceptActivation>` in the consuming
project to specialize existing parameterless `Activator.CreateInstance<Model>()` and
`Activator.CreateInstance(typeof(Model))` calls. Calls taking a runtime `Type` dispatch to constructors
seen at concrete activation sites in that compilation and then to plans registered in participating assemblies.
A library can contain only runtime activation calls and still construct models registered by its caller.
The `Activator.CreateInstance(Type, params object?[]?)` overload also compiles to direct constructor calls
for supported literal types and registered models. For multiple fixed signatures of the same arity,
the generated code checks exact argument types. For a single signature of that arity, it accepts
assignable, non-null arguments. Cases requiring binder conversions, null argument elements, optional
parameters, by-reference parameters or parameter arrays retain CLR overload selection.
`Array.CreateInstance(typeof(Element), length)` and the two- and three-length overloads allocate the typed
array directly. Expression trees retain their original method references. Assembly loading, missing
constructors, and overloads taking an explicit binder use the CLR.

Libraries receiving a runtime `Type` can call `GeneratedReflection.TryCreateInstance(type, out var instance)`
to use a registered plan across assemblies. A nullable value type can succeed with a null instance.
Constructor exceptions propagate directly from this API. Intercepted Activator calls preserve the CLR's
`TargetInvocationException` behavior.

## Type discovery, enums and attributes

```csharp
var handlers = GeneratedPlans.GetImplementations<IOrderHandler>();
var flags = GeneratedReflection.GetEnum<OrderFlags>()!;
bool found = flags.TryGetValue("Submitted", out var submitted);
var table = GeneratedPlans.GetPlan<Order>()!.GetMember("Number", System.Reflection.MemberTypes.Property);
var display = table?.GetCustomAttribute<System.ComponentModel.DisplayNameAttribute>();
```

Implementation catalogs enumerate accessible concrete declarations from the consuming compilation and produce a fixed list of types. Generic or literal calls request the catalog. An assembly attribute such as `[assembly: GenerateTypeCatalog(typeof(IHandler<>))]` also makes a catalog available to dynamic callers. An open generic contract can return open implementation definitions. Referenced assemblies, runtime plugins, and output from other generators are outside a source catalog.

Enum tables expose names, values in unsigned numeric order, aliases, the underlying type and flags metadata. Enum name lookup uses exact declared names. `plan.Shape` exposes the accessible base type, implemented interfaces, generic definition/arguments, nullable underlying type, and array rank and element type. Plans for arrays and nullable wrappers provide shape metadata.

Types, fields, properties, methods, constructors, events and indexers expose declared attribute metadata. Method return and parameter attributes are available separately. `IsDefined<T>()` checks metadata. `GetCustomAttribute<T>()` constructs a fresh instance and throws for multiple matches. Check `GeneratedAttributeData.CanCreateInstance` when a constructor or named argument may be inaccessible. Pass `inherit: true` to `IsDefined<T>`, `GetCustomAttribute<T>`, or `GetCustomAttributes<T>` to include attributes on base classes and overridden methods, properties and events. The generator applies `AttributeUsage.Inherited` and `AllowMultiple` during compilation. Parameter and return attributes are declared-only.
## Named member access

```csharp
using Soenneker.Gen.Reflection;

int age = person.ReadPropertyGen<int>(nameof(Person.Age));
person.WritePropertyGen(nameof(Person.Age), age + 1);
var balance = account.ReadFieldGen<decimal>(nameof(Account.Balance));
account.WriteFieldGen(nameof(Account.Balance), balance + 10m);
object? receipt = account.InvokeMethodGen(nameof(Account.Deposit), 10m);
```

Use these extension methods in place of repeated public member lookup and access. The generator inspects calls in the consuming project and emits direct C# access for eligible class receivers and constant names (including `nameof`). At execution it checks the actual receiver type. A runtime name and an `object` receiver can reuse a specialization discovered elsewhere in the project.

For other combinations, property and field calls use the runtime type’s case-sensitive `GetProperty` or `GetField`. Missing members throw `MissingMemberException`. Method calls use public instance `InvokeMember` binding for overloads and arguments requiring conversion. Exceptions from invoked methods or property accessors are wrapped in `TargetInvocationException`. A write to a struct operates on the boxed instance. Runtime-only lookup requires the corresponding members to be preserved in trimmed applications.

## Type metadata


```csharp
using Soenneker.Gen.Reflection;

var person = new Person { Name = "Ada", Age = 37 };
TypeInfoGen type = person.GetTypeGen();

Console.WriteLine(type.Name);             // Person
Console.WriteLine(type.IsReferenceType);  // True

PropertyInfoGen? name = type.GetProperty("Name");
if (name.HasValue && name.Value.CanRead)
{
    Console.WriteLine(name.Value.GetValue(person));
}
```

The generator discovers the compile-time receiver type and emits a more-specific extension overload that returns precomputed metadata. The receiver is not inspected at runtime, so a null reference can still be used to obtain its compile-time type metadata; member getters still require a valid compatible instance.

## Available metadata

`TypeInfoGen` exposes:

- `Name`, `FullName`, and `AssemblyQualifiedName`
- value/reference, generic, and nullable flags
- nullable underlying-type and generic-argument summaries
- declared `Fields`, `Properties`, and ordinary `Methods`
- exact-name `GetField`, `GetProperty`, and `GetMethod` lookups

Public fields and properties receive generated getter delegates. Writable public fields and ordinary public setters also receive setter delegates. Non-public members remain metadata-only, and `init`-only properties are readable but are not exposed as writable.

```csharp
PropertyInfoGen age = type.GetProperty("Age").Value;
age.SetValue(person, 38);

FieldInfoGen? field = type.GetField("PublicField");
object? value = field?.GetValue(person);
```

Method metadata includes the name, return type, static flag, and parameter types. It does not invoke methods. When methods are overloaded, `GetMethod(name)` returns the first declared match; inspect `Methods` when the signature matters.

## Metadata scope and limitations

- Metadata is generated only for types the generator can resolve from C# `GetTypeGen()` calls, plus a small set of built-in primitive types used by the generated support code.
- Member lookup is case-sensitive and covers members declared directly on the type. It is not a replacement for every `System.Reflection` binding or inheritance option.
- Property and field accessors box values through `object`; use direct access in performance-critical paths.
- Generated accessors enforce normal C# accessibility and type casts. Passing an object or assigned value of the wrong type throws the usual cast exception.
- The metadata API does not create objects, inspect attributes, or invoke methods. Use `InvokeMethodGen` for named public instance invocation.

## Benchmarks

Run the BenchmarkDotNet project in Release mode. The named access benchmarks include lookup on each reflection call. The Read category measures cached accessors, including a typed delegate created from reflection. The Fallback category uses a runtime name with no generated case.

```bash
dotnet run -c Release --project test/Soenneker.Gen.Reflection.Benchmarks -- --filter "*"
```

## Inspect generated files

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>$(BaseIntermediateOutputPath)Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
```

To inventory reflection API references in a restored consumer project, run
`dotnet run --project test/Soenneker.Gen.Reflection.UsageAudit -- --sites path/to/Consumer.csproj`.
The audit resolves C# method and property references with Roslyn and reports the target framework,
source locations, signatures, and counts. It includes identity operations such as `Type.TypeHandle`.
The counts describe usage frequency in source. Each site still needs a behavior check to establish replacement coverage.


## Measuring reflection usage in a consumer

After restoring the consumer, run the coverage tool against its project and selected target framework.

```bash
dotnet run -c Release --project test/Soenneker.Gen.Reflection.UsageAudit -- --coverage path/to/Consumer.csproj TargetFramework=net11.0 Configuration=Release
```

The report counts source invocation and property sites bound to CLR reflection APIs and uses Roslyn to identify which invocations bind to this library's interceptors. It lists explicit generated API use separately. Counts are per source location. They exclude method-group conversions, implicit operations, source-generator output, and calls inside dependencies. An intercepted site can still reach a runtime fallback. Pass additional MSBuild property assignments to compare configurations.
