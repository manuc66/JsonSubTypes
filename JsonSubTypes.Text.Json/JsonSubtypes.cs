using System;
using System.Buffers;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JsonSubTypes.Text.Json;

[RequiresUnreferencedCode("JsonSubTypeConverterAttribute uses reflection to instantiate converters.")]
[RequiresDynamicCode("JsonSubTypeConverterAttribute requires dynamic code to instantiate converters.")]
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Struct | AttributeTargets.Enum |
    AttributeTargets.Property, AllowMultiple = false)]
public class JsonSubTypeConverterAttribute : JsonConverterAttribute
{
    private readonly Type? _converterType;

    public string? DiscriminatorPropertyName { get; }

    /// <summary>
    /// Optional resolver type implementing <see cref="ISubtypeResolver"/> and providing a public
    /// parameterless constructor. It is used when no explicit subtype mapping is declared for
    /// the base type and requires a discriminator property name (rejected in property-presence
    /// mode). Equivalent to <see cref="JsonSubtypesConverterBuilder.ResolveSubtypeBy(SubtypeResolver)"/>.
    /// </summary>
    public Type? ResolverType { get; set; }

    public JsonSubTypeConverterAttribute(Type converterType, string? discriminatorPropertyName) : base(IsJsonSubtypes(converterType) ? null! : converterType)
    {
        _converterType = converterType;
        DiscriminatorPropertyName = discriminatorPropertyName;
    }

    public JsonSubTypeConverterAttribute(Type converterType) : base(IsJsonSubtypes(converterType) ? null! : converterType)
    {
        _converterType = converterType;
    }

    // Convenience constructors: they close the generic JsonSubtypes<T> converter over the
    // annotated type (CreateConverter receives it), so the base type is not repeated on the attribute.
    public JsonSubTypeConverterAttribute(string? discriminatorPropertyName) : base()
    {
        DiscriminatorPropertyName = discriminatorPropertyName;
    }

    public JsonSubTypeConverterAttribute() : base()
    {
    }

    private static bool IsJsonSubtypes(Type type)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(JsonSubtypes<>);
    }

    [RequiresUnreferencedCode("JsonSubTypes.Text.Json uses reflection to create and invoke subtype converters.")]
    [RequiresDynamicCode("JsonSubTypes.Text.Json uses reflection to create subtype converters.")]
    public override JsonConverter CreateConverter(Type typeToConvert)
    {
        if (ConverterType is { } customConverterType)
        {
            if (customConverterType.IsGenericTypeDefinition)
            {
                customConverterType = customConverterType.MakeGenericType(typeToConvert);
            }

            return (JsonConverter)Activator.CreateInstance(customConverterType)!;
        }

        Type converterType = _converterType ?? typeof(JsonSubtypes<>);
        if (converterType.IsGenericTypeDefinition)
        {
            converterType = converterType.MakeGenericType(typeToConvert);
        }

        return (JsonConverter)Activator.CreateInstance(converterType, DiscriminatorPropertyName,
            CreateSubtypeResolver())!;
    }

    internal SubtypeResolver? CreateSubtypeResolver()
    {
        if (ResolverType == null)
        {
            return null;
        }

        if (DiscriminatorPropertyName == null)
        {
            throw new InvalidOperationException(
                $"ResolverType requires a discriminator property name. Property-presence converters use explicit [KnownSubTypeWithProperty] mappings instead.");
        }

        if (!typeof(ISubtypeResolver).IsAssignableFrom(ResolverType)
            || ResolverType.IsAbstract
            || ResolverType.IsInterface
            || ResolverType.ContainsGenericParameters)
        {
            throw new InvalidOperationException(
                $"ResolverType {ResolverType.FullName} must be a concrete type implementing {nameof(ISubtypeResolver)}.");
        }

        if (ResolverType.GetConstructor(Type.EmptyTypes) == null)
        {
            throw new InvalidOperationException(
                $"ResolverType {ResolverType.FullName} must have a public parameterless constructor.");
        }

        var resolver = (ISubtypeResolver)Activator.CreateInstance(ResolverType)!;
        return resolver.Resolve;
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true)]
public class KnownSubTypeAttribute(Type subType, object? associatedValue) : Attribute
{
    public Type SubType { get; } = subType;
    public object? AssociatedValue { get; } = associatedValue;
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface)]
public class FallbackSubTypeAttribute(Type subType) : Attribute
{
    public Type SubType { get; } = subType;
}

/// <summary>
/// Opts a base type into the JsonSubTypes.Text.Json.Aot source generator, which emits a compiled
/// <see cref="JsonConverter{T}"/> that routes subtypes without reflection (Native AOT friendly).
/// Unlike <see cref="JsonSubTypeConverterAttribute"/>, this attribute is not a
/// <see cref="JsonConverterAttribute"/> and does not interfere with the System.Text.Json source
/// generator. The discriminator property name is required for value-based discrimination; omit
/// it to use property-presence discrimination (<see cref="KnownSubTypeWithPropertyAttribute"/>).
/// </summary>
/// <remarks>
/// Requires the <c>JsonSubTypes.Text.Json.Aot</c> analyzer package alongside
/// <c>JsonSubTypes.Text.Json</c>:
/// <code>
/// &lt;PackageReference Include="JsonSubTypes.Text.Json.Aot" Version="1.0.1"
///                   OutputItemType="Analyzer" ReferenceOutputAssembly="false" /&gt;
/// </code>
/// Add the generated <c>JsonSubTypesAotConverters.&lt;BaseTypeName&gt;</c> to
/// <see cref="System.Text.Json.JsonSerializerOptions.Converters"/>. The base type and its
/// subtypes may be <c>internal</c>; the generated converter matches the base type's
/// accessibility. Real-world feedback on the generator is welcome at
/// https://github.com/manuc66/JsonSubTypes/issues/new?template=aot-feedback.md.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = false)]
public class JsonSubTypesAotConverterAttribute : Attribute
{
    public string? DiscriminatorPropertyName { get; }

    /// <summary>Whether the discriminator is written first. Defaults to <c>true</c>.</summary>
    public bool AddDiscriminatorFirst { get; set; } = true;

