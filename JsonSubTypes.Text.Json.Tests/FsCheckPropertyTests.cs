using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using FsCheck;
using FsCheck.Fluent;
using JsonSubTypes.Text.Json;
using NUnit.Framework;

namespace JsonSubTypes.Tests.PropertyBased
{
    public abstract class MessageBase
    {
        public string Tag { get; set; }
    }

    public sealed class TextMessage : MessageBase
    {
        public string Text { get; set; }
    }

    public sealed class NumberMessage : MessageBase
    {
        public long Number { get; set; }
    }

    [JsonSubTypeConverter("Kind")]
    [KnownSubType(typeof(NamingSub), "sub")]
    public class NamingBase
    {
        public string DisplayName { get; set; }

        [JsonPropertyName("Exact_Name")]
        public string CustomName { get; set; }
    }

    public sealed class NamingSub : NamingBase
    {
        public int Extra { get; set; }
    }

    public class PresenceBase
    {
        public string Name { get; set; }
    }

    public sealed class PresenceEmployee : PresenceBase
    {
        public string Job { get; set; }
    }

    public sealed class PresenceArtist : PresenceBase
    {
        public string Skill { get; set; }
    }

    public enum DiscriminatorEnum
    {
        Alpha,
        Beta
    }

    [TestFixture]
    public class FsCheckPropertyTests
    {
        private static readonly char[] SafeChars =
            "abcXYZ019 _-.:@/\"\\\n\t\u00e9\u6f22".ToCharArray();

        private static readonly Gen<string> SafeStringGen =
            Gen.SelectMany(
                Gen.Choose(0, 10),
                len => Gen.ArrayOf(Gen.Elements(SafeChars), len),
                (_, chars) => new string(chars));

        private static readonly Gen<JsonNamingPolicy> NamingPolicyGen = Gen.Elements(
            (JsonNamingPolicy)null,
            JsonNamingPolicy.CamelCase,
            JsonNamingPolicy.SnakeCaseLower,
            JsonNamingPolicy.KebabCaseLower);

        private static readonly Gen<bool> BoolGen = Gen.Elements(true, false);

        private static Arbitrary<T> ArbOf<T>(Gen<T> gen)
        {
            return Arb.From(gen);
        }

        private static Gen<(T1, T2)> Zip<T1, T2>(Gen<T1> g1, Gen<T2> g2)
        {
            return Gen.SelectMany(g1, a => Gen.Select(g2, b => (a, b)));
        }

        private static Gen<(T1, T2, T3, T4, T5)> Zip5<T1, T2, T3, T4, T5>(
            Gen<T1> g1, Gen<T2> g2, Gen<T3> g3, Gen<T4> g4, Gen<T5> g5)
        {
            return Gen.SelectMany(
                g1,
                a => Gen.SelectMany(
                    g2,
                    b => Gen.SelectMany(
                        g3,
                        c => Gen.SelectMany(
                            g4,
                            d => Gen.Select(g5, e => (a, b, c, d, e))))));
        }

        private static void AssertProperty(Property property)
        {
            Check.One(Config.QuickThrowOnFailure.WithMaxTest(100), property);
        }

