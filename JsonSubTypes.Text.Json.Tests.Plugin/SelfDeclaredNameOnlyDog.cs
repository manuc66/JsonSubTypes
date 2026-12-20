using JsonSubTypes.Text.Json;
using JsonSubTypes.Text.Json.Tests.Shared;

namespace JsonSubTypes.Text.Json.Tests.Plugin
{
    // Self-declared without a discriminator value: the host resolves this subtype by type name
    // in the plugin assembly after registering that assembly at runtime. The base type lives in
    // another assembly (Tests.Shared), so name-based resolution must actually search the
    // registered assembly.
    [KnownSubTypeOf(typeof(SelfDeclaredNameOnlyBase))]
    public class SelfDeclaredNameOnlyDog : SelfDeclaredNameOnlyBase
    {
        public string? Name { get; set; }
        public bool CanBark { get; set; }
    }
}
