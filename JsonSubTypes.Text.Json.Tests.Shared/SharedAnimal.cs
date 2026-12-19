namespace JsonSubTypes.Text.Json.Tests.Shared
{
    [JsonSubTypeConverter(typeof(JsonSubtypes<SharedAnimal>), "Kind", AllowNameBasedResolution = true)]
    public class SharedAnimal
    {
        public string? Kind { get; set; }
    }
}
