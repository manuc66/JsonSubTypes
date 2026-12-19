namespace JsonSubTypes.Text.Json.Tests.Shared
{
    #pragma warning disable CS0618
    [JsonSubTypeConverterWithNameBasedResolution(typeof(JsonSubtypes<SharedAnimal>), "Kind")]
    #pragma warning restore CS0618
    public class SharedAnimal
    {
        public string? Kind { get; set; }
    }
}
