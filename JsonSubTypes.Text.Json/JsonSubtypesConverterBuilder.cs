using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace JsonSubTypes.Text.Json;

[RequiresUnreferencedCode("JsonSubtypesConverterBuilder uses reflection to instantiate converters.")]
[RequiresDynamicCode("JsonSubtypesConverterBuilder requires dynamic code to construct generic converter types.")]
public class JsonSubtypesConverterBuilder
{
    private readonly Type _baseType;
    private readonly string _discriminatorProperty;
    private readonly NullableDictionary<object, Type> _subTypeMapping = new();
    private readonly List<Assembly> _additionalAssemblies = [];
    private Type? _fallbackType;
    private bool _serializeDiscriminatorProperty;
    private bool _addDiscriminatorFirst;
    private bool _ignoreUnrecognizedTypeDiscriminators;
    private bool _fallBackToNearestAncestor;
    private SubtypeResolver? _subtypeResolver;
    private Action<UnresolvedSubtypeInfo>? _onUnresolvedSubtype;

    private JsonSubtypesConverterBuilder(Type baseType, string discriminatorProperty)
    {
        _baseType = baseType;
        _discriminatorProperty = discriminatorProperty;
    }

    public static JsonSubtypesConverterBuilder Of(Type baseType, string discriminatorProperty)
    {
        return new JsonSubtypesConverterBuilder(baseType, discriminatorProperty);
    }

    public static JsonSubtypesConverterBuilder Of<T>(string discriminatorProperty)
    {
        return new JsonSubtypesConverterBuilder(typeof(T), discriminatorProperty);
    }

    public JsonSubtypesConverterBuilder RegisterSubtype(Type subtype, object? value)
    {
        _subTypeMapping.Add(value, subtype);
        return this;
    }

    public JsonSubtypesConverterBuilder RegisterSubtype<T>(object? value)
    {
        return RegisterSubtype(typeof(T), value);
    }