    public JsonSubTypesAotConverterAttribute()
    {
    }

    public JsonSubTypesAotConverterAttribute(string discriminatorPropertyName)
    {
        DiscriminatorPropertyName = discriminatorPropertyName;
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true)]
public class KnownSubTypeWithPropertyAttribute(Type subType, string propertyName) : Attribute
{
    public Type SubType { get; } = subType;
    public string PropertyName { get; } = propertyName;
    public bool StopLookupOnMatch { get; set; }
}

internal interface IJsonSubtypes
{
    Type GetType(JsonDocument jObject, Type parentType, JsonSerializerOptions jsonSerializerOptions,
        Action<UnresolvedSubtypeInfo>? onUnresolvedSubtype);
    bool CanConvert(Type toType);
}

/// <summary>
/// A JSON converter that deserializes a polymorphic hierarchy from a discriminator property.
/// The concrete subtype is resolved from an explicit mapping (<see cref="KnownSubTypeAttribute"/>)
/// or, when no mapping is declared, through an application-supplied resolver
/// (<see cref="SubtypeResolver"/> delegate / <see cref="ISubtypeResolver"/>) or a
/// self-declared <see cref="KnownSubTypeOfAttribute"/> type resolved by name.
/// </summary>
/// <remarks>
/// <para>
/// When no explicit mapping is declared, an optional resolver receives the
/// <see cref="SubtypeResolutionContext"/> and returns the subtype to instantiate. Without a
/// resolver, only types explicitly decorated with <see cref="KnownSubTypeOfAttribute"/> for the
/// base type can be matched by type name (in the base type's assembly or an assembly declared
/// via <see cref="KnownSubTypeOtherAssemblyAttribute"/> or registered with
/// <see cref="JsonSubtypesConverterBuilder.RegisterSubtypeAssembly"/>). Arbitrary assignable
/// types are never resolved by name.
/// </para>
/// <para>
/// A resolver must only return types from an application-controlled policy; the discriminator
/// value comes from the JSON payload and must not be used for unrestricted type lookup.
/// Prefer explicit <see cref="KnownSubTypeAttribute"/> mappings whenever the discriminator can
/// come from outside your own code.
/// </para>
/// </remarks>
[RequiresUnreferencedCode("JsonSubtypes uses reflection to discover sub-types and properties.")]
[RequiresDynamicCode("JsonSubtypes requires dynamic code for runtime type creation.")]
public class JsonSubtypes<T> : JsonConverter<T>, IJsonSubtypes where T : class
{
    private static readonly ConcurrentDictionary<Type, Action<Utf8JsonWriter, object, JsonSerializerOptions>>
        BaseTypeWriterCache = new();

    private static readonly ConcurrentDictionary<Type, Action<object, JsonElement, JsonSerializerOptions>>
        BaseTypeObjectReaderCache = new();

    private static readonly ConcurrentDictionary<Type, Dictionary<Type, object?>?>
        AttributeReverseMapCache = new();

    private static readonly ConcurrentDictionary<Type, JsonSubTypeConverterAttribute?>
        ConverterAttributeCache = new();

    private static readonly ConcurrentDictionary<(Type OuterType, Type TargetType), IJsonSubtypes>
        AttributeResolverCache = new();

    // The converter resolution walk scans serializer.Converters for IJsonSubtypes
    // instances. The result is stable for the lifetime of the options (System.Text.Json
    // freezes JsonSerializerOptions on first use), so cache it instead of re-scanning
    // and re-allocating a list on every deserialized object.
    private static readonly ConditionalWeakTable<JsonSerializerOptions, IJsonSubtypes[]>
        OptionsConverterCache = new();

    protected readonly string? JsonDiscriminatorPropertyName;

    private readonly NullableDictionary<object, Type>? _subTypeMapping;
    private readonly List<TypeWithPropertyMatchingAttributes>? _typesByPropertyPresence;
    private readonly Type? _fallbackType;
    private readonly SubtypeResolver? _subtypeResolver;
    private readonly bool _serializeDiscriminatorProperty;
    private readonly bool _addDiscriminatorFirst;
    private readonly Dictionary<Type, object?>? _runtimeTypeToDiscriminator;
    private readonly Assembly[] _additionalAssemblies;
    private readonly Action<UnresolvedSubtypeInfo>? _onUnresolvedSubtype;

    // Cached discriminator key type, so GetTypeFromMapping does not re-scan the mapping keys on
    // every object. Invalidate with RegisterDynamicSubtype when the mapping mutates.
    private Type? _mappingKeyType;

    public JsonSubtypes() : this(null, (SubtypeResolver?)null)
    {
    }

    public JsonSubtypes(string? jsonDiscriminatorPropertyName) : this(jsonDiscriminatorPropertyName, (SubtypeResolver?)null)
    {
    }

    public JsonSubtypes(string? jsonDiscriminatorPropertyName, SubtypeResolver? subtypeResolver)
    {
        if (jsonDiscriminatorPropertyName == null && subtypeResolver != null)
        {
            throw new ArgumentException(
                "A subtype resolver requires a discriminator property name.", nameof(jsonDiscriminatorPropertyName));
        }

        JsonDiscriminatorPropertyName = jsonDiscriminatorPropertyName;
        _subtypeResolver = subtypeResolver;
        _serializeDiscriminatorProperty = jsonDiscriminatorPropertyName != null;
        _addDiscriminatorFirst = true;
        _additionalAssemblies = [];
    }

