# Migration guide

How to move between the packages and engines. Each section shows the same scenario before and after, and lists what actually changes in behaviour — not what would be nice to change.

## Migrating to JsonSubTypes 3.0.0 / JsonSubTypes.Text.Json 1.0.0-rc.5

### Name-based subtype resolution is now opt-in

When no explicit subtype mapping is declared (`[KnownSubType]` / `[JsonSubTypes.KnownSubType]`, `RegisterSubtype`, property-presence attributes or `RegisterSubtypeWithProperty`), the converter no longer turns the JSON discriminator into a type name by default.

**If the hierarchy declares explicit mappings:** nothing changes.

**If your code relied on implicit name-based resolution:** deserialization now behaves as follows:

- abstract/interface base type with no fallback throws (`JsonSerializationException` on Newtonsoft.Json, `JsonException` on System.Text.Json);
- concrete base type with no fallback deserializes as the **base type** (no exception; subtype members are not populated);
- a configured fallback subtype is used instead of matching the discriminator by name.

Prefer replacing implicit resolution with explicit mappings. If name-based resolution is intentional and the discriminator is trusted or validated upstream, opt in explicitly (the Newtonsoft opt-in emits a `CS0618` obsolete warning):

```csharp
// Newtonsoft.Json attribute
[JsonConverter(typeof(JsonSubtypes), "Kind", NameBasedResolutionMode.Unsafe)]

// Newtonsoft.Json builder
JsonSubtypesConverterBuilder.Of<Animal>("Kind").AllowUnsafeNameBasedResolution().Build();

// System.Text.Json attribute
[JsonSubTypeConverter(typeof(JsonSubtypes<Animal>), "Kind", ResolverType = typeof(AnimalNameResolver))]

// System.Text.Json builder
JsonSubtypesConverterBuilder.Of<Animal>("Kind").ResolveSubtypeBy(new AnimalNameResolver()).Build();
```

`AnimalNameResolver` implements `ISubtypeResolver` (or is passed as a `SubtypeResolver` delegate) and only returns explicit, allowed types; the STJ package no longer offers a flag for arbitrary type-name resolution. Without a resolver, STJ only resolves types explicitly decorated with `[KnownSubTypeOf(typeof(Base))]` by name.

### Cross-assembly subtype resolution

The global `JsonSubTypesTypeResolution.AddAssembly(assembly)` / `RemoveAssembly` / `ClearAssemblies` registry is removed:

- declare `[KnownSubTypeOtherAssembly("AssemblyName")]` on the base type to search another assembly for explicitly self-declared `[KnownSubTypeOf(typeof(Base))]` types by name (the assembly must be loaded when a subtype is resolved), or call `RegisterSubtypeAssembly(assembly)` on the builder for an assembly loaded at runtime;
- name-based lookup only considers types carrying `[KnownSubTypeOf(typeof(Base))]` for that base type; arbitrary types in those assemblies are never resolved by name. An application resolver (`ResolveSubtypeBy` / `ResolverType`) can supply another policy;
- a plugin subtype that declares its own discriminator value (`[KnownSubTypeOf(typeof(Base), "value")]`) is an explicit mapping: scan its assembly with `RegisterSubtypeAssembly(assembly)` and no resolver is needed. The converter can also register a single type after `Build()` with `RegisterDynamicSubtype(discriminator, type)` (setup time only, before concurrent use).

### Detecting unresolved subtypes

`OnUnresolvedSubtype` is available on the builders of both packages (`.OnUnresolvedSubtype(info => ...)`) and reports each element whose subtype could not be resolved, with its parent type, discriminator name/value, presence flag and fallback. This is useful during migration to find discriminators that relied on implicit name resolution. On System.Text.Json it is supported by `Build()`; `BuildResolver()` / `BuildResolvers()` reject it with `NotSupportedException`. See the “Detecting unregistered subtypes” section of the README.