        private static JsonSerializerOptions StringMessagesOptions(
            string disc1, string disc2, string discriminatorName, bool addDiscriminatorFirst,
            JsonNamingPolicy namingPolicy = null, bool caseInsensitive = false)
        {
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = namingPolicy,
                PropertyNameCaseInsensitive = caseInsensitive
            };
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<MessageBase>(discriminatorName)
                .RegisterSubtype<TextMessage>(disc1)
                .RegisterSubtype<NumberMessage>(disc2)
                .SerializeDiscriminatorProperty(addDiscriminatorFirst)
                .Build());
            return options;
        }

        [Test]
        public void ArbitraryStringDiscriminators_RoundTripAndWriteOneDiscriminatorAtRequestedPosition()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip5(
                    SafeStringGen,
                    SafeStringGen,
                    SafeStringGen.Select(s => "p" + s),
                    BoolGen,
                    BoolGen)),
                (values) =>
                {
                    var (valueSuffix, discriminatorSuffix, discriminatorName, addFirst, isText) = values;
                    string discText = "A" + discriminatorSuffix;
                    string discNumber = "B" + discriminatorSuffix;
                    var options = StringMessagesOptions(discText, discNumber, discriminatorName, addFirst);

                    MessageBase original = isText
                        ? new TextMessage { Tag = valueSuffix, Text = valueSuffix + "_text" }
                        : new NumberMessage { Tag = valueSuffix, Number = valueSuffix.Length };

                    string json = JsonSerializer.Serialize(original, options);

                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        List<JsonProperty> properties = document.RootElement.EnumerateObject().ToList();
                        int discriminatorIndex = properties.FindIndex(p => p.Name == discriminatorName);
                        Assert.That(discriminatorIndex, Is.GreaterThanOrEqualTo(0), "discriminator missing in " + json);
                        Assert.That(
                            properties.Count(p => p.Name == discriminatorName),
                            Is.EqualTo(1),
                            "expected exactly one discriminator in " + json);
                        Assert.That(discriminatorIndex, Is.EqualTo(addFirst ? 0 : properties.Count - 1));
                        Assert.That(properties[discriminatorIndex].Value.GetString(), Is.EqualTo(isText ? discText : discNumber));
                    }

                    MessageBase back = JsonSerializer.Deserialize<MessageBase>(json, options);
                    Assert.That(back, Is.TypeOf(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(valueSuffix));
                    if (isText)
                    {
                        Assert.That(((TextMessage)back).Text, Is.EqualTo(valueSuffix + "_text"));
                    }
                    else
                    {
                        Assert.That(((NumberMessage)back).Number, Is.EqualTo(valueSuffix.Length));
                    }
                }));
        }

        [Test]
        public void ArbitraryStringValues_IntDiscriminatorRoundTrip()
        {
            Gen<int> intGen = Gen.Choose(-100000, 100000);
            Gen<int> positiveDelta = Gen.Choose(1, 100000);
            AssertProperty(Prop.ForAll(
                ArbOf(Zip5(
                    intGen,
                    positiveDelta,
                    SafeStringGen,
                    SafeStringGen,
                    BoolGen)),
                (values) =>
                {
                    var (firstDisc, delta, tag, text, textFirst) = values;
                    int secondDisc = firstDisc + delta;
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<MessageBase>("disc")
                        .RegisterSubtype<TextMessage>(firstDisc)
                        .RegisterSubtype<NumberMessage>(secondDisc)
                        .SerializeDiscriminatorProperty(textFirst)
                        .Build());

                    MessageBase original = textFirst
                        ? new TextMessage { Tag = tag, Text = text }
                        : new NumberMessage { Tag = tag, Number = secondDisc };

                    string json = JsonSerializer.Serialize(original, options);
                    MessageBase back = JsonSerializer.Deserialize<MessageBase>(json, options);

                    Assert.That(back, Is.TypeOf(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(tag));
                    if (textFirst)
                    {
                        Assert.That(((TextMessage)back).Text, Is.EqualTo(text));
                    }
                    else
                    {
                        Assert.That(((NumberMessage)back).Number, Is.EqualTo(secondDisc));
                    }
                }));
        }

        [Test]
        public void NamingPolicyAndCaseInsensitivity_RoundTripAndRespectJsonPropertyName()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip5(
                    NamingPolicyGen,
                    BoolGen,
                    SafeStringGen,
                    SafeStringGen,
                    Gen.Choose(-1000, 1000))),
                (values) =>
                {
                    var (policy, caseInsensitive, displayName, customName, extra) = values;
                    var options = new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = policy,
                        PropertyNameCaseInsensitive = caseInsensitive
                    };

                    var original = new NamingSub
                    {
                        DisplayName = displayName,
                        CustomName = customName,
                        Extra = extra
                    };

                    string json = JsonSerializer.Serialize<NamingBase>(original, options);

                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        string discriminatorName = policy == null ? "Kind" : policy.ConvertName("Kind");
                        JsonProperty[] props = document.RootElement.EnumerateObject().ToArray();
                        Assert.That(props.Count(p => p.Name == discriminatorName), Is.EqualTo(1), json);
                        Assert.That(props[0].Name, Is.EqualTo(discriminatorName), json);

                        string expectedDisplayName = policy == null ? "DisplayName" : policy.ConvertName("DisplayName");
                        Assert.That(props.Any(p => p.Name == expectedDisplayName), Is.True, json);
                        Assert.That(props.Any(p => p.Name == "Exact_Name"), Is.True, json);
                        if (policy != null && policy.ConvertName("Exact_Name") != "Exact_Name")
                        {
                            Assert.That(
                                props.Any(p => p.Name == policy.ConvertName("Exact_Name")),
                                Is.False,
                                "custom JsonPropertyName must not be transformed by the naming policy: " + json);
                        }
                    }

                    var back = (NamingSub)JsonSerializer.Deserialize<NamingBase>(json, options);
                    Assert.That(back.DisplayName, Is.EqualTo(displayName));
                    Assert.That(back.CustomName, Is.EqualTo(customName));
                    Assert.That(back.Extra, Is.EqualTo(extra));
                }));
        }

        [Test]
        public void ConverterAndNativeResolver_ProduceEquivalentJsonAndValues()
        {
            Gen<int> intGen = Gen.Choose(-100000, 100000);
            AssertProperty(Prop.ForAll(
                ArbOf(Zip5(
                    SafeStringGen,
                    SafeStringGen,
                    SafeStringGen,
                    BoolGen,
                    intGen)),
                (values) =>
                {
                    var (disc1Value, disc2Value, tag, isText, extra) = values;
                    string disc1 = "A" + disc1Value;
                    string disc2 = "B" + disc2Value;
                    string text = "text";
                    JsonSerializerOptions ConverterOptions()
                    {
                        var o = new JsonSerializerOptions();
                        o.Converters.Add(JsonSubtypesConverterBuilder
                            .Of<MessageBase>("$type")
                            .RegisterSubtype<TextMessage>(disc1)
                            .RegisterSubtype<NumberMessage>(disc2)
                            .SerializeDiscriminatorProperty()
                            .Build());
                        return o;
                    }

                    JsonSerializerOptions ResolverOptions()
                    {
                        return new JsonSerializerOptions
                        {
                            TypeInfoResolver = JsonSubtypesConverterBuilder
                                .Of<MessageBase>("$type")
                                .RegisterSubtype<TextMessage>(disc1)
                                .RegisterSubtype<NumberMessage>(disc2)
                                .SerializeDiscriminatorProperty()
                                .BuildResolver()
                        };
                    }

                    MessageBase original = isText
                        ? new TextMessage { Tag = tag, Text = text }
                        : new NumberMessage { Tag = tag, Number = extra };

                    string converterJson = JsonSerializer.Serialize(original, ConverterOptions());
                    string resolverJson = JsonSerializer.Serialize(original, ResolverOptions());
                    Assert.That(resolverJson, Is.EqualTo(converterJson));

                    MessageBase fromConverter = JsonSerializer.Deserialize<MessageBase>(converterJson, ConverterOptions());
                    MessageBase fromResolver = JsonSerializer.Deserialize<MessageBase>(resolverJson, ResolverOptions());
                    Assert.That(fromResolver.GetType(), Is.EqualTo(fromConverter.GetType()));
                    Assert.That(fromResolver.Tag, Is.EqualTo(tag));
                }));
        }

        [Test]
        public void PropertyPresence_ResolutionMatchesPresentPropertiesAndRoundTrips()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip5(
                    BoolGen,
                    BoolGen,
                    SafeStringGen,
                    SafeStringGen,
                    SafeStringGen)),
                (values) =>
                {
                    var (hasJob, hasSkill, name, job, skill) = values;
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                        .Of<PresenceBase>()
                        .RegisterSubtypeWithProperty<PresenceEmployee>("Job")
                        .RegisterSubtypeWithProperty<PresenceArtist>("Skill")
                        .Build());

                    string json = "{";
                    bool first = true;
                    void Add(string prop, string value)
                    {
                        if (!first)
                        {
                            json += ",";
                        }

                        first = false;
                        json += JsonSerializer.Serialize(prop) + ":" + JsonSerializer.Serialize(value);
                    }

                    if (hasJob)
                    {
                        Add("Job", job);
                    }

                    if (hasSkill)
                    {
                        Add("Skill", skill);
                    }

                    if (!first)
                    {
                        Add("Name", name);
                    }
                    else
                    {
                        Add("Name", name);
                    }

                    json += "}";

                    if (hasJob && hasSkill)
                    {
                        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PresenceBase>(json, options));
                    }
                    else if (hasJob)
                    {
                        var employee = (PresenceEmployee)JsonSerializer.Deserialize<PresenceBase>(json, options);
                        Assert.That(employee.Job, Is.EqualTo(job));
                        Assert.That(employee.Name, Is.EqualTo(name));

                        var roundTripped = (PresenceEmployee)JsonSerializer.Deserialize<PresenceBase>(
                            JsonSerializer.Serialize<PresenceBase>(employee, options), options);
                        Assert.That(roundTripped.Job, Is.EqualTo(job));
                        Assert.That(roundTripped.Name, Is.EqualTo(name));
                    }
                    else if (hasSkill)
                    {
                        var artist = (PresenceArtist)JsonSerializer.Deserialize<PresenceBase>(json, options);
                        Assert.That(artist.Skill, Is.EqualTo(skill));
                        Assert.That(artist.Name, Is.EqualTo(name));

                        var roundTripped = (PresenceArtist)JsonSerializer.Deserialize<PresenceBase>(
                            JsonSerializer.Serialize<PresenceBase>(artist, options), options);
                        Assert.That(roundTripped.Skill, Is.EqualTo(skill));
                        Assert.That(roundTripped.Name, Is.EqualTo(name));
                    }
                    else
                    {
                        var baseValue = JsonSerializer.Deserialize<PresenceBase>(json, options);
                        Assert.That(baseValue, Is.TypeOf<PresenceBase>());
                        Assert.That(baseValue.Name, Is.EqualTo(name));
                    }
                }));
        }

        private sealed class CallbackCase
        {
            public CallbackCase(string json, bool hasDiscriminator, object expectedValue)
            {
                Json = json;
                HasDiscriminator = hasDiscriminator;
                ExpectedValue = expectedValue;
            }

            public string Json { get; }
            public bool HasDiscriminator { get; }
            public object ExpectedValue { get; }

            public override string ToString()
            {
                return Json + " => " + (ExpectedValue ?? "<null>");
            }
        }

        [Test]
        public void UnresolvedCallback_NormalizesEveryJsonValueKind()
        {
            CallbackCase[] cases =
            [
                new CallbackCase("{}", false, null),
                new CallbackCase("{\"disc\":null}", true, null),
                new CallbackCase("{\"disc\":\"abc\"}", true, "abc"),
                new CallbackCase("{\"disc\":-42}", true, -42L),
                new CallbackCase("{\"disc\":1.5}", true, 1.5d),
                new CallbackCase("{\"disc\":true}", true, true),
                new CallbackCase("{\"disc\":false}", true, false),
                new CallbackCase("{\"disc\":{\"a\":1}}", true, "{\"a\":1}"),
                new CallbackCase("{\"disc\":[1,2]}", true, "[1,2]")
            ];

            AssertProperty(Prop.ForAll(
                ArbOf(Gen.Elements(cases)),
                (CallbackCase testCase) =>
                {
                    var notifications = new List<UnresolvedSubtypeInfo>();
                    var options = new JsonSerializerOptions
                    {
                        Converters =
                        {
                            JsonSubtypesConverterBuilder
                                .Of<MessageBase>("disc")
                                .RegisterSubtype<TextMessage>("known")
                                .SetFallbackSubtype<NumberMessage>()
                                .OnUnresolvedSubtype(notifications.Add)
                                .Build()
                        }
                    };

                    MessageBase result = JsonSerializer.Deserialize<MessageBase>(testCase.Json, options);

                    Assert.That(result, Is.InstanceOf<NumberMessage>());
                    Assert.That(notifications.Count, Is.EqualTo(1));
                    Assert.That(notifications[0].HasDiscriminator, Is.EqualTo(testCase.HasDiscriminator));
                    Assert.That(notifications[0].DiscriminatorValue, Is.EqualTo(testCase.ExpectedValue));
                }));
        }
        [Test]
        public void BooleanDiscriminators_RoundTrip()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(BoolGen),
                ArbOf(SafeStringGen),
                (bool isText, string tag) =>
                {
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<MessageBase>("disc")
                        .RegisterSubtype<TextMessage>(true)
                        .RegisterSubtype<NumberMessage>(false)
                        .SerializeDiscriminatorProperty()
                        .Build());

                    MessageBase original = isText
                        ? new TextMessage { Tag = tag, Text = "text" }
                        : new NumberMessage { Tag = tag, Number = 42 };

                    string json = JsonSerializer.Serialize(original, options);
                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        Assert.That(document.RootElement.GetProperty("disc").GetBoolean(), Is.EqualTo(isText));
                    }

                    MessageBase back = JsonSerializer.Deserialize<MessageBase>(json, options);
                    Assert.That(back, Is.TypeOf(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(tag));
                }));
        }

        [Test]
        public void LongDiscriminators_RoundTrip()
        {
            Gen<long> longGen = Gen.Choose(-1000000, 1000000).Select(i => (i * 100000L) + 12345L);
            Gen<long> deltaGen = Gen.Choose(1, 1000000).Select(i => (i * 100000L) + 7L);
            AssertProperty(Prop.ForAll(
                ArbOf(Zip(longGen, deltaGen)),
                ArbOf(BoolGen),
                ArbOf(SafeStringGen),
                (values, isText, tag) =>
                {
                    var (first, delta) = values;
                    long second = first + delta;
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<MessageBase>("disc")
                        .RegisterSubtype<TextMessage>(first)
                        .RegisterSubtype<NumberMessage>(second)
                        .SerializeDiscriminatorProperty()
                        .Build());

                    MessageBase original = isText
                        ? new TextMessage { Tag = tag, Text = "text" }
                        : new NumberMessage { Tag = tag, Number = 42 };

                    string json = JsonSerializer.Serialize(original, options);
                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        Assert.That(
                            document.RootElement.GetProperty("disc").GetInt64(),
                            Is.EqualTo(isText ? first : second));
                    }

                    MessageBase back = JsonSerializer.Deserialize<MessageBase>(json, options);
                    Assert.That(back, Is.TypeOf(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(tag));
                }));
        }

        [Test]
        public void DoubleDiscriminators_RoundTrip()
        {
            Gen<double> doubleGen = Gen.Choose(-100000, 100000).Select(i => i / 8.0);
            Gen<int> deltaGen = Gen.Choose(1, 100000);
            AssertProperty(Prop.ForAll(
                ArbOf(Zip(doubleGen, deltaGen)),
                ArbOf(BoolGen),
                ArbOf(SafeStringGen),
                (values, isText, tag) =>
                {
                    var (first, delta) = values;
                    double second = first + (delta / 8.0);
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<MessageBase>("disc")
                        .RegisterSubtype<TextMessage>(first)
                        .RegisterSubtype<NumberMessage>(second)
                        .SerializeDiscriminatorProperty()
                        .Build());

                    MessageBase original = isText
                        ? new TextMessage { Tag = tag, Text = "text" }
                        : new NumberMessage { Tag = tag, Number = 42 };

                    string json = JsonSerializer.Serialize(original, options);
                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        Assert.That(
                            document.RootElement.GetProperty("disc").GetDouble(),
                            Is.EqualTo(isText ? first : second));
                    }

                    MessageBase back = JsonSerializer.Deserialize<MessageBase>(json, options);
                    Assert.That(back, Is.TypeOf(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(tag));
                }));
        }

        [Test]
        public void EnumDiscriminators_WithStringEnumConverter_RoundTrip()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(BoolGen),
                ArbOf(SafeStringGen),
                (bool isText, string tag) =>
                {
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(new JsonStringEnumConverter());
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<MessageBase>("disc")
                        .RegisterSubtype<TextMessage>(DiscriminatorEnum.Alpha)
                        .RegisterSubtype<NumberMessage>(DiscriminatorEnum.Beta)
                        .SerializeDiscriminatorProperty()
                        .Build());

                    MessageBase original = isText
                        ? new TextMessage { Tag = tag, Text = "text" }
                        : new NumberMessage { Tag = tag, Number = 42 };

                    string json = JsonSerializer.Serialize(original, options);
                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        Assert.That(
                            document.RootElement.GetProperty("disc").GetString(),
                            Is.EqualTo(isText ? nameof(DiscriminatorEnum.Alpha) : nameof(DiscriminatorEnum.Beta)));
                    }

                    MessageBase back = JsonSerializer.Deserialize<MessageBase>(json, options);
                    Assert.That(back, Is.TypeOf(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(tag));
                }));
        }

        [Test]
        public void NullAndGuidDiscriminators_RoundTrip()
        {
            Gen<Guid> guidGen = Gen.ArrayOf(Gen.Choose(0, 255).Select(i => (byte)i), 16)
                .Select(bytes => new Guid(bytes));

            AssertProperty(Prop.ForAll(
                ArbOf(BoolGen),
                ArbOf(SafeStringGen),
                ArbOf(guidGen),
                (bool isText, string tag, Guid guid) =>
                {
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<MessageBase>("disc")
                        .RegisterSubtype<TextMessage>(null)
                        .RegisterSubtype<NumberMessage>(guid)
                        .SerializeDiscriminatorProperty()
                        .Build());

                    MessageBase original = isText
                        ? new TextMessage { Tag = tag, Text = "text" }
                        : new NumberMessage { Tag = tag, Number = 42 };

                    string json = JsonSerializer.Serialize(original, options);
                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        JsonElement disc = document.RootElement.GetProperty("disc");
                        if (isText)
                        {
                            Assert.That(disc.ValueKind, Is.EqualTo(JsonValueKind.Null));
                        }
                        else
                        {
                            Assert.That(disc.GetGuid(), Is.EqualTo(guid));
                        }
                    }

                    MessageBase back = JsonSerializer.Deserialize<MessageBase>(json, options);
                    Assert.That(back, Is.TypeOf(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(tag));
                }));
        }

        [Test]
        public void PolymorphicListsAndArrays_RoundTrip()
        {
            Gen<(bool isText, string tag)> itemGen = Gen.SelectMany(
                BoolGen,
                isText => Gen.Select(SafeStringGen, tag => (isText, tag)));
            Gen<(bool isText, string tag)[]> itemsGen = Gen.SelectMany(
                Gen.Choose(0, 8),
                length => Gen.ArrayOf(itemGen, length),
                (_, items) => items);

            AssertProperty(Prop.ForAll(
                ArbOf(itemsGen),
                (items) =>
                {
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<MessageBase>("disc")
                        .RegisterSubtype<TextMessage>("text")
                        .RegisterSubtype<NumberMessage>("number")
                        .SerializeDiscriminatorProperty()
                        .Build());

                    var expected = items.Select((item, index) => (MessageBase)(item.isText
                        ? new TextMessage { Tag = item.tag, Text = item.tag + "_t" }
                        : new NumberMessage { Tag = item.tag, Number = index })).ToList();

                    string listJson = JsonSerializer.Serialize(expected, options);
                    using (JsonDocument document = JsonDocument.Parse(listJson))
                    {
                        Assert.That(document.RootElement.GetArrayLength(), Is.EqualTo(expected.Count));
                        foreach (JsonElement element in document.RootElement.EnumerateArray())
                        {
                            Assert.That(element.TryGetProperty("disc", out _), Is.True);
                        }
                    }

                    List<MessageBase> listBack = JsonSerializer.Deserialize<List<MessageBase>>(listJson, options);
                    Assert.That(listBack.Count, Is.EqualTo(expected.Count));
                    for (int i = 0; i < expected.Count; i++)
                    {
                        Assert.That(listBack[i], Is.TypeOf(expected[i].GetType()));
                        Assert.That(listBack[i].Tag, Is.EqualTo(expected[i].Tag));
                        if (expected[i] is TextMessage text)
                        {
                            Assert.That(((TextMessage)listBack[i]).Text, Is.EqualTo(text.Text));
                        }
                        else
                        {
                            Assert.That(((NumberMessage)listBack[i]).Number, Is.EqualTo(((NumberMessage)expected[i]).Number));
                        }
                    }

                    string arrayJson = JsonSerializer.Serialize(expected.ToArray(), options);
                    MessageBase[] arrayBack = JsonSerializer.Deserialize<MessageBase[]>(arrayJson, options);
                    Assert.That(arrayBack.Length, Is.EqualTo(expected.Count));
                    for (int i = 0; i < expected.Count; i++)
                    {
                        Assert.That(arrayBack[i], Is.TypeOf(expected[i].GetType()));
                        Assert.That(arrayBack[i].Tag, Is.EqualTo(expected[i].Tag));
                    }
                }));
        }
    }
}
