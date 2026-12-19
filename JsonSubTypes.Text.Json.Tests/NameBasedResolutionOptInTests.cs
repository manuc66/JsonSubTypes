using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonSubTypes.Text.Json;
using NUnit.Framework;

namespace JsonSubTypes.Tests.TextJsonNameBasedResolution
{
    [JsonSubTypeConverter(typeof(JsonSubtypes<DefaultOffBase>), "Kind")]
    public abstract class DefaultOffBase
    {
        public string Kind { get; set; }
    }

    public class DefaultOffGadget : DefaultOffBase
    {
        public static bool Constructed;

        public DefaultOffGadget()
        {
            Constructed = true;
        }
    }

    #pragma warning disable CS0618
    [JsonSubTypeConverterWithNameBasedResolution(typeof(JsonSubtypes<OptInBase>), "Kind")]
    #pragma warning restore CS0618
    public abstract class OptInBase
    {
        public string Kind { get; set; }
    }

    public class OptInSub : OptInBase
    {
    }

    public class BuilderBase
    {
        public string Kind { get; set; }
    }

    public class BuilderSub : BuilderBase
    {
    }

    [TestFixture]
    public class NameBasedResolutionOptInTests
    {
        private static string Payload(Type type)
        {
            return $"{{\"Kind\":\"{type.FullName}\"}}";
        }

        [Test]
        public void NameBasedResolutionDisabledByDefault()
        {
            DefaultOffGadget.Constructed = false;

            Assert.Throws<JsonException>(() =>
                JsonSerializer.Deserialize<DefaultOffBase>(Payload(typeof(DefaultOffGadget))));
            Assert.IsFalse(DefaultOffGadget.Constructed);
        }

        [Test]
        public void NameBasedResolutionOptInByAttribute()
        {
            var value = JsonSerializer.Deserialize<OptInBase>(Payload(typeof(OptInSub)));

            Assert.IsInstanceOf<OptInSub>(value);
        }

#pragma warning disable CS0618
        [Test]
        public void NameBasedResolutionOptInByBuilder()
        {
            JsonConverter converter = JsonSubtypesConverterBuilder
                .Of<BuilderBase>("Kind")
                .AllowNameBasedResolution()
                .Build();
            var options = new JsonSerializerOptions();
            options.Converters.Add(converter);

            var value = JsonSerializer.Deserialize<BuilderBase>(Payload(typeof(BuilderSub)), options);

            Assert.IsInstanceOf<BuilderSub>(value);
        }
#pragma warning restore CS0618
    }
}
