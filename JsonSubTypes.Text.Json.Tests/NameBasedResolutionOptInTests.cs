using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonSubTypes.Text.Json;
using JsonSubTypes.Text.Json.Tests.Shared;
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

    [JsonSubTypeConverter(typeof(JsonSubtypes<OptInBase>), "Kind",
        ResolverType = typeof(AssemblyNameResolver))]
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

    [JsonSubTypeConverter(typeof(JsonSubtypes<TypeOnlyBase>))]
    public class TypeOnlyBase
    {
        public string Kind { get; set; }
    }

    [JsonSubTypeConverter("Kind", ResolverType = typeof(AssemblyNameResolver))]
    public abstract class StringCtorBase
    {
        public string Kind { get; set; }
    }

    public class StringCtorSub : StringCtorBase
    {
    }

    [JsonSubTypeConverter]
    [KnownSubTypeWithProperty(typeof(PropertyPresenceSub), "Flag")]
    public class PropertyPresenceBase
    {
        public string Kind { get; set; }
    }

    public class PropertyPresenceSub : PropertyPresenceBase
    {
        public bool Flag { get; set; }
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

        [Test]
        public void NameBasedResolutionOptInAttributeTypeOnlyConstructor()
        {
            var value = JsonSerializer.Deserialize<TypeOnlyBase>("{\"Kind\":\"x\"}");

            Assert.AreEqual("x", value.Kind);
        }

        [Test]
        public void NameBasedResolutionOptInAttributeDiscriminatorConstructor()
        {
            var value = JsonSerializer.Deserialize<StringCtorBase>(Payload(typeof(StringCtorSub)));

            Assert.IsInstanceOf<StringCtorSub>(value);
        }

        [Test]
        public void NameBasedResolutionOptInAttributeParameterlessConstructor()
        {
            var value = JsonSerializer.Deserialize<PropertyPresenceBase>("{\"Flag\":true}");

            Assert.IsInstanceOf<PropertyPresenceSub>(value);
        }

        [Test]
        public void NameBasedResolutionOptInByBuilder()
        {
            JsonConverter converter = JsonSubtypesConverterBuilder
                .Of<BuilderBase>("Kind")
                .ResolveSubtypeBy(new AssemblyNameResolver())
                .Build();
            var options = new JsonSerializerOptions();
            options.Converters.Add(converter);

            var value = JsonSerializer.Deserialize<BuilderBase>(Payload(typeof(BuilderSub)), options);

            Assert.IsInstanceOf<BuilderSub>(value);
        }
    }
}
