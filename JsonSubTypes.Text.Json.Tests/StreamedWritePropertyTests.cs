using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using FsCheck;
using FsCheck.Fluent;
using JsonSubTypes.Text.Json;
using NUnit.Framework;

namespace JsonSubTypes.Tests.PropertyBased
{
    public class StreamedDiscriminatorBase
    {
        public string Kind { get; set; }
        public string Name { get; set; }
    }

    public sealed class StreamedDiscriminatorSub : StreamedDiscriminatorBase
    {
        public string Description { get; set; }
        public int Count { get; set; }
        public bool Active { get; set; }
        public int[] Values { get; set; }
        public StreamedNestedPayload Child { get; set; }
    }

    public sealed class StreamedNestedPayload
    {
        public string Label { get; set; }
        public bool Flag { get; set; }
        public double Ratio { get; set; }
        public string[] Items { get; set; }
    }

    public class EscapedNameBase
    {
        public string Kind { get; set; }
        public string Name { get; set; }
    }

    public sealed class EscapedNameSub : EscapedNameBase
    {
        [JsonPropertyName("Quoted\"Slash\\Line\nAccent\u00e9")]
        public string Special { get; set; }

        [JsonPropertyName("\"LeadingEscape")]
        public string LeadingEscape { get; set; }

        public EscapedNameNested Nested { get; set; }
    }

    public sealed class EscapedNameNested
    {
        [JsonPropertyName("Inner\"Name\\Path\n\u00e9")]
        public string Inner { get; set; }

        [JsonPropertyName("Kind")]
        public string NestedKind { get; set; }
    }

    public class CollisionBase
    {
        public string Name { get; set; }
    }

    public sealed class CollisionSub : CollisionBase
    {
        [JsonPropertyName("Kind")]
        public object KindPayload { get; set; }

        public List<string> Tags { get; set; }
    }

    public class DeclaredInnerBase
    {
        public string Kind { get; set; }
        public string Name { get; set; }
    }

    public sealed class DeclaredInnerSub : DeclaredInnerBase
    {
        public int Extra { get; set; }
    }

    public class DeclaredOuter
    {
        public string Name { get; set; }
        public DeclaredInnerBase Child { get; set; }
        public List<DeclaredInnerBase> Children { get; set; }
    }

    public class RawUtf8NameBase
    {
        public string Kind { get; set; }
        public string Name { get; set; }
    }

    public sealed class RawUtf8NameSub : RawUtf8NameBase
    {
        [JsonPropertyName("PropriétéÉté")]
        public string Value { get; set; }

        public RawUtf8Nested Nested { get; set; }
    }

    public sealed class RawUtf8Nested
    {
        [JsonPropertyName("ValeurÉté")]
        public string Value { get; set; }
    }

    public class DiscriminatorKeyBase
    {
    }

    public sealed class DiscriminatorKeyDerived : DiscriminatorKeyBase
    {
    }

    public sealed class DerivedJsonSubtypes : JsonSubtypes<RawUtf8NameBase>
    {
        public DerivedJsonSubtypes(string jsonDiscriminatorPropertyName) : base(jsonDiscriminatorPropertyName)
        {
        }

        public string DiscriminatorName => JsonDiscriminatorPropertyName;
    }

    [TestFixture]
    public class StreamedWritePropertyTests
    {
        private static readonly char[] SafeChars =
            "abcXYZ019 _-.:@/\"\\\n\t\u00e9\u6f22".ToCharArray();

        private static readonly Gen<string> SafeStringGen =
            Gen.SelectMany(
                Gen.Choose(0, 10),
                len => Gen.ArrayOf(Gen.Elements(SafeChars), len),
                (_, chars) => new string(chars));

        private static readonly Gen<bool> BoolGen = Gen.Elements(true, false);

        private static readonly Gen<int> IntGen = Gen.Choose(-100000, 100000);

        private static readonly Gen<double> RatioGen = IntGen.Select(i => i / 8.0);

        private static readonly Gen<int[]> IntArrayGen =
            Gen.SelectMany(Gen.Choose(0, 4), len => Gen.ArrayOf(IntGen, len));

