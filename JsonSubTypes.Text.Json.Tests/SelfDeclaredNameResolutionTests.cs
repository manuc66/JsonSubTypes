using System.Text.Json;
using JsonSubTypes.Text.Json;
using NUnit.Framework;

namespace JsonSubTypes.Tests
{
    public class SelfDeclaredLocalBase
    {
        public string Kind { get; set; }
        public string Name { get; set; }
    }

    [KnownSubTypeOf(typeof(SelfDeclaredLocalBase))]
    public class SelfDeclaredLocalSub : SelfDeclaredLocalBase
    {
        public int Value { get; set; }
    }

    public class UnmarkedLocalSub : SelfDeclaredLocalBase
    {
    }

    [TestFixture]
    public class SelfDeclaredNameResolutionTests
    {
        private static JsonSerializerOptions Options()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder.Of<SelfDeclaredLocalBase>("Kind").Build());
            return options;
        }

        [Test]
        public void SelfDeclaredType_ResolvedByFullNameWithoutResolver()
        {
            var result = JsonSerializer.Deserialize<SelfDeclaredLocalBase>(
                $"{{\"Kind\":\"{typeof(SelfDeclaredLocalSub).FullName}\",\"Name\":\"n\",\"Value\":4}}",
                Options());

            Assert.That(result, Is.InstanceOf<SelfDeclaredLocalSub>());
            Assert.That(((SelfDeclaredLocalSub)result).Value, Is.EqualTo(4));
        }

        [Test]
        public void SelfDeclaredType_ResolvedBySimpleNameCaseInsensitively()
        {
            var result = JsonSerializer.Deserialize<SelfDeclaredLocalBase>(
                "{\"Kind\":\"selfdeclaredlocalsub\",\"Name\":\"n\",\"Value\":4}",
                Options());

            Assert.That(result, Is.InstanceOf<SelfDeclaredLocalSub>());
            Assert.That(((SelfDeclaredLocalSub)result).Value, Is.EqualTo(4));
        }

        [Test]
        public void UnmarkedType_IsNotResolvedByName()
        {
            var result = JsonSerializer.Deserialize<SelfDeclaredLocalBase>(
                $"{{\"Kind\":\"{typeof(UnmarkedLocalSub).FullName}\",\"Name\":\"n\"}}",
                Options());

            Assert.That(result, Is.TypeOf<SelfDeclaredLocalBase>());
            Assert.That(result.Name, Is.EqualTo("n"));
        }

        [Test]
        public void NullDiscriminator_IsNotResolvedByName()
        {
            var result = JsonSerializer.Deserialize<SelfDeclaredLocalBase>("{\"Kind\":null,\"Name\":\"n\"}", Options());

            Assert.That(result, Is.TypeOf<SelfDeclaredLocalBase>());
            Assert.That(result.Name, Is.EqualTo("n"));
        }
    }
}
