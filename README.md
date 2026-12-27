# __JsonSubTypes__
__JsonSubTypes__ is a discriminated Json sub-type Converter implementation for .NET

[![CI](https://github.com/manuc66/JsonSubTypes/actions/workflows/build.yml/badge.svg)](https://github.com/manuc66/JsonSubTypes/actions/workflows/build.yml)
[![CodeQL](https://github.com/manuc66/JsonSubTypes/actions/workflows/github-code-scanning/codeql/badge.svg)](https://github.com/manuc66/JsonSubTypes/security/code-scanning)
[![Code Coverage](https://codecov.io/gh/manuc66/JsonSubTypes/branch/master/graph/badge.svg)](https://codecov.io/gh/manuc66/JsonSubTypes)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=manuc66_JsonSubTypes&metric=alert_status)](https://sonarcloud.io/dashboard?id=manuc66_JsonSubTypes)
[![NuGet](https://img.shields.io/nuget/v/JsonSubTypes.svg)](https://www.nuget.org/packages/JsonSubTypes/)
[![NuGet](https://img.shields.io/nuget/dt/JsonSubTypes.svg)](https://www.nuget.org/packages/JsonSubTypes)
[![CodeFactor](https://www.codefactor.io/repository/github/manuc66/JsonSubTypes/badge)](https://www.codefactor.io/repository/github/manuc66/JsonSubTypes)
[![FOSSA Status](https://app.fossa.io/api/projects/git%2Bgithub.com%2Fmanuc66%2FJsonSubTypes.svg?type=shield)](https://app.fossa.io/projects/git%2Bgithub.com%2Fmanuc66%2FJsonSubTypes?ref=badge_shield)

## Which package? State and choices

`JsonSubTypes` exists in two packages that share the same API and registration model (attributes and `JsonSubtypesConverterBuilder`):

- **`JsonSubTypes`** — for `Newtonsoft.Json`, the original and stable package.
- **`JsonSubTypes.Text.Json`** (`.NET 8+`) — for `System.Text.Json`, stable as of `1.0.0`.
- **`JsonSubTypes.Text.Json.Aot`** (`.NET 8+`) — Roslyn source generator companion to `JsonSubTypes.Text.Json` for Native AOT / trimming and compile-time-known hierarchies, referenced as an analyzer alongside `JsonSubTypes.Text.Json`.

The examples below use the Newtonsoft.Json package; the API is the same for `System.Text.Json`, so read them either way. If you are targeting `System.Text.Json`, then after these examples jump to the [System.Text.Json variant](#systemtextjson-variant) section, which explains the engines available there (`Build()` converter, `BuildResolver()`, AOT generator) and their differences and limitations. For the generator's setup, see [Native AOT](#native-aot).

> **Security:** when no explicit subtype mapping is declared, subtypes are not resolved by arbitrary type name: the Newtonsoft.Json converter requires an explicit opt-in (`NameBasedResolutionMode.Unsafe`), and the `System.Text.Json` converter only resolves types self-declared with `[KnownSubTypeOf]` or through an application-supplied resolver. See the [security section](#security).

## DeserializeObject with custom type property name

```csharp
[JsonConverter(typeof(JsonSubtypes), "Kind")]
public interface IAnimal
{
    string Kind { get; }
}

public class Dog : IAnimal
{
    public string Kind { get; } = "Dog";
    public string Breed { get; set; }
}

public class Cat : IAnimal {
    public string Kind { get; } = "Cat";
    public bool Declawed { get; set;}
}
```

The second parameter of the `JsonConverter` attribute is the JSON property name that will be use to retreive the type information from JSON.

```csharp
var animal = JsonConvert.DeserializeObject<IAnimal>("{\"Kind\":\"Dog\",\"Breed\":\"Jack Russell Terrier\"}");
Assert.AreEqual("Jack Russell Terrier", (animal as Dog)?.Breed);
```

N.B.: This only works for types in the same assembly as the base type/interface and either in the same namespace or with a fully qualified type name.

## DeserializeObject with custom type mapping

```csharp
[JsonConverter(typeof(JsonSubtypes), "Sound")]
[JsonSubtypes.KnownSubType(typeof(Dog), "Bark")]
[JsonSubtypes.KnownSubType(typeof(Cat), "Meow")]
public class Animal
{
    public virtual string Sound { get; }
    public string Color { get; set; }
}

public class Dog : Animal
{
    public override string Sound { get; } = "Bark";
    public string Breed { get; set; }
}

public class Cat : Animal
{
    public override string Sound { get; } = "Meow";
    public bool Declawed { get; set; }
}
```

```csharp
var animal = JsonConvert.DeserializeObject<IAnimal>("{\"Sound\":\"Bark\",\"Breed\":\"Jack Russell Terrier\"}");
Assert.AreEqual("Jack Russell Terrier", (animal as Dog)?.Breed);
```

N.B.: Also works with other kind of value than string, i.e.: enums, int, ...

## SerializeObject and DeserializeObject with custom type property only present in JSON

This mode of operation only works when JsonSubTypes is explicitely registered in JSON.NET's serializer settings, and not through the ``[JsonConverter]`` attribute. 

```csharp
public abstract class Animal
{
    public int Age { get; set; }
}

public class Dog : Animal
{
    public bool CanBark { get; set; } = true;
}

public class Cat : Animal
{
    public int Lives { get; set; } = 7;
}

public enum AnimalType
{
    Dog = 1,
    Cat = 2
}
```

### Registration:

```csharp
var settings = new JsonSerializerSettings();
settings.Converters.Add(JsonSubtypesConverterBuilder
    .Of(typeof(Animal), "Type") // type property is only defined here
    .RegisterSubtype(typeof(Cat), AnimalType.Cat)
    .RegisterSubtype(typeof(Dog), AnimalType.Dog)
    .SerializeDiscriminatorProperty() // ask to serialize the type property
    .Build());
```

or using syntax with generics:

```csharp
var settings = new JsonSerializerSettings();
settings.Converters.Add(JsonSubtypesConverterBuilder
    .Of<Animal>("Type") // type property is only defined here
    .RegisterSubtype<Cat>(AnimalType.Cat)
    .RegisterSubtype<Dog>(AnimalType.Dog)
    .SerializeDiscriminatorProperty() // ask to serialize the type property
    .Build());
```

### De-/Serialization:
```csharp
var cat = new Cat { Age = 11, Lives = 6 }

var json = JsonConvert.SerializeObject(cat, settings);

Assert.Equal("{\"Lives\":6,\"Age\":11,\"Type\":2}", json);

var result = JsonConvert.DeserializeObject<Animal>(json, settings);

Assert.Equal(typeof(Cat), result.GetType());
Assert.Equal(11, result.Age);
Assert.Equal(6, (result as Cat)?.Lives);
```

## DeserializeObject mapping by property presence

```csharp
[JsonConverter(typeof(JsonSubtypes))]
[JsonSubtypes.KnownSubTypeWithProperty(typeof(Employee), "JobTitle")]
[JsonSubtypes.KnownSubTypeWithProperty(typeof(Artist), "Skill")]
public class Person
{
    public string FirstName { get; set; }
    public string LastName { get; set; }
}

public class Employee : Person
{
    public string Department { get; set; }
    public string JobTitle { get; set; }
}

public class Artist : Person
{
    public string Skill { get; set; }
}
```

or using syntax with generics:


```csharp
string json = "[{\"Department\":\"Department1\",\"JobTitle\":\"JobTitle1\",\"FirstName\":\"FirstName1\",\"LastName\":\"LastName1\"}," +
                "{\"Department\":\"Department1\",\"JobTitle\":\"JobTitle1\",\"FirstName\":\"FirstName1\",\"LastName\":\"LastName1\"}," +
                "{\"Skill\":\"Painter\",\"FirstName\":\"FirstName1\",\"LastName\":\"LastName1\"}]";


var persons = JsonConvert.DeserializeObject<IReadOnlyCollection<Person>>(json);
Assert.AreEqual("Painter", (persons.Last() as Artist)?.Skill);
```


### Registration:
```cs
settings.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
    .Of(typeof(Person))
    .RegisterSubtypeWithProperty(typeof(Employee), "JobTitle")
    .RegisterSubtypeWithProperty(typeof(Artist), "Skill")
    .Build());
```

or

```cs
settings.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
    .Of<Person>()
    .RegisterSubtypeWithProperty<Employee>("JobTitle")
    .RegisterSubtypeWithProperty<Artist>("Skill")
    .Build());
```


## A default class other than the base type can be defined

```cs
[JsonConverter(typeof(JsonSubtypes))]
[JsonSubtypes.KnownSubType(typeof(ConstantExpression), "Constant")]
[JsonSubtypes.FallBackSubType(typeof(UnknownExpression))]
public interface IExpression
{
    string Type { get; }
}
```

Or with code configuration:
```cs
settings.Converters.Add(JsonSubtypesConverterBuilder
    .Of(typeof(IExpression), "Type")
    .SetFallbackSubtype(typeof(UnknownExpression))
    .RegisterSubtype(typeof(ConstantExpression), "Constant")
    .Build());
```
```cs
settings.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
    .Of(typeof(IExpression))
    .SetFallbackSubtype(typeof(UnknownExpression))
    .RegisterSubtype(typeof(ConstantExpression), "Value")
    .Build());
```

## Detecting unregistered subtypes

When deserializing a polymorphic tree, `OnUnresolvedSubtype` lets you collect every JSON
object whose subtype could not be resolved (unknown or missing discriminator value, or no
matching property in property-presence mode), instead of relying on a "trap" fallback type.

```cs
var notifications = new List<UnresolvedSubtypeInfo>();
settings.Converters.Add(JsonSubtypesConverterBuilder
    .Of(typeof(IStep), "Type")
    .SetFallbackSubtype(typeof(UnknownStepsTrap))
    .RegisterSubtype(typeof(RegisteredStep), "RegisteredStep")
    .OnUnresolvedSubtype(notifications.Add)
    .Build());
```

The callback is invoked once per unresolved element, on the thread performing the
deserialization. `UnresolvedSubtypeInfo` carries the parent type, the discriminator property
name, the discriminator value read from the JSON, a `HasDiscriminator` flag (to distinguish a
missing discriminator from an unknown value), and the fallback subtype that will be used
(`null` when none is configured). Scalar discriminator values are exposed as `string`, `long`,
`double` or `bool` (or `null`); objects/arrays are exposed as compact JSON text. If you share a
converter across threads, the callback is invoked from multiple threads and must be thread-safe.
The callback is inherited by nested resolvers during multi-level resolution (a nested converter
with its own callback keeps its own). The same API is available on
`JsonSubtypesWithPropertyConverterBuilder` and, for `System.Text.Json`, on
`JsonSubtypesConverterBuilder`/`JsonSubtypesWithPropertyConverterBuilder` in the
`JsonSubTypes.Text.Json` namespace; on `System.Text.Json`, `OnUnresolvedSubtype` requires
`Build()` and is rejected by `BuildResolver()`/`BuildResolvers()`.

## System.Text.Json variant

> **Status: stable (`1.0.0`; `JsonSubTypes.Text.Json.Aot` `1.0.1`).** The package is covered by unit tests, FsCheck property-based tests and Stryker.NET mutation testing (324 converter tests, 79 generator tests and 86 generated-converter tests; mutation testing is gated at a 90% break threshold).

A variant of the library for `System.Text.Json` (.NET 8+) is available in the `JsonSubTypes.Text.Json` namespace and package. It supports the same attribute-driven and builder-driven API, adapted to `System.Text.Json` idioms.

If you are migrating an existing Newtonsoft.Json code base, or deciding between the engines, see [MIGRATION.md](MIGRATION.md).

### Attribute based discriminator

```csharp
using JsonSubTypes.Text.Json;

[JsonSubTypeConverter(nameof(Animal.Sound))]
[KnownSubType(typeof(Dog), "Bark")]
[KnownSubType(typeof(Cat), "Meow")]
public class Animal
{
    public virtual string Sound { get; }
    public string Color { get; set; }
}

public class Dog : Animal
{
    public override string Sound { get; } = "Bark";
    public string Breed { get; set; }
}

public class Cat : Animal
{
    public override string Sound { get; } = "Meow";
    public bool Declawed { get; set; }
}
```

The converter is `JsonSubtypes<T>`, closed over the annotated type — so the attribute does not repeat the base type. The explicit `[JsonSubTypeConverter(typeof(JsonSubtypes<Animal>), "Sound")]` form is equivalent and still supported (needed only when the converter is not `JsonSubtypes<T>`).

N.B. The discriminator is usually a property of the class (use `nameof(...)` so it stays in sync); if it is not, the converter writes it as an injected field instead — a string literal such as `[JsonSubTypeConverter("type")]`.

```csharp
var animal = JsonSerializer.Deserialize<Animal>("{\"Sound\":\"Bark\",\"Breed\":\"Jack Russell Terrier\"}");
Assert.AreEqual("Jack Russell Terrier", (animal as Dog)?.Breed);
```

Like the native `[JsonDerivedType]` polymorphism, the attribute-based converter handles **both directions**: serializing through the base type writes the discriminator, and deserialization reads it back, so round-trips work out of the box:

```csharp
var json = JsonSerializer.Serialize<Animal>(new Dog { Breed = "Jack Russell Terrier" });
// {"Sound":"Bark","Breed":"Jack Russell Terrier"}
var back = JsonSerializer.Deserialize<Animal>(json);
Assert.IsInstanceOf<Dog>(back);
```

When the runtime type is not declared in the `[KnownSubType]` mappings (e.g. a multi-level hierarchy where the leaf is registered on an intermediate base), serialization falls back to the plain runtime-type contract without a discriminator.

### Builder based dynamic registration

```csharp
var options = new JsonSerializerOptions();
options.Converters.Add(JsonSubtypesConverterBuilder
    .Of(typeof(Animal), "type")
    .RegisterSubtype(typeof(Cat), AnimalType.Cat)
    .RegisterSubtype(typeof(Dog), AnimalType.Dog)
    .Build());

var result = JsonSerializer.Deserialize<Animal>("{\"catLives\":6,\"type\":2,\"age\":11}", options);
Assert.AreEqual(typeof(Cat), result.GetType());
```

### Plugins: subtypes registered at runtime

For hierarchies whose subtypes live in another assembly loaded at runtime (plugins, config-driven types), the subtype declares itself and the host registers the assembly:

```csharp
// In the plugin assembly:
[KnownSubTypeOf(typeof(Animal), "dog")]
public class PluginDog : Animal { }

// In the host, after loading the plugin assembly:
var options = new JsonSerializerOptions();
options.Converters.Add(JsonSubtypesConverterBuilder
    .Of<Animal>("type")
    .RegisterSubtypeAssembly(pluginAssembly)
    .Build());

var dog = JsonSerializer.Deserialize<Animal>("{\"type\":\"dog\",\"CanBark\":true}", options);
// dog is a PluginDog
```

- `[KnownSubTypeOf(typeof(Base), "value")]` on the subtype declares it; with a value it is mapped to that discriminator, without one it is resolved by type name in the registered assembly. `[KnownSubTypeWithPropertyOf]` is the property-presence equivalent.
- `RegisterSubtypeAssembly(assembly)` scans the assembly for those declarations, so the base type does not need to reference the plugin. It mirrors `[KnownSubTypeOtherAssembly]` but accepts an assembly loaded at runtime, whose name is not known at compile time.
- `RegisterDynamicSubtype(object discriminator, Type type)` on a builder-built converter registers one subtype directly, without scanning: call it during setup, before the converter is used, as it mutates the mapping.

The security note about name-based resolution applies here too: only types assignable from the base are instantiated, but a plugin assembly declares its own subtypes, so only register assemblies you trust.

### Native resolver via `BuildResolver()`

`JsonSubtypesConverterBuilder` also exposes the native `System.Text.Json` polymorphic contract model (`JsonPolymorphismOptions`) as an alternative to `Build()`. Assign the result to `JsonSerializerOptions.TypeInfoResolver` instead of `Converters`:

```csharp
var options = new JsonSerializerOptions
{
    TypeInfoResolver = JsonSubtypesConverterBuilder
        .Of(typeof(Animal), "type")
        .RegisterSubtype(typeof(Cat), AnimalType.Cat)
        .RegisterSubtype(typeof(Dog), AnimalType.Dog)
        .SerializeDiscriminatorProperty()
        .BuildResolver()
};
```

The resolver delegates all serialization work to `System.Text.Json`, so it only supports a subset of the converter configuration and throws at build time otherwise: `string` or `int` discriminator values, a single level of hierarchy per base type, and the discriminator always written first. The following native behaviors are exposed as opt-in builder methods:

- `FallbackToNearestAncestor()`: an unregistered derived type is serialized as its nearest registered ancestor instead of throwing.
- `IgnoreUnrecognizedTypeDiscriminators()`: an unknown type discriminator falls back to the base type instead of throwing. `SetFallbackSubtype(baseType)` enables the same behavior.
- When no subtype is registered explicitly, `[KnownSubType]` and `[FallbackSubType]` attributes on the base type are honored.

For several base type hierarchies, combine builders with `JsonSubtypesConverterBuilder.BuildResolvers(...)`. Combining resolvers through `JsonSerializerOptions.TypeInfoResolverChain` does not work, because each resolver answers for every type and only the first one would be applied.

### Serializing the discriminator

The attribute-based converter writes the discriminator by default. For the builder, writing the discriminator is opt-in, like the Newtonsoft version:

```csharp
options.Converters.Add(JsonSubtypesConverterBuilder
    .Of(typeof(Animal), "type")
    .SerializeDiscriminatorProperty()                 // discriminator first (default)
    // or .SerializeDiscriminatorProperty(false)      // discriminator last
    .RegisterSubtype(typeof(Cat), AnimalType.Cat)
    .RegisterSubtype(typeof(Dog), AnimalType.Dog)
    .Build());

var json = JsonSerializer.Serialize<Animal>(new Cat { Age = 11, Lives = 6 }, options);
// {"type":2,"catLives":6,"age":11}
```

As with the native `[JsonDerivedType]` polymorphism, serialization must go through the **base type** (or a base-typed property/collection) for the converter and the discriminator to apply. Serializing a value with a concrete subtype as its static type bypasses the converter, and serializing an unregistered type throws when `SerializeDiscriminatorProperty()` is used.

### Mapping by property presence

```csharp
[JsonSubTypeConverter(typeof(JsonSubtypes<Person>))]
[KnownSubTypeWithProperty(typeof(Employee), "JobTitle")]
[KnownSubTypeWithProperty(typeof(Artist), "Skill")]
public class Person { }
```

### Fallback subtype

```csharp
[JsonSubTypeConverter(typeof(JsonSubtypes<IExpression>), "Type")]
[KnownSubType(typeof(ConstantExpression), "Constant")]
[FallbackSubType(typeof(UnknownExpression))]
public interface IExpression { }
```

### Differences with the Newtonsoft.Json version

- The attribute-based converter writes the discriminator by default (like the native `[JsonDerivedType]` polymorphism), whereas the Newtonsoft version never writes it from attributes (`CanWrite = false`). With the builder, writing is opt-in via `SerializeDiscriminatorProperty()`.
- With `System.Text.Json`, the converter is only applied when the static type is the polymorphic base type (or a base-typed property/collection), matching the native `[JsonDerivedType]` behavior. The Newtonsoft version also applies converters when serializing a value whose static type is a concrete subtype.
- A property declared with a base class or interface type is serialized using the **declared type's contract**: subtype members are omitted unless a converter that claims the declared type is applied (attribute on the type, or builder registered in `JsonSerializerOptions`). The Newtonsoft version serialized the runtime type by default.
- Property order differs: `System.Text.Json` emits properties most-derived-first, while the Newtonsoft version honored `[JsonProperty(Order = N)]`. There is no `Order` support in `System.Text.Json`.
- Deeply nested graphs need `MaxDepth` about one level higher than with the Newtonsoft/plain serialization when using the **generator**: its write path round-trips the payload through a `JsonDocument` to inject the discriminator, which consumes one depth level. (A 64-level chain requires `MaxDepth = 66` instead of 65.) The converter's write path is streamed (`Utf8JsonReader`) and does not need the extra level.
- Name-based type resolution is not arbitrary. Without an explicit mapping, the converter resolves either through an application-supplied resolver (`ResolveSubtypeBy(...)` on the builder / `ResolverType` on the attribute) or, when no resolver is configured, only types explicitly self-declared with `[KnownSubTypeOf(typeof(Base))]` and found by type name in the base type's assembly or an assembly named by `[KnownSubTypeOtherAssembly("AssemblyName")]` / registered with `RegisterSubtypeAssembly(assembly)`. A subtype declaring its own discriminator value with `[KnownSubTypeOf(typeof(Base), "value")]` is an explicit mapping and works with `RegisterSubtypeAssembly` alone. The Newtonsoft version has neither mechanism.
- `JsonNamingPolicy` and `PropertyNameCaseInsensitive` are respected when matching the discriminator property, and `JsonStringEnumConverter` is respected when mapping discriminator values. Note that `JsonStringEnumConverter` (.NET 8) does **not** honor `[EnumMember(Value = ...)]` — use enum names or `[JsonStringEnumMemberName]` (.NET 9+).
- The discriminator is read from anywhere in the object. Native `[JsonDerivedType]` polymorphism requires its `$type` property first, unless you opt into `JsonSerializerOptions.AllowOutOfOrderMetadataProperties`.
- Dotted or nested discriminator property paths (e.g. `"nested.property"`) are supported.
- **Fallback paths**: serializing the base type itself (rather than a subtype) and deserializing an unknown discriminator back to the base use a reflection-based writer/reader, because the base type's contract is owned by the converter (`System.Text.Json` exposes no property metadata for converter-owned types). `[JsonPropertyName]`, `[JsonIgnore]` (including `JsonIgnoreCondition`), the naming policy and `DefaultIgnoreCondition` are honored; per-property `[JsonConverter]`, `[JsonInclude]` fields, `required` members and parameterized constructors are not supported on these two paths.
- **Performance**: the generator writes an object with a discriminator by serializing it once and re-parsing the JSON (`JsonDocument`) to inject the discriminator property, so payloads spend roughly 2-3x their size in temporary memory on the write path. This is the cost of the generator's architecture and of the `MaxDepth + 1` note above. The converter's write path is streamed instead.
- **Security**: see the [security section](#security) at the bottom of this section. It applies to both packages, which differ in how name-based resolution is restricted.
- The property-presence builder (`JsonSubtypesWithPropertyConverterBuilder`) registers subtypes by property name, so two subtypes cannot share the same property name through the builder (use `[KnownSubTypeWithProperty]` attributes for that case).

### Security

Name-based subtype resolution is **not** arbitrary type-name activation:

- **System.Text.Json (`JsonSubTypes.Text.Json` 1.0)**: when no explicit subtype mapping is declared, an optional application resolver receives a `SubtypeResolutionContext` (parent type, discriminator property name, presence flag, normalized value, raw `JsonElement`, configured fallback subtype, serializer options) and returns a concrete assignable subtype, or `null` to leave the value unresolved (the configured fallback then applies). The resolver is also invoked when the discriminator property is missing (`HasDiscriminator = false`). Configure it with `JsonSubtypesConverterBuilder.ResolveSubtypeBy(...)` (only `Build()`, not `BuildResolver()`) or `JsonSubTypeConverterAttribute.ResolverType` (a type implementing `ISubtypeResolver` with a public parameterless constructor; requires a discriminator property name). Without a resolver, only types explicitly decorated with `[KnownSubTypeOf(typeof(Base))]` are matched by type name in the base type's assembly or an assembly named by `[KnownSubTypeOtherAssembly]` / registered with `RegisterSubtypeAssembly`. Arbitrary assignable types are never resolved by name. Declaring any explicit mapping switches the converter to that mapping, even when no entry matches; the resolver/name path is never used then.
- **Newtonsoft.Json**: name-based resolution remains opt-in via `NameBasedResolutionMode.Unsafe` as the third `JsonConverter` argument (`[JsonConverter(typeof(JsonSubtypes), "Kind", NameBasedResolutionMode.Unsafe)]`) or `AllowUnsafeNameBasedResolution()` on the builder; `Unsafe` emits a build warning. It turns the discriminator string into a type name in the base type's assembly and can instantiate any assignable type there.

For the STJ resolver, the discriminator value and element come from the JSON payload: implementations must only return types from an application-controlled policy (allowlist, registry, …), never `Type.GetType(discriminator)` directly. The resolver result is validated (assignable, concrete, not an open generic). Do **not** expose a name-based hierarchy to untrusted JSON without validating the payload upstream; prefer explicit `[KnownSubType]` or builder mappings whenever the discriminator can come from outside your own code.

### Which engine should I use?

`JsonSubTypes.Text.Json` ships three engines that share the same configuration layer (the attributes and `JsonSubtypesConverterBuilder`), and a parity test battery keeps them aligned:

| Feature / Capability | Native STJ (`[JsonDerivedType]`) | Resolver (`BuildResolver()`) | Converter (`Build()`) | Generator (`JsonSubTypes.Text.Json.Aot`) |
| :--- | :---: | :---: | :---: | :---: |
| Type discriminator mapping (string/int) | ✅ | ✅ | ✅ | ✅ |
| Enum / `null` discriminator values | ❌ | ❌ | ✅ | ✅ |
| Custom discriminator property name | ✅ | ✅ | ✅ | ✅ |
| Property presence matching (`KnownSubTypeWithProperty`) | ❌ | ❌ | ✅ | ✅ |
| Fallback subtype (`FallbackSubType`) | ❌ | base only | ✅ | ✅ |
| Discriminator written last | ❌ | ❌ | ✅ | ✅ |
| Naming policy / case-insensitive on the discriminator name | ❌ | ⚠️ | ✅ | ✅ |
| Dotted / nested discriminator path (`"nested.type"`) | ❌ | ❌ | ✅ | ✅ |
| Nested (multi-level) hierarchies | ⚠️ | ❌ | ✅ | ✅ |
| Dynamic subtype registration at runtime | ❌ | ❌ | ✅ | ✅ (runtime map) |
| Custom type-name resolution hook | ❌ | ❌ | ✅ (built-in) | ✅ (hook) |
| Cross-assembly / plugin types outside the compilation | ❌ | ❌ | ✅ | ⚠️ (must be in the source-gen context) |
| Native AOT / Trimming support | ✅ | ❌ | ❌ | ✅ |

**The three engines in one line:**

1. **Converter (`Build()`)** — the full-featured runtime engine and the right default for non-AOT applications.
2. **Resolver (`BuildResolver()`)** — the thin native bridge: simplest and fastest, but limited to the subset the native contract model can express.
3. **Generator (`JsonSubTypes.Text.Json.Aot`)** — a Roslyn source generator emitting compiled converters: the Native AOT answer, with routing compiled instead of reflected. Note: this still runs in `System.Text.Json`'s metadata mode, not its fast-path mode — `System.Text.Json` only fast-paths types it has no custom converter for.

**The decisive difference is not speed, it is when the hierarchy is known:**

| | Converter (`Build()`) | Generator (`JsonSubTypes.Text.Json.Aot`) |
| :--- | :--- | :--- |
| Subtypes known at **compile time** (attributes on your own types) | ✅ | ✅ |
| Subtypes known only at **runtime** (plugins, loaded assemblies, config) | ✅ | ✅ (via `RegisterDynamicSubtype` / resolver hooks) |
| Subtypes in **third-party assemblies** you cannot annotate | ✅ (builder, no attribute needed) | ❌ (generator only sees the source-gen context) |

The generator reads its registrations from `[JsonSubTypesAotConverter]`/`[KnownSubType]`-style **attributes at compile time** (`JsonSubTypesGenerator.cs`). It can only route types visible to the compilation it runs in. The converter's `Build()` accepts a **runtime** registration through the builder, so it is the only engine that can handle hierarchies whose subtypes are discovered at runtime — plugins, assemblies loaded dynamically, or types you do not own. The generator is the better fit when the hierarchy is fixed and known at build time, and the only engine compatible with trimming/Native AOT.

### Converter known scope & fallback path

To preserve full compatibility with advanced features while delegating object serialization to `System.Text.Json`, the converter isolates base-type serialization to a narrow path (when serializing the base type directly or reading an unregistered fallback type):

- **Subtypes (most cases)**: Full delegation to `System.Text.Json`. STJ attributes (`[JsonIgnore]`, `[JsonInclude]`, property `[JsonConverter]`, `[JsonConstructor]`, `record` types, naming policies) are fully supported natively.
- **Base-as-leaf & Fallback path**: lightweight direct property mapping honoring `[JsonIgnore]`, `[JsonPropertyName]`, the naming policy and `PropertyNameCaseInsensitive`. Per-property `[JsonConverter]`, `[JsonInclude]` fields, `required` members and parameterized constructors are not re-implemented on this path.
- **Parameterless constructor required** for the base fallback type. Subtypes resolved via the discriminator support all STJ constructor features (primary constructors, `record` types).

### Performance (measured)

Benchmarked with BenchmarkDotNet (`JsonSubTypes.Benchmarks`, .NET 10); the methodology, machine and full result tables are in [PERFORMANCE.md](PERFORMANCE.md). In short:

- **Resolver (`BuildResolver()`)** is the fastest: it delegates to `System.Text.Json` native polymorphism, with no `JsonDocument` round-trip and no reflection per call.
- **Generator (`JsonSubTypes.Text.Json.Aot`)** beats the runtime converter on deserialization and allocates far less (compiled routing instead of per-call converter scans). Its Native AOT steady state is comparable to (slightly slower than) JIT; its real advantage is trimming compatibility and startup time.
- **Converter (`Build()`)** is the slowest of the three: it adds runtime type resolution (converter scans, mapping lookups) to a streamed write path. It is the only engine for hierarchies whose subtypes are only known at runtime.
- **Newtonsoft.Json (`JsonSubTypes`)** is slower and allocates several times more than the STJ converter on the same scenarios.

Reproduce the measurements yourself with `dotnet run -c Release --project JsonSubTypes.Benchmarks -- --filter "*"` (a native compiler is needed for the Native AOT job; see [PERFORMANCE.md](PERFORMANCE.md)).

### Decision matrix
| Use case | Recommended |
|---|---|
| Native AOT / trimming, hierarchy known at compile time | `JsonSubTypes.Text.Json.Aot` generator |
| Non-AOT, full feature set with minimal setup | Converter (`Build()`) |
| Non-AOT, string/int discriminators only, fastest and simplest | Resolver (`BuildResolver()`) |
| Discriminator by property presence (no discriminator field in the JSON) | Converter or Generator |
| Open hierarchies / subtypes registered at runtime | Converter, or Generator (`RegisterDynamicSubtype`) |
| Non string/int discriminator values (enums, `null`) | Converter or Generator |
| Nested or dotted discriminator paths (e.g. `"nested.property"`) | Converter or Generator |
| Resolution by application policy / cross-assembly plugins | Converter (`ResolveSubtypeBy` / `RegisterSubtypeAssembly`), or Generator (`CustomTypeNameResolver` hook) |
| Migrating an existing JsonSubTypes/Newtonsoft code base | Converter (same API) |

### Native AOT

The resolver and the converter rely on reflection and are therefore **not compatible with trimming or Native AOT**. The polymorphic metadata that the resolver configures must be declared at compile time for AOT: `System.Text.Json` freezes it at build time, and a source-generated `JsonTypeInfo` is read-only at runtime. Assigning `PolymorphismOptions` to a source-generated `JsonTypeInfo` throws `InvalidOperationException` on both .NET 8 and .NET 10.

For Native AOT, the `JsonSubTypes.Text.Json.Aot` generator compiles the routing into the converter (verified to run as a native binary with `dotnet publish -r linux-x64 -p:PublishAot=true`). The generator is referenced as an analyzer and reads its attributes (`[JsonSubTypesAotConverter]`, `[KnownSubType]`, …) from the `JsonSubTypes.Text.Json` package, so reference **both** `JsonSubTypes.Text.Json.Aot` and `JsonSubTypes.Text.Json`:

```bash
dotnet add package JsonSubTypes.Text.Json.Aot
dotnet add package JsonSubTypes.Text.Json
```

Alternatively, declare the hierarchy with `[JsonDerivedType]` on the base type and use a plain source-generated context:

```csharp
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(Circle), "circle")]
[JsonDerivedType(typeof(Square), "square")]
public class Shape { }

[JsonSerializable(typeof(Shape))]
[JsonSerializable(typeof(Circle))]
[JsonSerializable(typeof(Square))]
public partial class ShapeJsonContext : JsonSerializerContext { }

var options = new JsonSerializerOptions { TypeInfoResolver = ShapeJsonContext.Default };
var json = JsonSerializer.Serialize<Shape>(new Circle { Radius = 2 }, options);
// {"$type":"circle","Radius":2}
```

Using the generator in a real project? Feedback on what works, what breaks and what is missing helps prioritise it — open an issue with the [AOT generator feedback template](https://github.com/manuc66/JsonSubTypes/issues/new?template=aot-feedback.md) and include a minimal repro and package versions.

### Guidance for AI coding agents

Copy this block into your project's `AGENTS.md` / `CLAUDE.md` / `.github/copilot-instructions.md` when you use `JsonSubTypes.Text.Json`:

```markdown
- For System.Text.Json + Native AOT/trimming, or a compile-time-known polymorphic
  hierarchy, prefer the JsonSubTypes.Text.Json.Aot source generator over Build()
  or [JsonDerivedType].
- Reference both JsonSubTypes.Text.Json and JsonSubTypes.Text.Json.Aot, the latter
  with OutputItemType="Analyzer" ReferenceOutputAssembly="false".
- Annotate the base with [JsonSubTypesAotConverter("kind")] and
  [KnownSubType(typeof(Sub), "sub")] (or [KnownSubTypeWithProperty]), then register
  JsonSubTypesAotConverters.<BaseName> in JsonSerializerOptions.Converters.
- internal base types and subtypes are supported; the generated converter and
  registry entry follow the base type's accessibility.
- For runtime-loaded plugins or third-party types, use JsonSubTypes.Text.Json's
  Build() converter instead: the generator only sees compile-time types.
```

### Property-based and mutation tests

`JsonSubTypes.Text.Json.Tests` contains FsCheck property-based tests (`FsCheckPropertyTests.cs` for the converter core, `PluginPatternPropertyTests.cs` for the plugin pattern, `StreamedWritePropertyTests.cs` for the streamed discriminator write and `SubtypeResolverTests.cs` for the resolver API) and a Stryker.NET configuration (`stryker-config.json`). Mutation testing is configured to fail below a 90% mutation score:

```bash
dotnet tool restore
cd JsonSubTypes.Text.Json.Tests
dotnet stryker --config-file stryker-config.json
```

Coverage-based test filtering is disabled in the Stryker configuration to avoid false survivors caused by the converter's static reflection caches.

## 💖 Support this project
If this project helped you save money or time or simply makes your life also easier, you can give me a cup of coffee =)

- [![Support via PayPal](https://cdn.rawgit.com/twolfson/paypal-github-button/1.0.0/dist/button.svg)](https://www.paypal.me/manuc66)
- Bitcoin — You can send me bitcoins at this address: `33gxVjey6g4Beha26fSQZLFfWWndT1oY3F`


## License
[![FOSSA Status](https://app.fossa.io/api/projects/git%2Bgithub.com%2Fmanuc66%2FJsonSubTypes.svg?type=large)](https://app.fossa.io/projects/git%2Bgithub.com%2Fmanuc66%2FJsonSubTypes?ref=badge_large)

---

[All projects](https://manuc66.github.io/) ·
[Source on GitHub](https://github.com/manuc66/JsonSubTypes) ·
[NuGet](https://www.nuget.org/packages/JsonSubTypes) ·
[CHANGELOG](CHANGELOG.md) ·
MIT
