using System;

namespace JsonSubTypes.Text.Json;

/// <summary>
/// Declares the decorated type as a concrete subtype of <c>baseType</c>, identified by the
/// presence of <c>propertyName</c> in the JSON. Discovered by
/// <see cref="JsonSubtypesWithPropertyConverterBuilder.RegisterSubtypeAssembly"/> when the
/// containing assembly is registered — the self-declaring plugin pattern for property-presence
/// discrimination. Mirrors <see cref="KnownSubTypeWithPropertyAttribute"/> from the subtype side.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
public class KnownSubTypeWithPropertyOfAttribute : Attribute
{
    /// <summary>
    /// Declares the decorated type as a subtype of <paramref name="baseType"/> identified by the
    /// presence of <paramref name="propertyName"/> in the JSON.
    /// </summary>
    /// <param name="baseType">The polymorphic base type the decorated type belongs to.</param>
    /// <param name="propertyName">The JSON property whose presence identifies the subtype.</param>
    /// <param name="stopLookupOnMatch">When <c>true</c>, stops looking at other matching
    /// declarations as soon as this one matches, like
    /// <see cref="KnownSubTypeWithPropertyAttribute.StopLookupOnMatch"/>.</param>
    public KnownSubTypeWithPropertyOfAttribute(Type baseType, string propertyName, bool stopLookupOnMatch = false)
    {
        BaseType = baseType;
        PropertyName = propertyName;
        StopLookupOnMatch = stopLookupOnMatch;
    }

    public Type BaseType { get; }
    public string PropertyName { get; }
    public bool StopLookupOnMatch { get; }
}