        private static readonly Gen<string[]> StringArrayGen =
            Gen.SelectMany(Gen.Choose(0, 3), len => Gen.ArrayOf(SafeStringGen, len));

        private static Arbitrary<T> ArbOf<T>(Gen<T> gen)
        {
            return Arb.From(gen);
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

        [Test]
        public void StreamedDiscriminatorWrite_RoundTripsArbitraryPayloadsAndNestedJson()
        {
            Gen<((string, string, int, bool, int[]), (string, bool, double, string[], bool))> gen =
                Gen.SelectMany(
                    Zip5(SafeStringGen, SafeStringGen, IntGen, BoolGen, IntArrayGen),
                    first => Gen.Select(
                        Zip5(SafeStringGen, BoolGen, RatioGen, StringArrayGen, BoolGen),
                        second => (first, second)));

            AssertProperty(Prop.ForAll(
                ArbOf(gen),
                (values) =>
                {
                    var ((name, description, count, active, valuesArray),
                        (childLabel, childFlag, ratio, items, addFirst)) = values;

                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<StreamedDiscriminatorBase>("Kind")
                        .RegisterSubtype<StreamedDiscriminatorSub>("sub")
                        .SerializeDiscriminatorProperty(addFirst)
                        .Build());

                    var original = new StreamedDiscriminatorSub
                    {
                        Kind = "ignored",
                        Name = name,
                        Description = description,
                        Count = count,
                        Active = active,
                        Values = valuesArray,
                        Child = new StreamedNestedPayload
                        {
                            Label = childLabel,
                            Flag = childFlag,
                            Ratio = ratio,
                            Items = items
                        }
                    };

                    string json = JsonSerializer.Serialize<StreamedDiscriminatorBase>(original, options);

                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        List<JsonProperty> properties = document.RootElement.EnumerateObject().ToList();
                        int discriminatorIndex = properties.FindIndex(p => p.Name == "Kind");
                        Assert.That(discriminatorIndex, Is.GreaterThanOrEqualTo(0), json);
                        Assert.That(properties.Count(p => p.Name == "Kind"), Is.EqualTo(1), json);
                        Assert.That(discriminatorIndex, Is.EqualTo(addFirst ? 0 : properties.Count - 1), json);
                        Assert.That(document.RootElement.GetProperty("Kind").GetString(), Is.EqualTo("sub"));

                        JsonElement child = document.RootElement.GetProperty("Child");
                        Assert.That(child.GetProperty("Label").GetString(), Is.EqualTo(childLabel));
                        Assert.That(child.GetProperty("Flag").GetBoolean(), Is.EqualTo(childFlag));
                        Assert.That(child.GetProperty("Ratio").GetDouble(), Is.EqualTo(ratio));
                    }

                    var back = (StreamedDiscriminatorSub)JsonSerializer.Deserialize<StreamedDiscriminatorBase>(json, options);
                    Assert.That(back.Kind, Is.EqualTo("sub"));
                    Assert.That(back.Name, Is.EqualTo(name));
                    Assert.That(back.Description, Is.EqualTo(description));
                    Assert.That(back.Count, Is.EqualTo(count));
                    Assert.That(back.Active, Is.EqualTo(active));
                    Assert.That(back.Values, Is.EqualTo(valuesArray));
                    Assert.That(back.Child.Label, Is.EqualTo(childLabel));
                    Assert.That(back.Child.Flag, Is.EqualTo(childFlag));
                    Assert.That(back.Child.Ratio, Is.EqualTo(ratio));
                    Assert.That(back.Child.Items, Is.EqualTo(items));
                }));
        }

