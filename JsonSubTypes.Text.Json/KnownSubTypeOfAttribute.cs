using System;

namespace JsonSubTypes.Text.Json;

/// <summary>
/// Declares the decorated type as a subtype of <paramref name="baseType"/>, discovered by
/// <see cref="JsonSubtypesConverterBuilder.RegisterSubtypeAssembly"/> when the containing
/// assembly is registered. With <paramref name="discriminatorValue"/> set, the type is mapped to
/// that discriminator value (a fully self-declaring plugin) and the mapping is explicit.
/// Without it, the type can be resolved by type name within the base type's assembly or an
/// assembly declared via <see cref="KnownSubTypeOtherAssemblyAttribute"/> /
/// <see cref="JsonSubtypesConverterBuilder.RegisterSubtypeAssembly"/>; name resolution is
/// restricted to types carrying this attribute for the base type.
/// Declaring any explicit mapping on a base type disables the name-based path for that base type.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
public class KnownSubTypeOfAttribute(Type baseType, object? discriminatorValue = null) : Attribute
{
    public Type BaseType { get; } = baseType;

    /// <summary>
    /// The discriminator value this subtype maps to, when the plugin declares its own mapping.
    /// <c>null</c> (the default) means the subtype is only resolved by name.
    /// </summary>
    public object? DiscriminatorValue { get; } = discriminatorValue;
}
