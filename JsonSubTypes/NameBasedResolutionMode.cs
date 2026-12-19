using System;

namespace JsonSubTypes
{
    /// <summary>
    /// Controls whether a <see cref="JsonSubtypes"/> converter may resolve a subtype by name
    /// from the JSON discriminator when no explicit subtype mapping is declared.
    /// </summary>
    public enum NameBasedResolutionMode
    {
        None = 0,

        [Obsolete("Unsafe name-based resolution instantiates arbitrary assignable types from untrusted input. Prefer explicit [KnownSubType] mappings. Only enable when the discriminator is trusted or validated upstream.")]
        Unsafe = 1
    }
}