        [Test]
        public void EscapedPropertyNames_ArePreservedByStreamedWrite()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<EscapedNameBase>("Kind")
                .RegisterSubtype<EscapedNameSub>("sub")
                .SerializeDiscriminatorProperty()
                .Build());

            var original = new EscapedNameSub
            {
                Name = "root",
                Special = "special",
                LeadingEscape = "leading",
                Nested = new EscapedNameNested { Inner = "inner", NestedKind = "nested-kind" }
            };

            string json = JsonSerializer.Serialize<EscapedNameBase>(original, options);

            using (JsonDocument document = JsonDocument.Parse(json))
            {
                JsonElement root = document.RootElement;
                Assert.That(root.GetProperty("Kind").GetString(), Is.EqualTo("sub"));
                Assert.That(root.GetProperty("Quoted\"Slash\\Line\nAccent\u00e9").GetString(), Is.EqualTo("special"));
                Assert.That(root.GetProperty("\"LeadingEscape").GetString(), Is.EqualTo("leading"));
                JsonElement nested = root.GetProperty("Nested");
                Assert.That(nested.GetProperty("Inner\"Name\\Path\n\u00e9").GetString(), Is.EqualTo("inner"));
                Assert.That(nested.GetProperty("Kind").GetString(), Is.EqualTo("nested-kind"));
            }

            var back = (EscapedNameSub)JsonSerializer.Deserialize<EscapedNameBase>(json, options);
            Assert.That(back.Special, Is.EqualTo("special"));
            Assert.That(back.LeadingEscape, Is.EqualTo("leading"));
            Assert.That(back.Nested.Inner, Is.EqualTo("inner"));
            Assert.That(back.Nested.NestedKind, Is.EqualTo("nested-kind"));
        }

        [Test]
        public void DiscriminatorCollisionWithNestedPayload_IsSkipped()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<CollisionBase>("Kind")
                .RegisterSubtype<CollisionSub>("obj")
                .SerializeDiscriminatorProperty()
                .Build());

            var original = new CollisionSub
            {
                Name = "name",
                KindPayload = new Dictionary<string, object>
                {
                    ["Nested"] = new Dictionary<string, object> { ["Value"] = 42 },
                    ["List"] = new object[] { 1, "two", false }
                },
                Tags = ["a", "b"]
            };

            string json = JsonSerializer.Serialize<CollisionBase>(original, options);

            using (JsonDocument document = JsonDocument.Parse(json))
            {
                JsonElement root = document.RootElement;
                Assert.That(root.GetProperty("Kind").ValueKind, Is.EqualTo(JsonValueKind.String));
                Assert.That(root.GetProperty("Kind").GetString(), Is.EqualTo("obj"));
                Assert.That(root.TryGetProperty("Nested", out _), Is.False, json);
                Assert.That(root.TryGetProperty("List", out _), Is.False, json);
                Assert.That(root.GetProperty("Tags").EnumerateArray().Select(e => e.GetString()),
                    Is.EqualTo(new[] { "a", "b" }));
            }

            var back = (CollisionSub)JsonSerializer.Deserialize<CollisionBase>(json, options);
            Assert.That(back.Name, Is.EqualTo("name"));
            Assert.That(back.Tags, Is.EqualTo(new[] { "a", "b" }));
        }

        [Test]
        public void DeclaredPropertyType_AppliesPolymorphicConverterInBaseWriter()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip5(SafeStringGen, SafeStringGen, SafeStringGen, IntGen, IntGen)),
                (values) =>
                {
                    var (outerName, childName, extraText, childExtra, listExtra) = values;
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<DeclaredOuter>("Kind")
                        .RegisterSubtype<DeclaredOuter>("outer")
                        .SerializeDiscriminatorProperty()
                        .Build());
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<DeclaredInnerBase>("Kind")
                        .RegisterSubtype<DeclaredInnerSub>("inner")
                        .SerializeDiscriminatorProperty()
                        .Build());

                    var original = new DeclaredOuter
                    {
                        Name = outerName,
                        Child = new DeclaredInnerSub { Name = childName, Extra = childExtra },
                        Children =
                        [
                            new DeclaredInnerSub { Name = childName + extraText, Extra = listExtra }
                        ]
                    };

                    string json = JsonSerializer.Serialize(original, options);

                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        JsonElement root = document.RootElement;
                        Assert.That(root.GetProperty("Kind").GetString(), Is.EqualTo("outer"));
                        JsonElement child = root.GetProperty("Child");
                        Assert.That(child.GetProperty("Kind").GetString(), Is.EqualTo("inner"), json);
                        Assert.That(child.GetProperty("Name").GetString(), Is.EqualTo(childName));
                        Assert.That(child.GetProperty("Extra").GetInt32(), Is.EqualTo(childExtra));
                        JsonElement first = root.GetProperty("Children")[0];
                        Assert.That(first.GetProperty("Kind").GetString(), Is.EqualTo("inner"), json);
                        Assert.That(first.GetProperty("Extra").GetInt32(), Is.EqualTo(listExtra));
                    }

                    var back = JsonSerializer.Deserialize<DeclaredOuter>(json, options);
                    Assert.That(back.Name, Is.EqualTo(outerName));
                    Assert.That(back.Child, Is.InstanceOf<DeclaredInnerSub>());
                    Assert.That(back.Child.Name, Is.EqualTo(childName));
                    Assert.That(((DeclaredInnerSub)back.Child).Extra, Is.EqualTo(childExtra));
                    Assert.That(back.Children[0], Is.InstanceOf<DeclaredInnerSub>());
                    Assert.That(((DeclaredInnerSub)back.Children[0]).Extra, Is.EqualTo(listExtra));
                }));
        }

        [Test]
        public void ProtectedDiscriminatorName_IsAvailableToSubclasses()
        {
            Assert.That(new DerivedJsonSubtypes("Kind").DiscriminatorName, Is.EqualTo("Kind"));
        }

        [Test]
        public void RegisterDynamicSubtype_RejectsDerivedDiscriminatorKeyType()
        {
            var converter = (JsonSubtypes<RawUtf8NameBase>)JsonSubtypesConverterBuilder
                .Of<RawUtf8NameBase>("Kind")
                .Build();
            converter.RegisterDynamicSubtype(new DiscriminatorKeyBase(), typeof(RawUtf8NameSub));

            Assert.Throws<ArgumentException>(() =>
                converter.RegisterDynamicSubtype(new DiscriminatorKeyDerived(), typeof(RawUtf8NameSub)));
        }

        [Test]
        public void RawUtf8PropertyNames_ArePreservedByStreamedWrite()
        {
            var options = new JsonSerializerOptions
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<RawUtf8NameBase>("Kind")
                .RegisterSubtype<RawUtf8NameSub>("sub")
                .SerializeDiscriminatorProperty()
                .Build());

            var original = new RawUtf8NameSub
            {
                Name = "root",
                Value = "valeur",
                Nested = new RawUtf8Nested { Value = "nested" }
            };

            string json = JsonSerializer.Serialize<RawUtf8NameBase>(original, options);

            using (JsonDocument document = JsonDocument.Parse(json))
            {
                Assert.That(document.RootElement.GetProperty("Kind").GetString(), Is.EqualTo("sub"));
                Assert.That(document.RootElement.GetProperty("PropriétéÉté").GetString(), Is.EqualTo("valeur"));
                Assert.That(document.RootElement.GetProperty("Nested").GetProperty("ValeurÉté").GetString(),
                    Is.EqualTo("nested"));
            }

            var back = (RawUtf8NameSub)JsonSerializer.Deserialize<RawUtf8NameBase>(json, options);
            Assert.That(back.Value, Is.EqualTo("valeur"));
            Assert.That(back.Nested.Value, Is.EqualTo("nested"));
        }

        [Test]
        public void RegisterDynamicSubtype_MixedKeyTypesThrowsWithMessage()
        {
            var converter = (JsonSubtypes<EscapedNameBase>)JsonSubtypesConverterBuilder
                .Of<EscapedNameBase>("Kind")
                .Build();
            converter.RegisterDynamicSubtype("sub", typeof(EscapedNameSub));

            var exception = Assert.Throws<ArgumentException>(() =>
                converter.RegisterDynamicSubtype(1, typeof(EscapedNameSub)));

            Assert.That(exception.Message, Does.Contain("Int32"));
            Assert.That(exception.Message, Does.Contain("String"));
        }
    }
}
