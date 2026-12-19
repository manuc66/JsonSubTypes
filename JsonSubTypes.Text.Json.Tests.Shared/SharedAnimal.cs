namespace JsonSubTypes.Text.Json.Tests.Shared
{
    #pragma warning disable CS0618
    [JsonSubTypeConverter(typeof(JsonSubtypes<SharedAnimal>), "Kind", NameBasedResolution = NameBasedResolutionMode.Unsafe)]
    #pragma warning restore CS0618
    public class SharedAnimal
    {
        public string? Kind { get; set; }
    }
}