    /// <summary>
    /// Adds an assembly to search, in addition to the base type's own assembly, for types
    /// explicitly self-declared with <c>[KnownSubTypeOf(base)]</c> when resolved by name.
    /// Unlike <c>[KnownSubTypeOtherAssembly]</c>, this accepts an assembly loaded at runtime,
    /// which the attribute cannot name at compile time. Types in the assembly that carry
    /// <c>[KnownSubTypeOf(base, value)]</c> are also registered as explicit mappings for the
    /// base type (the self-declaring plugin pattern).
    /// </summary>
    public JsonSubtypesConverterBuilder RegisterSubtypeAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        _additionalAssemblies.Add(assembly);
        ScanForSelfDeclaredSubtypes(assembly);
        return this;
    }

    private void ScanForSelfDeclaredSubtypes(Assembly assembly)
    {
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            // An assembly can reference types it cannot load (e.g. an optional dependency that is
            // not deployed). Scan the types that did load; skipping the rest is safe because a
            // self-declared subtype must be loadable to be instantiated.
            types = e.Types.Where(t => t != null).Cast<Type>().ToArray();
        }

        foreach (Type type in types)
        {
            foreach (KnownSubTypeOfAttribute attribute in type.GetCustomAttributes<KnownSubTypeOfAttribute>(inherit: false))
            {
                if (attribute.BaseType != _baseType)
                {
                    continue;
                }

                if (!_baseType.IsAssignableFrom(type) || type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
                {
                    throw new InvalidOperationException(
                        $"{type.FullName} declares [KnownSubTypeOf(typeof({_baseType.FullName}))] but is not a concrete subtype of {_baseType.FullName}.");
                }

                if (attribute.DiscriminatorValue != null)
                {
                    _subTypeMapping.Add(attribute.DiscriminatorValue, type);
                }
            }
        }
    }

    public JsonSubtypesConverterBuilder SetFallbackSubtype(Type fallbackSubtype)
    {
        _fallbackType = fallbackSubtype;
        return this;
    }

    public JsonSubtypesConverterBuilder SetFallbackSubtype<T>()
    {
        return SetFallbackSubtype(typeof(T));
    }

    /// <summary>
    /// Registers a callback invoked when a JSON object's subtype cannot be resolved.
    /// The callback runs on the deserializing thread, once per unresolved element.
    /// Only supported by <see cref="Build"/>; <see cref="BuildResolver"/> throws if this is set.
    /// </summary>
    public JsonSubtypesConverterBuilder OnUnresolvedSubtype(Action<UnresolvedSubtypeInfo> onUnresolvedSubtype)
    {
        _onUnresolvedSubtype = onUnresolvedSubtype;
        return this;
    }

    public JsonSubtypesConverterBuilder SerializeDiscriminatorProperty()
    {
        return SerializeDiscriminatorProperty(true);
    }

    public JsonSubtypesConverterBuilder SerializeDiscriminatorProperty(bool addDiscriminatorFirst)
    {
        _serializeDiscriminatorProperty = true;
        _addDiscriminatorFirst = addDiscriminatorFirst;
        return this;
    }

    /// <summary>
    /// Makes the native resolver (<see cref="BuildResolver"/>) fall back to the base type when a
    /// type discriminator is not recognized during deserialization, instead of throwing.
    /// Only supported by <see cref="BuildResolver"/>; <see cref="Build"/> throws if this is set.
    /// </summary>
    public JsonSubtypesConverterBuilder IgnoreUnrecognizedTypeDiscriminators()
    {
        _ignoreUnrecognizedTypeDiscriminators = true;
        return this;
    }

    /// <summary>
    /// Makes the native resolver (<see cref="BuildResolver"/>) serialize an unregistered derived
    /// type as its nearest registered ancestor instead of throwing, when
    /// <c>System.Text.Json</c> supports it (.NET 8 and later). Only supported by
    /// <see cref="BuildResolver"/>; <see cref="Build"/> throws if this is set.
    /// </summary>
    public JsonSubtypesConverterBuilder FallbackToNearestAncestor()
    {
        _fallBackToNearestAncestor = true;
        return this;
    }

    /// <summary>
    /// Sets the resolver invoked when no explicit subtype mapping is declared for the base type.
    /// The resolver receives a <see cref="SubtypeResolutionContext"/> and returns the subtype to
    /// instantiate, or <c>null</c> to leave the value unresolved (fallback applies). Its result
    /// is validated as a concrete subtype of the base type.
    /// </summary>
    /// <remarks>
    /// Only supported by <see cref="Build"/>; <see cref="BuildResolver"/> and
    /// <see cref="BuildResolvers"/> throw <see cref="NotSupportedException"/> when a resolver is
    /// configured.
    /// The discriminator comes from the JSON payload. Implementations must only return types from
    /// an application-controlled policy (allowlist, registry, …), never resolve the discriminator
    /// string as an unrestricted type name. Prefer explicit <see cref="RegisterSubtype(Type, object?)"/>
    /// mappings for untrusted input.
    /// </remarks>
    public JsonSubtypesConverterBuilder ResolveSubtypeBy(SubtypeResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        _subtypeResolver = resolver;
        return this;
    }

    /// <summary>
    /// Sets the resolver invoked when no explicit subtype mapping is declared for the base type.
    /// Object form of <see cref="ResolveSubtypeBy(SubtypeResolver)"/>.
    /// </summary>
    public JsonSubtypesConverterBuilder ResolveSubtypeBy(ISubtypeResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        return ResolveSubtypeBy(resolver.Resolve);
    }

    [RequiresUnreferencedCode("JsonSubTypes.Text.Json uses reflection to create the subtype converter.")]
    [RequiresDynamicCode("JsonSubTypes.Text.Json uses reflection to create the subtype converter.")]
    public JsonConverter Build()
    {
        if (_ignoreUnrecognizedTypeDiscriminators || _fallBackToNearestAncestor)
        {
            throw new NotSupportedException(
                "IgnoreUnrecognizedTypeDiscriminators and FallbackToNearestAncestor are only supported by BuildResolver(). Use Build() to obtain the JsonSubtypes converter without these options.");
        }

        if (_serializeDiscriminatorProperty)
        {
            HashSet<Type> seenTypes = [];
            foreach (KeyValuePair<object?, Type> entry in _subTypeMapping.Entries())
            {
                if (!seenTypes.Add(entry.Value))
                {
                    throw new InvalidOperationException(
                        "Multiple discriminators on single type are not supported when discriminator serialization is enabled");
                }
            }
        }

        Type converterType = typeof(JsonSubtypes<>).MakeGenericType(_baseType);
        ConstructorInfo? constructor = converterType.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
            [
                typeof(string),
                typeof(NullableDictionary<object, Type>),
                typeof(List<TypeWithPropertyMatchingAttributes>),
                typeof(Type),
                typeof(bool),
                typeof(bool),
                typeof(SubtypeResolver),
                typeof(Action<UnresolvedSubtypeInfo>),
                typeof(Assembly[])
            ], null);
        if (constructor == null)
        {
            throw new InvalidOperationException(
                $"Unable to locate the expected internal constructor of {converterType.FullName}. The builder and converter constructor signatures are out of sync.");
        }

        return (JsonConverter)constructor.Invoke(
        [
            _discriminatorProperty, _subTypeMapping, null, _fallbackType,
                _serializeDiscriminatorProperty, _addDiscriminatorFirst,
                _subtypeResolver, _onUnresolvedSubtype,
                _additionalAssemblies.ToArray()
        ]);
    }

    /// <summary>
    /// Builds a <see cref="JsonSubtypesResolver"/> that delegates polymorphism to the native
    /// System.Text.Json contract model instead of using a custom <see cref="JsonConverter"/>.
    /// Assign the result to <see cref="JsonSerializerOptions.TypeInfoResolver"/>.
    /// </summary>
    /// <remarks>
    /// Only a subset of the converter configuration is supported:
    /// <list type="bullet">
    /// <item>discriminator values must be <c>string</c> or <c>int</c> (no <c>null</c>, no enum);</item>
    /// <item>falling back to the base type is supported, either with
    /// <see cref="SetFallbackSubtype(Type)"/> when the fallback is the base type or with
    /// <see cref="IgnoreUnrecognizedTypeDiscriminators"/>. A fallback to a subtype other than
    /// the base type is not supported;</item>
    /// <item>when no subtype is registered explicitly, <c>KnownSubType</c> and
    /// <c>FallbackSubType</c> attributes on the base type are honored;</item>
    /// <item><see cref="SerializeDiscriminatorProperty()"/> must have been called and the
    /// discriminator must be written first (the native resolver always writes the discriminator
    /// property, always first, and only for runtime types that are registered as subtypes,
    /// including the base type when it is registered). An unregistered derived type can be
    /// serialized as its nearest registered ancestor with
    /// <see cref="FallbackToNearestAncestor"/>;</item>
    /// <item>only a single level of hierarchy is resolved per base type. To handle several base
    /// type hierarchies, combine builders with <see cref="BuildResolvers"/>. Combining
    /// resolvers through <see cref="JsonSerializerOptions.TypeInfoResolverChain"/> does not work,
    /// because each resolver answers for every type and only the first one would be applied;</item>
    /// <item>the <see cref="JsonSerializerOptions.PropertyNamingPolicy"/> is not applied to the
    /// discriminator property name, and case-insensitive matching of that name is not supported.</item>
    /// </list>
    /// Use <see cref="Build"/> instead when the configuration does not fit these constraints.
    /// </remarks>
    [RequiresUnreferencedCode("JsonSubTypes.Text.Json uses reflection to resolve type metadata.")]
    [RequiresDynamicCode("JsonSubTypes.Text.Json uses reflection to construct type metadata.")]
    public JsonSubtypesResolver BuildResolver()
    {
        return new JsonSubtypesResolver(
            [BuildRegistration()]);
    }

    /// <summary>
    /// Builds a <see cref="JsonSubtypesResolver"/> that configures polymorphism for all the
    /// given builders through the native System.Text.Json contract model. This is the only way
    /// to handle several base type hierarchies from the native resolver: combining several
    /// resolvers through <see cref="JsonSerializerOptions.TypeInfoResolverChain"/> does not work,
    /// because each resolver answers for every type and only the first one would be applied.
    /// </summary>
    /// <param name="builders">The builders to combine. Each must be valid for
    /// <see cref="BuildResolver"/>.</param>
    /// <returns>A <see cref="JsonSubtypesResolver"/> handling all the given hierarchies.</returns>
    [RequiresUnreferencedCode("JsonSubTypes.Text.Json uses reflection to resolve type metadata.")]
    [RequiresDynamicCode("JsonSubTypes.Text.Json uses reflection to construct type metadata.")]
    public static JsonSubtypesResolver BuildResolvers(
        params JsonSubtypesConverterBuilder[] builders)
    {
        if (builders.Length == 0)
        {
            throw new ArgumentException("At least one builder is required.", nameof(builders));
        }

        HashSet<Type> seenBaseTypes = [];
        List<JsonSubtypesResolver.BaseTypeRegistration> registrations = [];
        foreach (JsonSubtypesConverterBuilder builder in builders)
        {
            if (!seenBaseTypes.Add(builder._baseType))
            {
                throw new ArgumentException(
                    $"Several builders target the same base type {builder._baseType.FullName}. Combine them in a single builder instead.",
                    nameof(builders));
            }

            registrations.Add(builder.BuildRegistration());
        }

        return new JsonSubtypesResolver(registrations);
    }

    private JsonSubtypesResolver.BaseTypeRegistration BuildRegistration()
    {
        EnsureResolverOptionsSupported();
        NullableDictionary<object, Type> subTypeMapping = ResolveSubTypeMapping();
        bool ignoreUnrecognizedTypeDiscriminators = ResolveIgnoreUnrecognizedTypeDiscriminators();

        HashSet<Type> seenTypes = [];
        List<JsonDerivedType> derivedTypes = [];
        foreach (KeyValuePair<object?, Type> entry in subTypeMapping.Entries())
        {
            if (!seenTypes.Add(entry.Value))
            {
                throw new InvalidOperationException(
                    "Multiple discriminators on single type are not supported by the native type info resolver. Use Build() to obtain the JsonSubtypes converter instead.");
            }

            derivedTypes.Add(CreateJsonDerivedType(entry.Value, entry.Key));
        }

        JsonUnknownDerivedTypeHandling unknownDerivedTypeHandling = _fallBackToNearestAncestor
            ? JsonUnknownDerivedTypeHandling.FallBackToNearestAncestor
            : JsonUnknownDerivedTypeHandling.FailSerialization;

        return new JsonSubtypesResolver.BaseTypeRegistration(
            _baseType, _discriminatorProperty, derivedTypes, unknownDerivedTypeHandling,
            ignoreUnrecognizedTypeDiscriminators);
    }

    private void EnsureResolverOptionsSupported()
    {
        if (_subtypeResolver != null)
        {
            throw new NotSupportedException(
                "ResolveSubtypeBy is not supported by the native type info resolver. Use Build() to obtain the JsonSubtypes converter instead.");
        }

        if (_onUnresolvedSubtype != null)
        {
            throw new NotSupportedException(
                "OnUnresolvedSubtype is not supported by the native type info resolver. Use Build() to obtain the JsonSubtypes converter instead.");
        }

        if (!_serializeDiscriminatorProperty)
        {
            throw new NotSupportedException(
                "The native type info resolver always serializes the discriminator property. Call SerializeDiscriminatorProperty() to opt in, or use Build() to obtain a read-only converter.");
        }

        if (!_addDiscriminatorFirst)
        {
            throw new NotSupportedException(
                "The native type info resolver always writes the discriminator property first. Use Build() with SerializeDiscriminatorProperty(false) instead.");
        }
    }

    private NullableDictionary<object, Type> ResolveSubTypeMapping()
    {
        NullableDictionary<object, Type> subTypeMapping = _subTypeMapping.Entries().Any()
            ? _subTypeMapping
            : BuildAttributeSubTypeMapping(_baseType);

        if (!subTypeMapping.Entries().Any())
        {
            throw new InvalidOperationException(
                "Cannot build a type info resolver without any registered subtype. Call RegisterSubtype before building, or apply KnownSubType attributes to the base type.");
        }

        return subTypeMapping;
    }

    private bool ResolveIgnoreUnrecognizedTypeDiscriminators()
    {
        Type? fallbackType = _fallbackType ?? GetFallbackSubTypeAttribute(_baseType)?.SubType;
        if (fallbackType == null)
        {
            return _ignoreUnrecognizedTypeDiscriminators;
        }

        if (fallbackType != _baseType)
        {
            throw new NotSupportedException(
                "SetFallbackSubtype is not supported by the native type info resolver when the fallback is not the base type. Use Build() to obtain the JsonSubtypes converter instead.");
        }

        return true;
    }

    private static NullableDictionary<object, Type> BuildAttributeSubTypeMapping(Type type)
    {
        NullableDictionary<object, Type> dictionary = new();
        foreach (object attribute in type.GetTypeInfo().GetCustomAttributes(false))
        {
            if (attribute is KnownSubTypeAttribute known)
            {
                dictionary.Add(known.AssociatedValue, known.SubType);
            }
        }

        return dictionary;
    }

    private static FallbackSubTypeAttribute? GetFallbackSubTypeAttribute(Type type)
    {
        foreach (object attribute in type.GetTypeInfo().GetCustomAttributes(false))
        {
            if (attribute is FallbackSubTypeAttribute fallback)
            {
                return fallback;
            }
        }

        return null;
    }

    private static JsonDerivedType CreateJsonDerivedType(Type subtype, object? discriminator)
    {
        switch (discriminator)
        {
            case null:
                throw new NotSupportedException(
                    "A null discriminator value is not supported by the native type info resolver. Use Build() to obtain the JsonSubtypes converter instead.");
            case string stringDiscriminator:
                return new JsonDerivedType(subtype, stringDiscriminator);
            case int intDiscriminator:
                return new JsonDerivedType(subtype, intDiscriminator);
            default:
                throw new NotSupportedException(
                    $"Discriminator values of type {discriminator.GetType().Name} are not supported by the native type info resolver; only string and int are supported. Use Build() to obtain the JsonSubtypes converter instead.");
        }
    }
}
