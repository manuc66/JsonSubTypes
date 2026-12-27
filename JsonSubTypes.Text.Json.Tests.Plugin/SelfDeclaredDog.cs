using JsonSubTypes.Text.Json;
using JsonSubTypes.Text.Json.Tests.Shared;

namespace JsonSubTypes.Text.Json.Tests.Plugin
{
    // A subtype in a separate assembly that declares itself as a subtype of SelfDeclaredBase
    // through [KnownSubTypeOf]. The host registers the plugin assembly at runtime; the base type
    // knows nothing about this type or its assembly.
    [KnownSubTypeOf(typeof(SelfDeclaredBase), "Dog")]
    public class SelfDeclaredDog : SelfDeclaredBase
    {
        public bool CanBark { get; set; }
    }

    // Self-declared without a discriminator value: resolved by type name in the registered
    // assembly rather than by a discriminator value. Name-based resolution is opt-in since 3.0.0.
    [KnownSubTypeOf(typeof(SelfDeclaredCatBase))]
    public class SelfDeclaredCat : SelfDeclaredCatBase
    {
        public bool Purrs { get; set; }
    }

    public class SelfDeclaredCatBase
    {
        public string? Kind { get; set; }
    }

    // Self-declared by property presence: identified by the presence of "JobTitle" in the JSON,
    // in an assembly the host registers at runtime. The base type knows nothing about it.
    [KnownSubTypeWithPropertyOf(typeof(SelfDeclaredEmployeeBase), "JobTitle")]
    public class SelfDeclaredEmployee : SelfDeclaredEmployeeBase
    {
        public string? JobTitle { get; set; }
    }

    public class SelfDeclaredEmployeeBase
    {
        public string? FirstName { get; set; }
    }

    // A type in the plugin assembly that does not declare itself as a subtype of SharedAnimal;
    // [KnownSubTypeOtherAssembly] must not make it resolvable by name.
    public class UnmarkedPluginDog : SharedAnimal
    {
        public bool CanBark { get; set; }
    }
}
