using System;

namespace JsonSubTypes
{
    /// <summary>
    /// Describes a JSON object whose subtype could not be resolved.
    /// </summary>
    public class UnresolvedSubtypeInfo
    {
        /// <summary>The polymorphic base type being resolved.</summary>
        public Type ParentType { get; }

        /// <summary>Discriminator property name, or <c>null</c> in property-presence mode.</summary>
        public string DiscriminatorPropertyName { get; }

        /// <summary>
        /// Discriminator value read from the JSON: <see cref="string"/>, <see cref="long"/>,
        /// <see cref="double"/>, <see cref="bool"/>, compact JSON text for objects/arrays, or
        /// <c>null</c> when the value is null or missing.
        /// </summary>
        public object DiscriminatorValue { get; }

        /// <summary>
        /// <c>true</c> when a discriminator property was present in the JSON, even if its value was null.
        /// </summary>
        public bool HasDiscriminator { get; }

        /// <summary>The fallback subtype that will be used, or <c>null</c> when none is configured.</summary>
        public Type FallbackSubtype { get; }

        public UnresolvedSubtypeInfo(Type parentType, string discriminatorPropertyName, object discriminatorValue,
            bool hasDiscriminator, Type fallbackSubtype)
        {
            ParentType = parentType;
            DiscriminatorPropertyName = discriminatorPropertyName;
            DiscriminatorValue = discriminatorValue;
            HasDiscriminator = hasDiscriminator;
            FallbackSubtype = fallbackSubtype;
        }
    }
}