    internal JsonSubtypes(string? jsonDiscriminatorPropertyName,
        NullableDictionary<object, Type>? subTypeMapping,
        List<TypeWithPropertyMatchingAttributes>? typesByPropertyPresence,
        Type? fallbackType,
        bool serializeDiscriminatorProperty,
        bool addDiscriminatorFirst,
        SubtypeResolver? subtypeResolver = null,
        Action<UnresolvedSubtypeInfo>? onUnresolvedSubtype = null,
        Assembly[]? additionalAssemblies = null) : this(jsonDiscriminatorPropertyName, subtypeResolver)
    {
        _subTypeMapping = subTypeMapping;
        _typesByPropertyPresence = typesByPropertyPresence;
        _fallbackType = fallbackType;
        _serializeDiscriminatorProperty = serializeDiscriminatorProperty;
        _addDiscriminatorFirst = addDiscriminatorFirst;
        _additionalAssemblies = additionalAssemblies ?? [];
        _onUnresolvedSubtype = onUnresolvedSubtype;
        if (subTypeMapping != null)
        {
            _runtimeTypeToDiscriminator = new Dictionary<Type, object?>();
            foreach (KeyValuePair<object?, Type> entry in subTypeMapping.Entries())
            {
                _runtimeTypeToDiscriminator[entry.Value] = entry.Key;
            }
        }
    }

    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(T);
    }

    /// <summary>
    /// Registers a subtype at runtime, after the converter is built. This is the runtime hook for
    /// hierarchies whose subtypes are only known at runtime (plugins, loaded assemblies): it maps
    /// <paramref name="discriminator"/> to <paramref name="type"/> without editing the plugin or
    /// scanning an assembly. The last registration for a discriminator wins, like the builder.
    /// </summary>
    /// <remarks>
    /// Intended for setup time: call it before sharing the converter or its
    /// <see cref="JsonSerializerOptions"/> with concurrent readers. The converter's mappings are
    /// not synchronized, so concurrent registration and (de)serialization is not supported.
    /// Only converters built by <see cref="JsonSubtypesConverterBuilder.Build"/> support runtime
    /// registration; converters created through <see cref="JsonSubTypeConverterAttribute"/> read
    /// their mappings from attributes and reject this call.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="discriminator"/> or
    /// <paramref name="type"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="type"/> is not a concrete,
    /// assignable subtype of <c>T</c>, or <paramref name="discriminator"/> has a different
    /// runtime type than the discriminators already registered on this converter.</exception>
    /// <exception cref="InvalidOperationException">The converter was not created by
    /// <see cref="JsonSubtypesConverterBuilder.Build"/>.</exception>
    public void RegisterDynamicSubtype(object discriminator, Type type)
    {
        ArgumentNullException.ThrowIfNull(discriminator);
        ArgumentNullException.ThrowIfNull(type);
        if (!typeof(T).IsAssignableFrom(type) || type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
        {
            throw new ArgumentException(
                $"Type {type.FullName} is not a concrete subtype of {typeof(T).FullName}.",
                nameof(type));
        }

        if (_subTypeMapping == null)
        {
            throw new InvalidOperationException(
                "RegisterDynamicSubtype requires a converter built by JsonSubtypesConverterBuilder.Build(). Converters created through [JsonSubTypeConverter] resolve subtypes from attributes and do not support runtime registration.");
        }

        // All discriminators of one converter must share a type (the mapping is resolved by key
        // type). Registering a different key type would make the cached key type inconsistent.
        object? existingKey = _subTypeMapping.NotNullKeys().FirstOrDefault();
        if (existingKey != null && existingKey.GetType() != discriminator.GetType())
        {
            throw new ArgumentException(
                $"Discriminator type {discriminator.GetType().FullName} does not match the existing discriminators of type {existingKey.GetType().FullName}.", nameof(discriminator));
        }

        _subTypeMapping.Set(discriminator, type);
        _mappingKeyType = null;
        if (_runtimeTypeToDiscriminator != null)
        {
            _runtimeTypeToDiscriminator[type] = discriminator;
        }
    }

    public override T? Read(ref Utf8JsonReader reader, Type objectType, JsonSerializerOptions serializer)
    {
        return (T?)ReadJson(ref reader, objectType, serializer);
    }

    public override void Write(Utf8JsonWriter writer, T? value, JsonSerializerOptions serializer)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        Type runtimeType = value.GetType();

        if (JsonDiscriminatorPropertyName == null)
        {
            WritePlain(writer, value, runtimeType, serializer);
            return;
        }

        if (runtimeType != typeof(T))
        {
            if (_serializeDiscriminatorProperty && TryGetDiscriminatorValue(runtimeType, out object? discriminatorValue))
            {
                ArrayBufferWriter<byte> buffer = new();
                using (Utf8JsonWriter bufferWriter = new(buffer))
                {
                    JsonSerializer.Serialize(bufferWriter, value, runtimeType, serializer);
                }
                WriteObjectWithDiscriminator(writer, buffer.WrittenMemory, discriminatorValue, serializer);
                return;
            }

            if (_serializeDiscriminatorProperty && _subTypeMapping != null)
            {
                ThrowImpossibleToSerialize(runtimeType);
            }

            JsonSerializer.Serialize<object>(writer, value, serializer);
            return;
        }

        if (_serializeDiscriminatorProperty && TryGetDiscriminatorValue(runtimeType, out object? baseDiscriminatorValue))
        {
            Action<Utf8JsonWriter, object, JsonSerializerOptions> baseWriter =
                BaseTypeWriterCache.GetOrAdd(typeof(T), static type => BuildBaseTypeWriter(type));
            ArrayBufferWriter<byte> buffer = new();
            using (Utf8JsonWriter bufferWriter = new(buffer))
            {
                baseWriter(bufferWriter, value, serializer);
            }
            WriteObjectWithDiscriminator(writer, buffer.WrittenMemory, baseDiscriminatorValue, serializer);
            return;
        }

        if (_serializeDiscriminatorProperty && _subTypeMapping != null)
        {
            ThrowImpossibleToSerialize(runtimeType);
        }

        WritePlain(writer, value, runtimeType, serializer);
    }

    private static void WritePlain(Utf8JsonWriter writer, T value, Type runtimeType, JsonSerializerOptions serializer)
    {
        if (runtimeType != typeof(T))
        {
            JsonSerializer.Serialize<object>(writer, value, serializer);
            return;
        }

        Action<Utf8JsonWriter, object, JsonSerializerOptions> baseTypeWriter =
            BaseTypeWriterCache.GetOrAdd(typeof(T), static type => BuildBaseTypeWriter(type));
        baseTypeWriter(writer, value, serializer);
    }

    private bool TryGetDiscriminatorValue(Type runtimeType, out object? discriminatorValue)
    {
        if (_runtimeTypeToDiscriminator != null && _runtimeTypeToDiscriminator.TryGetValue(runtimeType, out discriminatorValue))
        {
            return true;
        }

        Dictionary<Type, object?>? attributeReverseMap =
            AttributeReverseMapCache.GetOrAdd(typeof(T), static type => BuildAttributeReverseMap(type));
        if (attributeReverseMap != null && attributeReverseMap.TryGetValue(runtimeType, out discriminatorValue))
        {
            return true;
        }

        discriminatorValue = null;
        return false;
    }

    private static void ThrowImpossibleToSerialize(Type runtimeType)
    {
        throw new JsonException(
            $"Impossible to serialize type: {runtimeType.FullName} because there is no registered mapping for the discriminator property");
    }

    private void WriteObjectWithDiscriminator(Utf8JsonWriter writer, ReadOnlyMemory<byte> json,
        object? discriminatorValue, JsonSerializerOptions serializer)
    {
        string discriminatorName = JsonDiscriminatorPropertyName!;
        if (serializer.PropertyNamingPolicy != null)
        {
            discriminatorName = serializer.PropertyNamingPolicy.ConvertName(discriminatorName);
        }

        string discriminatorJson = JsonSerializer.Serialize(discriminatorValue, serializer);

        // Stream the payload with a Utf8JsonReader instead of materializing a JsonDocument: the
        // payload was just written by us into a compact buffer, so re-reading it token by token
        // avoids the DOM allocations. The discriminator is written first or last and the payload
        // property of the same name (if any) is skipped.
        Utf8JsonReader reader = new(json.Span);
        reader.Read(); // StartObject

        writer.WriteStartObject();
        if (_addDiscriminatorFirst)
        {
            writer.WritePropertyName(discriminatorName);
            writer.WriteRawValue(discriminatorJson, skipInputValidation: true);
        }

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            bool isDiscriminator = reader.ValueTextEquals(discriminatorName);
            if (!isDiscriminator)
            {
                WritePropertyName(writer, ref reader);
            }

            reader.Read();
            if (isDiscriminator)
            {
                SkipValue(ref reader);
            }
            else
            {
                CopyValue(ref reader, writer);
            }
        }

        if (!_addDiscriminatorFirst)
        {
            writer.WritePropertyName(discriminatorName);
            writer.WriteRawValue(discriminatorJson, skipInputValidation: true);
        }
        writer.WriteEndObject();
    }

    private static void WritePropertyName(Utf8JsonWriter writer, ref Utf8JsonReader reader)
    {
        // ValueSpan holds the raw JSON bytes. When it contains no backslash escape it is the
        // decoded UTF-8 name and can be written without allocating; when escaped (quotes,
        // backslashes, newlines or non-ASCII under the default encoder), GetString decodes it
        // so WritePropertyName does not double-escape the names.
        ReadOnlySpan<byte> propertyName = reader.ValueSpan;
        if (propertyName.IndexOf((byte)'\\') >= 0)
        {
            writer.WritePropertyName(reader.GetString()!);
        }
        else
        {
            writer.WritePropertyName(propertyName);
        }
    }

    private static void CopyValue(ref Utf8JsonReader reader, Utf8JsonWriter writer)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                writer.WriteStartObject();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    WritePropertyName(writer, ref reader);
                    reader.Read();
                    CopyValue(ref reader, writer);
                }
                writer.WriteEndObject();
                break;
            case JsonTokenType.StartArray:
                writer.WriteStartArray();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    CopyValue(ref reader, writer);
                }
                writer.WriteEndArray();
                break;
            case JsonTokenType.String:
                writer.WriteStringValue(reader.GetString());
                break;
            case JsonTokenType.Number:
                // Preserve the exact token (decimals, exponents, big ints). Numbers inside an
                // indented array stay compact, which is numerically exact.
                writer.WriteRawValue(reader.ValueSpan, skipInputValidation: true);
                break;
            case JsonTokenType.True:
                writer.WriteBooleanValue(true);
                break;
            case JsonTokenType.False:
                writer.WriteBooleanValue(false);
                break;
            case JsonTokenType.Null:
                writer.WriteNullValue();
                break;
        }
    }

    private static void SkipValue(ref Utf8JsonReader reader)
    {
        int depth = 0;
        do
        {
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            {
                depth++;
            }
            else if (reader.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray)
            {
                depth--;
            }
        } while (depth > 0 && reader.Read());
    }

    private static Action<Utf8JsonWriter, object, JsonSerializerOptions> BuildBaseTypeWriter(Type type)
    {
        BaseTypeWriteProperty[] properties =
        [
            .. type
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.GetMethod != null && !p.GetMethod.IsAbstract && p.GetIndexParameters().Length == 0)
                .Select(p =>
                {
                    JsonPropertyNameAttribute? nameAttribute = p.GetCustomAttribute<JsonPropertyNameAttribute>();
                    return new BaseTypeWriteProperty
                    {
                        Property = p,
                        JsonName = nameAttribute?.Name,
                        HasCustomName = nameAttribute != null,
                        JsonIgnore = p.GetCustomAttribute<JsonIgnoreAttribute>(),
                        DefaultValue = p.PropertyType.IsValueType ? Activator.CreateInstance(p.PropertyType) : null
                    };
                })
        ];

        return (writer, value, serializer) =>
        {
            writer.WriteStartObject();
            foreach (BaseTypeWriteProperty item in properties)
            {
                object? propertyValue = item.Property.GetValue(value);
                if (ShouldIgnore(item.DefaultValue, item.JsonIgnore, serializer.DefaultIgnoreCondition, propertyValue))
                {
                    continue;
                }

                string name = item.JsonName ?? item.Property.Name;
                if (!item.HasCustomName && serializer.PropertyNamingPolicy != null)
                {
                    name = serializer.PropertyNamingPolicy.ConvertName(name);
                }

                writer.WritePropertyName(name);
                // Use the declared property type, not the runtime type: System.Text.Json
                // serializes a property according to its declared contract, and a polymorphic
                // converter on that declared type must be applied.
                JsonSerializer.Serialize(writer, propertyValue, item.Property.PropertyType, serializer);
            }
            writer.WriteEndObject();
        };
    }

    private readonly struct BaseTypeWriteProperty
    {
        public PropertyInfo Property { get; init; }
        public string? JsonName { get; init; }
        public bool HasCustomName { get; init; }
        public JsonIgnoreAttribute? JsonIgnore { get; init; }
        public object? DefaultValue { get; init; }
    }

    private static bool IsIgnoredOnRead(JsonIgnoreAttribute? jsonIgnore)
    {
        return jsonIgnore is { Condition: JsonIgnoreCondition.Always };
    }

    private static bool ShouldIgnore(object? defaultValue, JsonIgnoreAttribute? jsonIgnore,
        JsonIgnoreCondition defaultIgnoreCondition, object? value)
    {
        if (jsonIgnore != null)
        {
            switch (jsonIgnore.Condition)
            {
                case JsonIgnoreCondition.Never:
                    return false;
                case JsonIgnoreCondition.WhenWritingNull:
                    return value == null;
                case JsonIgnoreCondition.WhenWritingDefault:
                    return IsDefaultValue(value, defaultValue);
                default:
                    return true;
            }
        }

        if (defaultIgnoreCondition == JsonIgnoreCondition.WhenWritingNull)
        {
            return value == null;
        }

        if (defaultIgnoreCondition == JsonIgnoreCondition.WhenWritingDefault)
        {
            return IsDefaultValue(value, defaultValue);
        }

        return false;
    }

    private static bool IsDefaultValue(object? value, object? defaultValue)
    {
        return value == null || defaultValue != null && value.Equals(defaultValue);
    }

    private static readonly ConcurrentDictionary<Type, Func<object>>
        BaseTypeFactoryCache = new();

    private static object ReadPlainObject(JsonElement jObject, Type targetType, JsonSerializerOptions serializer)
    {
        object instance;
        try
        {
            Func<object> factory = BaseTypeFactoryCache.GetOrAdd(targetType, static type => () => Activator.CreateInstance(type)!);
            instance = factory();
        }
        catch (MissingMethodException)
        {
            throw new JsonException(
                $"Could not create an instance of type {targetType.FullName}: a parameterless constructor is required to fall back to the base type.");
        }

        Action<object, JsonElement, JsonSerializerOptions> readerFn =
            BaseTypeObjectReaderCache.GetOrAdd(targetType, static type => BuildBaseTypeObjectReader(type));
        readerFn(instance, jObject, serializer);
        return instance;
    }

    private static Action<object, JsonElement, JsonSerializerOptions> BuildBaseTypeObjectReader(Type type)
    {
        List<PropertyInfo> properties =
        [
            .. type
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(p => p.SetMethod != null && !p.SetMethod.IsStatic &&
                            p.GetIndexParameters().Length == 0 &&
                            !IsIgnoredOnRead(p.GetCustomAttribute<JsonIgnoreAttribute>()))
        ];

        return (instance, element, options) =>
        {
            foreach (PropertyInfo property in properties)
            {
                string name = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? property.Name;
                if (options.PropertyNamingPolicy != null && property.GetCustomAttribute<JsonPropertyNameAttribute>() == null)
                {
                    name = options.PropertyNamingPolicy.ConvertName(name);
                }

                if (TryGetProperty(element, name, options, out JsonElement value))
                {
                    object? deserialized = value.Deserialize(property.PropertyType, options);
                    property.SetValue(instance, deserialized);
                }
            }
        };
    }

    private object? ReadJson(ref Utf8JsonReader reader, Type objectType, JsonSerializerOptions serializer)
    {
        while (reader.TokenType == JsonTokenType.Comment)
        {
            reader.Read();
        }

        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return default;
            case JsonTokenType.StartObject:
                return ReadObject(ref reader, objectType, serializer);
            case JsonTokenType.StartArray:
            {
                Type? elementType = GetElementType(objectType);
                if (elementType == null)
                {
                    throw new JsonException($"Impossible to read JSON array to fill type: {objectType.Name}");
                }

                return ReadArray(ref reader, objectType, elementType, serializer);
            }
            default:
                throw new JsonException($"Unrecognized token: {reader.TokenType}");
        }
    }

    private IList ReadArray(ref Utf8JsonReader reader, Type targetType, Type elementType,
        JsonSerializerOptions serializer)
    {
        IList list = CreateCompatibleList(targetType, elementType);
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            list.Add(ReadJson(ref reader, elementType, serializer));
        }

        if (!targetType.IsArray)
        {
            return list;
        }

        Array array = Array.CreateInstance(elementType, list.Count);
        list.CopyTo(array, 0);
        return array;
    }

    private static IList CreateCompatibleList(Type targetContainerType, Type elementType)
    {
        TypeInfo typeInfo = targetContainerType.GetTypeInfo();
        if (typeInfo.IsArray || typeInfo.IsAbstract)
        {
            return (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType))!;
        }

        return (IList)Activator.CreateInstance(targetContainerType)!;
    }

    private static Type? GetElementType(Type arrayOrGenericContainer)
    {
        if (arrayOrGenericContainer.IsArray)
        {
            return arrayOrGenericContainer.GetElementType();
        }

        IEnumerable<Type> genericTypeArguments = GetGenericTypeArguments(arrayOrGenericContainer);
        return genericTypeArguments.FirstOrDefault();
    }

    private object? ReadObject(ref Utf8JsonReader reader, Type objectType, JsonSerializerOptions serializer)
    {
        JsonDocument jObject = JsonDocument.ParseValue(ref reader);

        Type targetType = GetType(jObject, objectType, serializer);
        if (targetType == null || targetType.IsAbstract || targetType.IsInterface)
        {
            throw new JsonException(
                $"Could not create an instance of type {objectType.FullName}. Type is an interface or abstract class and cannot be instantiated. Position: {reader.Position.GetInteger()}.");
        }

        if (targetType == objectType)
        {
            return ReadPlainObject(jObject.RootElement, targetType, serializer);
        }

        return JsonSerializer.Deserialize(jObject.RootElement, targetType, serializer);
    }

    Type IJsonSubtypes.GetType(JsonDocument jObject, Type parentType, JsonSerializerOptions jsonSerializerOptions,
        Action<UnresolvedSubtypeInfo>? onUnresolvedSubtype)
    {
        Type? resolvedType;
        if (JsonDiscriminatorPropertyName == null)
        {
            resolvedType = GetTypeByPropertyPresence(jObject, parentType, jsonSerializerOptions);
        }
        else
        {
            resolvedType = GetTypeFromDiscriminatorValue(jObject, parentType, jsonSerializerOptions);
        }

        if (resolvedType != null)
        {
            return resolvedType;
        }

        Type? fallbackSubtype = GetFallbackSubType(parentType);
        NotifyUnresolvedSubtype(jObject, parentType, jsonSerializerOptions, fallbackSubtype,
            _onUnresolvedSubtype ?? onUnresolvedSubtype);
        return fallbackSubtype ?? parentType;
    }

    private void NotifyUnresolvedSubtype(JsonDocument jObject, Type parentType,
        JsonSerializerOptions jsonSerializerOptions, Type? fallbackSubtype,
        Action<UnresolvedSubtypeInfo>? onUnresolvedSubtype)
    {
        if (onUnresolvedSubtype == null)
        {
            return;
        }

        object? discriminatorValue = null;
        bool hasDiscriminator = false;
        if (TryGetDiscriminatorElement(jObject, jsonSerializerOptions, out JsonElement discriminatorElement))
        {
            hasDiscriminator = true;
            discriminatorValue = NormalizeDiscriminatorValue(discriminatorElement);
        }

        onUnresolvedSubtype(new UnresolvedSubtypeInfo(parentType, JsonDiscriminatorPropertyName,
            discriminatorValue, hasDiscriminator, fallbackSubtype));
    }

    private Type GetType(JsonDocument jObject, Type parentType, JsonSerializerOptions serializer)
    {
        IJsonSubtypes[] converters = OptionsConverterCache.GetValue(serializer, static s =>
            [.. s.Converters.OfType<IJsonSubtypes>()]);

        Type targetType = parentType;
        IJsonSubtypes? currentTypeResolver = GetTypeResolver(targetType.GetTypeInfo(), converters, null);
        if (currentTypeResolver == null)
        {
            return targetType;
        }

        targetType = currentTypeResolver.GetType(jObject, targetType, serializer, _onUnresolvedSubtype);
        if (targetType == parentType)
        {
            return targetType;
        }

        // Single-level resolution is the common case: only allocate the nested
        // walk (and its cycle-protection set) when the resolved type carries its
        // own resolver, i.e. for multi-level hierarchies.
        IJsonSubtypes? nestedResolver = GetTypeResolver(targetType.GetTypeInfo(), converters, currentTypeResolver);
        if (nestedResolver == null)
        {
            return targetType;
        }

        IJsonSubtypes lastTypeResolver = currentTypeResolver;
        HashSet<Type> visitedTypes = [parentType, targetType];
        currentTypeResolver = nestedResolver;
        while (currentTypeResolver != null && currentTypeResolver != lastTypeResolver)
        {
            targetType = currentTypeResolver.GetType(jObject, targetType, serializer, _onUnresolvedSubtype);
            if (!visitedTypes.Add(targetType))
            {
                break;
            }

            lastTypeResolver = currentTypeResolver;
            currentTypeResolver = GetTypeResolver(targetType.GetTypeInfo(), converters, currentTypeResolver);
        }

        return targetType;
    }

    private IJsonSubtypes? GetTypeResolver(TypeInfo? targetType, IJsonSubtypes[] jsonConverters,
        IJsonSubtypes? excluded)
    {
        if (targetType == null)
        {
            return null;
        }

        Type target = targetType.AsType();
        JsonSubTypeConverterAttribute? jsonConverterAttribute =
            ConverterAttributeCache.GetOrAdd(target, static type =>
                GetAttribute<JsonSubTypeConverterAttribute>(type.GetTypeInfo()));
        if (jsonConverterAttribute != null)
        {
            Type? converterType = jsonConverterAttribute.ConverterType ?? typeof(JsonSubtypes<>);
            if (converterType.IsGenericTypeDefinition)
            {
                converterType = converterType.MakeGenericType(target);
            }

            if (converterType.IsGenericType &&
                converterType.GenericTypeArguments.Length > 0 &&
                (typeof(T).IsAssignableFrom(converterType.GenericTypeArguments[0]) ||
                 target.IsAssignableFrom(converterType.GenericTypeArguments[0])))
            {
                return AttributeResolverCache.GetOrAdd((typeof(T), target),
                    static key => CreateTypeResolver(key.Item2));
            }
        }

        // Linear scan without a LINQ Where iterator; the collection is small and this is only
        // hit on multi-level hierarchies.
        foreach (IJsonSubtypes converter in jsonConverters)
        {
            if (converter != excluded && converter.CanConvert(target))
            {
                return converter;
            }
        }

        return null;
    }

    private static IJsonSubtypes CreateTypeResolver(Type targetType)
    {
        JsonSubTypeConverterAttribute? attribute =
            ConverterAttributeCache.GetOrAdd(targetType, static type =>
                GetAttribute<JsonSubTypeConverterAttribute>(type.GetTypeInfo()));
        Type converterType = attribute!.ConverterType ?? typeof(JsonSubtypes<>);
        if (converterType.IsGenericTypeDefinition)
        {
            converterType = converterType.MakeGenericType(targetType);
        }

        return (IJsonSubtypes)Activator.CreateInstance(converterType,
            attribute.DiscriminatorPropertyName,
            attribute.CreateSubtypeResolver())!;
    }

    private Type? GetTypeByPropertyPresence(JsonDocument jObject, Type parentType,
        JsonSerializerOptions jsonSerializerOptions)
    {
        IEnumerable<TypeWithPropertyMatchingAttributes> knownSubTypeAttributes =
            GetTypesByPropertyPresence(parentType);

        HashSet<Type> typesFound = [];
        foreach (TypeWithPropertyMatchingAttributes knownTypeItem in knownSubTypeAttributes)
        {
            if (!TryGetValueInJson(jObject.RootElement, knownTypeItem.JsonPropertyName, jsonSerializerOptions, out _))
            {
                continue;
            }

            if (knownTypeItem.StopLookupOnMatch)
            {
                return knownTypeItem.Type;
            }

            typesFound.Add(knownTypeItem.Type);
        }

        if (typesFound.Count == 1)
        {
            return typesFound.First();
        }

        if (typesFound.Count > 1)
        {
            throw new JsonException(
                "Ambiguous type resolution, expected only one type but got: " +
                string.Join(", ", [.. typesFound.Select(t => t.FullName)]));
        }

        return null;
    }

    internal virtual List<TypeWithPropertyMatchingAttributes> GetTypesByPropertyPresence(Type parentType)
    {
        if (_typesByPropertyPresence != null)
        {
            return _typesByPropertyPresence;
        }

        return
        [
            .. GetAttributes<KnownSubTypeWithPropertyAttribute>(parentType.GetTypeInfo())
                .Select(a => new TypeWithPropertyMatchingAttributes(a.SubType, a.PropertyName, a.StopLookupOnMatch))
        ];
    }

    private bool TryGetDiscriminatorElement(JsonDocument jObject, JsonSerializerOptions jsonSerializerOptions,
        out JsonElement discriminatorValue)
    {
        if (JsonDiscriminatorPropertyName == null)
        {
            discriminatorValue = default;
            return false;
        }

        return TryGetValueInJson(jObject.RootElement, JsonDiscriminatorPropertyName, jsonSerializerOptions,
            out discriminatorValue);
    }

    private static object? NormalizeDiscriminatorValue(JsonElement discriminatorValue)
    {
        return discriminatorValue.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => discriminatorValue.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => discriminatorValue.TryGetInt64(out long integerValue)
                ? integerValue
                : discriminatorValue.TryGetDouble(out double doubleValue)
                    ? doubleValue
                    : discriminatorValue.GetRawText(),
            _ => discriminatorValue.GetRawText()
        };
    }

    private Type? GetTypeFromDiscriminatorValue(JsonDocument jObject, Type parentType,
        JsonSerializerOptions jsonSerializerOptions)
    {
        bool hasDiscriminator = TryGetDiscriminatorElement(jObject, jsonSerializerOptions,
            out JsonElement discriminatorValue);

        NullableDictionary<object, Type> typeMapping = GetSubTypeMapping(parentType);
        if (typeMapping.Entries().Any())
        {
            return hasDiscriminator
                ? GetTypeFromMapping(typeMapping, discriminatorValue, jsonSerializerOptions)
                : null;
        }

        if (_subtypeResolver != null)
        {
            return ResolveSubtypeByResolver(parentType, hasDiscriminator, discriminatorValue,
                jsonSerializerOptions);
        }

        if (!hasDiscriminator)
        {
            return null;
        }

        string? discriminatorStringValue = discriminatorValue.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => discriminatorValue.GetString(),
            _ => discriminatorValue.ToString()
        };
        return GetTypeByName(discriminatorStringValue, parentType.GetTypeInfo(), _additionalAssemblies);
    }

    private Type? ResolveSubtypeByResolver(Type parentType, bool hasDiscriminator,
        JsonElement discriminatorValue, JsonSerializerOptions jsonSerializerOptions)
    {
        var context = new SubtypeResolutionContext(
            parentType,
            JsonDiscriminatorPropertyName,
            hasDiscriminator,
            hasDiscriminator ? NormalizeDiscriminatorValue(discriminatorValue) : null,
            discriminatorValue,
            GetFallbackSubType(parentType),
            jsonSerializerOptions);
        Type? resolvedType = _subtypeResolver!(in context);
        if (resolvedType != null)
        {
            ValidateResolvedSubtype(resolvedType, parentType);
        }

        return resolvedType;
    }

    private static void ValidateResolvedSubtype(Type resolvedType, Type parentType)
    {
        if (!parentType.IsAssignableFrom(resolvedType)
            || resolvedType.IsAbstract
            || resolvedType.IsInterface
            || resolvedType.ContainsGenericParameters)
        {
            throw new JsonException(
                $"Subtype resolver returned {resolvedType.FullName}, which is not a concrete subtype of {parentType.FullName}.");
        }
    }

    private static bool TryGetValueInJson(JsonElement root, string propertyName,
        JsonSerializerOptions jsonSerializerOptions, out JsonElement value)
    {
        if (TryGetProperty(root, propertyName, jsonSerializerOptions, out value))
        {
            return true;
        }

        if (propertyName.IndexOf('.') >= 0)
        {
            string[] segments = propertyName.Split('.');
            JsonElement current = root;
            foreach (string segment in segments)
            {
                if (!TryGetProperty(current, segment, jsonSerializerOptions, out current))
                {
                    value = default;
                    return false;
                }
            }

            value = current;
            return true;
        }

        return false;
    }

    private static bool TryGetProperty(JsonElement obj, string name, JsonSerializerOptions jsonSerializerOptions,
        out JsonElement value)
    {
        if (obj.ValueKind != JsonValueKind.Object)
        {
            value = default;
            return false;
        }

        if (obj.TryGetProperty(name, out value))
        {
            return true;
        }

        string? convertedName = jsonSerializerOptions.PropertyNamingPolicy?.ConvertName(name);
        if (convertedName != null && convertedName != name && obj.TryGetProperty(convertedName, out value))
        {
            return true;
        }

        if (jsonSerializerOptions.PropertyNameCaseInsensitive)
        {
            foreach (JsonProperty jsonProperty in obj.EnumerateObject())
            {
                if (string.Equals(jsonProperty.Name, name, StringComparison.OrdinalIgnoreCase) ||
                    (convertedName != null && convertedName != name &&
                     string.Equals(jsonProperty.Name, convertedName, StringComparison.OrdinalIgnoreCase)))
                {
                    value = jsonProperty.Value;
                    return true;
                }
            }
        }

        return false;
    }

    private static Type? GetTypeByName(string? typeName, TypeInfo parentType, Assembly[] instanceAssemblies)
    {
        if (typeName == null)
        {
            return null;
        }

        string? parentTypeFullName = parentType.FullName;
        string? searchLocation = parentTypeFullName == null
            ? null
            : parentTypeFullName.Substring(0, parentTypeFullName.Length - parentType.Name.Length);

        Type? typeByName = FindTypeByName(typeName, searchLocation, parentType, parentType.Assembly);
        if (typeByName != null)
        {
            return typeByName;
        }

        foreach (string assemblyName in OtherAssemblyTypeResolution.GetDeclaredAssemblyNames(parentType))
        {
            Assembly? assembly = OtherAssemblyTypeResolution.FindLoadedAssembly(assemblyName);
            if (assembly != null && assembly != parentType.Assembly)
            {
                typeByName = FindTypeByName(typeName, searchLocation, parentType, assembly);
                if (typeByName != null)
                {
                    return typeByName;
                }
            }
        }

        foreach (Assembly assembly in instanceAssemblies)
        {
            typeByName = FindTypeByName(typeName, searchLocation, parentType, assembly);
            if (typeByName != null)
            {
                return typeByName;
            }
        }

        return null;
    }

    private static Type? FindTypeByName(string typeName, string? searchLocation, TypeInfo parentType, Assembly assembly)
    {
        Type? typeByName = assembly.GetType(typeName);
        if (typeByName == null && searchLocation != null)
        {
            typeByName = assembly.GetType(searchLocation + typeName, false, true);
        }

        if (typeByName == null)
        {
            return null;
        }

        TypeInfo? typeByNameInfo = typeByName.GetTypeInfo();
        if (!parentType.IsAssignableFrom(typeByNameInfo))
        {
            return null;
        }

        // Only explicitly self-declared types take part in name-based resolution. This keeps
        // [KnownSubTypeOtherAssembly] / RegisterSubtypeAssembly from exposing arbitrary types in
        // the searched assemblies to a discriminator string.
        foreach (object attribute in typeByNameInfo.GetCustomAttributes(false))
        {
            if (attribute is KnownSubTypeOfAttribute knownSubTypeOf
                && knownSubTypeOf.BaseType == parentType.AsType())
            {
                return typeByName;
            }
        }

        return null;
    }

    private Type? GetTypeFromMapping(NullableDictionary<object, Type> typeMapping,
        JsonElement discriminatorToken, JsonSerializerOptions jsonSerializerOptions)
    {
        if (discriminatorToken.ValueKind == JsonValueKind.Null)
        {
            typeMapping.TryGetValue(null, out Type? nullTarget);

            return nullTarget;
        }

        // The discriminator key type is a property of the mapping, not of the token. Cache it
        // instead of scanning the keys on every object (the generated converter compiles it).
        Type? keyType = _mappingKeyType;
        if (keyType == null)
        {
            keyType = typeMapping.NotNullKeys().FirstOrDefault()?.GetType();
            _mappingKeyType = keyType;
        }

        if (keyType == null)
        {
            return null;
        }

        // Fast path: for the dominant string/int mappings, compare the token directly
        // instead of round-tripping through GetRawText() + JsonSerializer.Deserialize.
        if (keyType == typeof(string) && discriminatorToken.ValueKind == JsonValueKind.String)
        {
            string? stringValue = discriminatorToken.GetString();
            if (stringValue != null && typeMapping.TryGetValue(stringValue, out Type? stringTarget))
            {
                return stringTarget;
            }

            return null;
        }

        if (keyType == typeof(int) && discriminatorToken.TryGetInt32(out int intValue))
        {
            if (typeMapping.TryGetValue(intValue, out Type? intTarget))
            {
                return intTarget;
            }

            return null;
        }

        object? lookupValue;
        try
        {
            lookupValue = JsonSerializer.Deserialize(discriminatorToken.GetRawText(), keyType,
                jsonSerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }

        if (typeMapping.TryGetValue(lookupValue, out Type? targetType))
        {
            return targetType;
        }

        return null;
    }

    internal virtual NullableDictionary<object, Type> GetSubTypeMapping(Type type)
    {
        if (_subTypeMapping != null)
        {
            return _subTypeMapping;
        }

        return BuildAttributeSubTypeMapping(type);
    }

    private static NullableDictionary<object, Type> BuildAttributeSubTypeMapping(Type type)
    {
        NullableDictionary<object, Type> dictionary = new();

        foreach (KnownSubTypeAttribute x in GetAttributes<KnownSubTypeAttribute>(type.GetTypeInfo()))
        {
            dictionary.Add(x.AssociatedValue, x.SubType);
        }

        return dictionary;
    }

    private static Dictionary<Type, object?>? BuildAttributeReverseMap(Type type)
    {
        NullableDictionary<object, Type> mapping = BuildAttributeSubTypeMapping(type);
        if (!mapping.Entries().Any())
        {
            return null;
        }

        Dictionary<Type, object?> reverse = new();
        foreach (KeyValuePair<object?, Type> entry in mapping.Entries())
        {
            reverse[entry.Value] = entry.Key;
        }

        return reverse;
    }

    internal virtual Type? GetFallbackSubType(Type type)
    {
        return _fallbackType ?? GetAttribute<FallbackSubTypeAttribute>(type.GetTypeInfo())?.SubType;
    }

    private static IEnumerable<TAttribute> GetAttributes<TAttribute>(TypeInfo typeInfo) where TAttribute : Attribute
    {
        foreach (object attribute in typeInfo.GetCustomAttributes(false))
        {
            if (attribute is TAttribute typed)
            {
                yield return typed;
            }
        }
    }

    private static TAttribute? GetAttribute<TAttribute>(TypeInfo typeInfo) where TAttribute : Attribute
    {
        return GetAttributes<TAttribute>(typeInfo).FirstOrDefault();
    }

    private static IEnumerable<Type> GetGenericTypeArguments(Type type)
    {
        return type.GenericTypeArguments;
    }
}