## Newtonsoft.Json → JsonSubTypes.Text.Json (converter)

The two packages share the same configuration model (attributes and `JsonSubtypesConverterBuilder`), so most code moves over line by line.

**Before (Newtonsoft.Json):**

```csharp
[JsonConverter(typeof(JsonSubtypes), "Kind")]
[JsonSubtypes.KnownSubType(typeof(Dog), "Dog")]
[JsonSubtypes.KnownSubType(typeof(Cat), "Cat")]
public class Animal
{
    public virtual string Kind { get; }
}

// registration / usage
JsonConvert.DeserializeObject<Animal>("{\"Kind\":\"Dog\",\"Breed\":\"Rex\"}");
```

**After (System.Text.Json):**

```csharp
[JsonSubTypeConverter("Kind")]
[KnownSubType(typeof(Dog), "Dog")]
[KnownSubType(typeof(Cat), "Cat")]
public class Animal
{
    public virtual string Kind { get; }
}

// registration / usage: options are required (STJ has no DefaultSettings)
var options = new JsonSerializerOptions();
options.Converters.Add(JsonSubtypesConverterBuilder.Of<Animal>("Kind").Build());

JsonSerializer.Deserialize<Animal>("{\"Kind\":\"Dog\",\"Breed\":\"Rex\"}", options);
```

Mechanical differences:

- `[JsonConverter(typeof(JsonSubtypes), "Kind")]` becomes `[JsonSubTypeConverter("Kind")]` — the converter is `JsonSubtypes<T>`, closed over the annotated type. The explicit `[JsonSubTypeConverter(typeof(JsonSubtypes<Animal>), "Kind")]` form is equivalent.
- `[JsonSubtypes.KnownSubType]` becomes `[KnownSubType]` (import `JsonSubTypes.Text.Json`).
- `[JsonSubtypes.FallBackSubType]` becomes `[FallbackSubType]` — the STJ spelling is `Fallback`, not `FallBack`, so the attribute must be renamed; the builder's `SetFallbackSubtype` keeps the name it has on both sides.
- `JsonConvert.SerializeObject`/`DeserializeObject` become `JsonSerializer.Serialize`/`Deserialize`, and you must pass a `JsonSerializerOptions` (there is no equivalent of `DefaultSettings`).
- The builder (`JsonSubtypesConverterBuilder.Of(...)`, `RegisterSubtype`, `SerializeDiscriminatorProperty`) is the same shape. `JsonSubtypesWithPropertyConverterBuilder` likewise.

Behaviour that actually differs — check your tests against these:

- **The attribute-based STJ converter writes the discriminator by default**; the Newtonsoft one never does from attributes (`CanWrite = false`). If you relied on attributes for read-only, the JSON shape changes.
- **The converter applies only when the static type is the base type.** A property declared with a base/interface type serializes with the declared type's contract; subtype members are omitted unless a converter claims the declared type. Newtonsoft serialized the runtime type by default.
- **Property order differs.** STJ emits most-derived-first; there is no `[JsonProperty(Order = N)]` support.
- **`MaxDepth` needs one more level with the generator**: its write path round-trips through a `JsonDocument`. The converter's write path is streamed and does not.
- **Fallback paths are narrower**: serializing the base type directly or an unknown discriminator uses a reflection-based path that honors `[JsonIgnore]`, `[JsonPropertyName]`, naming policy and `DefaultIgnoreCondition`, but not per-property `[JsonConverter]`, `[JsonInclude]` fields, `required` members or parameterized constructors.
- **Cross-assembly subtypes** resolved by name use `[KnownSubTypeOtherAssembly("AssemblyName")]` on the base type or `RegisterSubtypeAssembly(assembly)` on the builder; only types explicitly decorated with `[KnownSubTypeOf(typeof(Base))]` are matched. A subtype that declares its own discriminator value with `[KnownSubTypeOf(typeof(Base), "value")]` is an explicit mapping and needs only `RegisterSubtypeAssembly(assembly)`; Newtonsoft never supported cross-assembly subtypes.
- **Security**: STJ never resolves arbitrary types by name (resolver callback/type or explicit `[KnownSubTypeOf]` only); Newtonsoft keeps the opt-in `NameBasedResolutionMode.Unsafe`. See the [security section](./#security) in the README and the 3.0.0 migration notes above.

## Between the System.Text.Json engines

The three engines share the configuration layer (attributes + builder), but they do not support the same feature set. Moving between them is usually a change of *capability*, not just a change of call.

### Converter (`Build()`) → Resolver (`BuildResolver()`)

The resolver delegates to `System.Text.Json` native polymorphism. It is faster but refuses configuration it cannot express — at build time (`NotSupportedException`), not silently. Before moving, check that your scenario only uses:

- string or int discriminator values (no enum, no `null`, no other value types),
- a single level of hierarchy per base type (no nested multi-level chains),
- the discriminator always written first,
- a fallback only to the base type (`SetFallbackSubtype(baseType)` maps to ignore-unrecognized; anything else throws).

```csharp
// before
var options = new JsonSerializerOptions();
options.Converters.Add(JsonSubtypesConverterBuilder
    .Of<Animal>("Kind").RegisterSubtype<Dog>("Dog").Build());

// after
var options = new JsonSerializerOptions
{
    TypeInfoResolver = JsonSubtypesConverterBuilder
        .Of<Animal>("Kind").RegisterSubtype<Dog>("Dog").BuildResolver()
};
```

Property-presence matching, dotted discriminator paths, enum/`null` discriminators and multi-level hierarchies are not supported by the resolver — keep the converter for those.

### Converter (`Build()`) → Generator (`JsonSubTypes.Text.Json.Aot`)

The generator reads its registrations from attributes at compile time and can only route types visible to the compilation. Move to it when the hierarchy is fixed and known at build time (or you publish with Native AOT / trimming), and reference **both** packages:

```bash
dotnet add package JsonSubTypes.Text.Json.Aot
dotnet add package JsonSubTypes.Text.Json
```

```csharp
// before (builder)
var options = new JsonSerializerOptions();
options.Converters.Add(JsonSubtypesConverterBuilder
    .Of<Animal>("Kind").RegisterSubtype<Dog>("Dog").Build());

// after (attributes + generated converter)
[JsonSubTypesAotConverter("Kind")]
[KnownSubType(typeof(Dog), "Dog")]
public class Animal { }

var options = new JsonSerializerOptions
{
    TypeInfoResolver = MyContext.Default,
    Converters = { JsonSubTypesAotConverters.Animal }
};
[JsonSerializable(typeof(Animal))]
[JsonSerializable(typeof(Dog))]
public partial class MyContext : JsonSerializerContext { }
```

If you do not own the types (plugins, third-party assemblies) or the subtypes are only known at runtime, the generator cannot see them — keep the converter. Register the plugin's assembly at runtime with `RegisterSubtypeAssembly(assembly)` and declare the subtypes with `[KnownSubTypeOf(typeof(Base), "value")]` (see the README's plugin section), or register single subtypes directly with `RegisterDynamicSubtype("value", typeof(Sub))`.

### Resolver → Generator

Both are compile-time friendly, but the generator supports strictly more features (enums, `null`, property presence, fallback subtypes, discriminator written last, nested hierarchies). If you outgrow the resolver's subset, move to the generator rather than back to the converter — the configuration layer (attributes) is the same, so the change is mostly the call site.

## What is not covered by this guide

- `System.Text.Json` native polymorphism (`[JsonDerivedType]` + `[JsonPolymorphic]`) — that is a different API entirely, covered in the README's [System.Text.Json variant](./#systemtextjson-variant) section.
- Serialization of dates, GUIDs, number formats and other STJ/Newtonsoft type-level differences that are unrelated to polymorphism.
