using System;
using System.Text.Json;

namespace JsonSubTypes.Text.Json;

/// <summary>
/// Context passed to a <see cref="SubtypeResolver"/> or <see cref="ISubtypeResolver"/> when the
/// converter has no explicit subtype mapping for the declared base type. When the discriminator
/// property is missing, the resolver is still invoked with <see cref="HasDiscriminator"/> false
/// and a default <see cref="DiscriminatorElement"/> (<see cref="JsonValueKind.Undefined"/>).
/// </summary>
public readonly struct SubtypeResolutionContext
{
    internal SubtypeResolutionContext(Type parentType, string? discriminatorPropertyName,
        bool hasDiscriminator, object? discriminatorValue, JsonElement discriminatorElement,
        Type? fallbackSubtype, JsonSerializerOptions serializerOptions)
    {
        ParentType = parentType;
        DiscriminatorPropertyName = discriminatorPropertyName;
        HasDiscriminator = hasDiscriminator;
        DiscriminatorValue = discriminatorValue;
        DiscriminatorElement = discriminatorElement;
        FallbackSubtype = fallbackSubtype;
        SerializerOptions = serializerOptions;
    }

    /// <summary>The declared polymorphic base type currently being deserialized.</summary>
    public Type ParentType { get; }

    /// <summary>The configured discriminator property name, before any naming policy is applied.</summary>
    public string? DiscriminatorPropertyName { get; }

    /// <summary>Whether the discriminator property was present in the JSON object.</summary>
    public bool HasDiscriminator { get; }

    /// <summary>
    /// The normalized discriminator value (<see cref="string"/>, <see cref="long"/>,
    /// <see cref="double"/>, <see cref="bool"/> or <c>null</c>), matching
    /// <see cref="UnresolvedSubtypeInfo.DiscriminatorValue"/>.
    /// </summary>
    public object? DiscriminatorValue { get; }

    /// <summary>
    /// The raw JSON element of the discriminator property. It is only valid for the duration of
    /// the resolver call: do not store it; clone it (<see cref="JsonElement.Clone"/>) to keep it.
    /// <see cref="JsonValueKind.Undefined"/> when no discriminator was found.
    /// </summary>
    public JsonElement DiscriminatorElement { get; }

    /// <summary>
    /// The fallback subtype configured on the builder or through
    /// <see cref="FallbackSubTypeAttribute"/>, or <c>null</c> when none is configured. The
    /// implicit fallback to a concrete base type is not included.
    /// </summary>
    public Type? FallbackSubtype { get; }

    /// <summary>The serializer options in effect for the current operation.</summary>
    public JsonSerializerOptions SerializerOptions { get; }
}

/// <summary>
/// Resolves a subtype when no explicit mapping is declared. Return <c>null</c> to leave the
/// value unresolved so the configured fallback applies.
/// </summary>
/// <remarks>
/// The discriminator comes from untrusted JSON. Implementations must only return concrete,
/// assignable types from an application-controlled allowlist or policy, never a type looked up
/// directly from the discriminator string.
/// </remarks>
public delegate Type? SubtypeResolver(in SubtypeResolutionContext context);

/// <summary>
/// Object form of <see cref="SubtypeResolver"/>, usable with
/// <see cref="JsonSubTypeConverterAttribute.ResolverType"/> (which cannot carry a delegate).
/// The implementation must have a public parameterless constructor.
/// </summary>
public interface ISubtypeResolver
{
    Type? Resolve(in SubtypeResolutionContext context);
}
