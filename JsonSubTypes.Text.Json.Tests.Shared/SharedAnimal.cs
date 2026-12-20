namespace JsonSubTypes.Text.Json.Tests.Shared
{
    #pragma warning disable CS0618
    [JsonSubTypeConverter(typeof(JsonSubtypes<SharedAnimal>), "Kind", NameBasedResolution = NameBasedResolutionMode.Unsafe)]
    #pragma warning restore CS0618
    [KnownSubTypeOtherAssembly("JsonSubTypes.Text.Json.Tests.Plugin")]
    public class SharedAnimal
    {
        public string? Kind { get; set; }
    }
}
