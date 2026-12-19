using System;
using Newtonsoft.Json;
using NUnit.Framework;

namespace JsonSubTypes.Tests.NewtonsoftNameBasedResolution
{
    [JsonConverter(typeof(JsonSubtypes), "Kind")]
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
    [JsonConverter(typeof(JsonSubtypes), "Kind", NameBasedResolutionMode.Unsafe)]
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

            Assert.Throws<JsonSerializationException>(() =>
                JsonConvert.DeserializeObject<DefaultOffBase>(Payload(typeof(DefaultOffGadget))));
            Assert.IsFalse(DefaultOffGadget.Constructed);
        }

        [Test]
        public void NameBasedResolutionOptInByAttribute()
        {
            var value = JsonConvert.DeserializeObject<OptInBase>(Payload(typeof(OptInSub)));

            Assert.IsInstanceOf<OptInSub>(value);
        }

        [Test]
        public void NameBasedResolutionOptInByConstructor()
        {
#pragma warning disable CS0618
            var converter = new JsonSubtypes("Kind", NameBasedResolutionMode.Unsafe);
#pragma warning restore CS0618

            Assert.IsInstanceOf<JsonSubtypes>(converter);
        }

        [Test]
        public void LegacySixArgumentConverterConstructorRemainsAvailable()
        {
            var converter = new LegacyConstructorConverter();

            Assert.IsInstanceOf<JsonSubtypesByDiscriminatorValueConverter>(converter);
        }

        private sealed class LegacyConstructorConverter : JsonSubtypesByDiscriminatorValueConverter
        {
            public LegacyConstructorConverter()
                : base(typeof(BuilderBase), "Kind", new NullableDictionary<object, Type>(), false, true, null)
            {
            }
        }

#pragma warning disable CS0618
        [Test]
        public void NameBasedResolutionOptInByBuilder()
        {
            var converter = JsonSubtypesConverterBuilder
                .Of<BuilderBase>("Kind")
                .AllowUnsafeNameBasedResolution()
                .Build();
            var settings = new JsonSerializerSettings { Converters = { converter } };

            var value = JsonConvert.DeserializeObject<BuilderBase>(Payload(typeof(BuilderSub)), settings);

            Assert.IsInstanceOf<BuilderSub>(value);
        }
#pragma warning restore CS0618
    }
}
