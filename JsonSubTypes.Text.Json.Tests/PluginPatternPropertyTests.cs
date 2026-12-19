using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using JsonSubTypes.Text.Json;
using JsonSubTypes.Text.Json.Tests.Plugin;
using JsonSubTypes.Text.Json.Tests.Shared;
using NUnit.Framework;

namespace JsonSubTypes.Tests.PropertyBased
{
    public class DynamicPropBase
    {
        public string Kind { get; set; }
        public string Tag { get; set; }
    }

    public sealed class DynamicPropText : DynamicPropBase
    {
        public string Text { get; set; }
    }

    public sealed class DynamicPropNumber : DynamicPropBase
    {
        public int Number { get; set; }
    }

    [TestFixture]
    public class PluginPatternPropertyTests
    {
        private static readonly char[] SafeChars =
            "abcXYZ019 _-.:@/\"\\\n\t\u00e9\u6f22".ToCharArray();

        private static readonly Gen<string> SafeStringGen =
            Gen.SelectMany(
                Gen.Choose(0, 10),
                len => Gen.ArrayOf(Gen.Elements(SafeChars), len),
                (_, chars) => new string(chars));

        private static readonly Gen<bool> BoolGen = Gen.Elements(true, false);

        private static Arbitrary<T> ArbOf<T>(Gen<T> gen)
        {
            return Arb.From(gen);
        }

        private static Gen<(T1, T2)> Zip2<T1, T2>(Gen<T1> g1, Gen<T2> g2)
        {
            return Gen.SelectMany(g1, a => Gen.Select(g2, b => (a, b)));
        }

        private static Gen<(T1, T2, T3)> Zip3<T1, T2, T3>(Gen<T1> g1, Gen<T2> g2, Gen<T3> g3)
        {
            return Gen.SelectMany(g1, a => Gen.SelectMany(g2, b => Gen.Select(g3, c => (a, b, c))));
        }

        private static Gen<(T1, T2, T3, T4)> Zip4<T1, T2, T3, T4>(
            Gen<T1> g1, Gen<T2> g2, Gen<T3> g3, Gen<T4> g4)
        {
            return Gen.SelectMany(
                g1,
                a => Gen.SelectMany(
                    g2,
                    b => Gen.SelectMany(g3, c => Gen.Select(g4, d => (a, b, c, d)))));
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
        public void DynamicSubtypes_RoundTripArbitraryDiscriminatorsAndPayloads()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip5(SafeStringGen, SafeStringGen, SafeStringGen, BoolGen, BoolGen)),
                (values) =>
                {
                    var (suffix, tag, text, isText, addFirst) = values;
                    string discText = "D" + suffix;
                    string discNumber = "N" + suffix;

                    var converter = (JsonSubtypes<DynamicPropBase>)JsonSubtypesConverterBuilder
                        .Of<DynamicPropBase>("Kind")
                        .SerializeDiscriminatorProperty(addFirst)
                        .Build();
                    converter.RegisterDynamicSubtype(discText, typeof(DynamicPropText));
                    converter.RegisterDynamicSubtype(discNumber, typeof(DynamicPropNumber));

                    var options = new JsonSerializerOptions();
                    options.Converters.Add(converter);

                    DynamicPropBase original = isText
                        ? new DynamicPropText { Tag = tag, Text = text }
                        : new DynamicPropNumber { Tag = tag, Number = text.Length };

                    string json = JsonSerializer.Serialize(original, options);

                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        List<JsonProperty> properties = document.RootElement.EnumerateObject().ToList();
                        int discriminatorIndex = properties.FindIndex(p => p.Name == "Kind");
                        Assert.That(discriminatorIndex, Is.GreaterThanOrEqualTo(0), json);
                        Assert.That(properties.Count(p => p.Name == "Kind"), Is.EqualTo(1), json);
                        Assert.That(discriminatorIndex, Is.EqualTo(addFirst ? 0 : properties.Count - 1), json);
                        Assert.That(
                            properties[discriminatorIndex].Value.GetString(),
                            Is.EqualTo(isText ? discText : discNumber));
                    }

                    DynamicPropBase back = JsonSerializer.Deserialize<DynamicPropBase>(json, options);
                    Assert.That(back.GetType(), Is.EqualTo(original.GetType()));
                    Assert.That(back.Tag, Is.EqualTo(tag));
                    Assert.That(back.Kind, Is.EqualTo(isText ? discText : discNumber));
                    if (isText)
                    {
                        Assert.That(((DynamicPropText)back).Text, Is.EqualTo(text));
                    }
                    else
                    {
                        Assert.That(((DynamicPropNumber)back).Number, Is.EqualTo(text.Length));
                    }
                }));
        }

        [Test]
        public void RegisteredPluginSubtype_RoundTripsArbitraryPayloadAndWritesDiscriminator()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip2(BoolGen, BoolGen)),
                (values) =>
                {
                    var (canBark, addFirst) = values;
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<SelfDeclaredBase>("Kind")
                        .RegisterSubtypeAssembly(typeof(SelfDeclaredDog).Assembly)
                        .SerializeDiscriminatorProperty(addFirst)
                        .Build());

                    var original = new SelfDeclaredDog { Kind = "ignored", CanBark = canBark };
                    string json = JsonSerializer.Serialize<SelfDeclaredBase>(original, options);

                    using (JsonDocument document = JsonDocument.Parse(json))
                    {
                        List<JsonProperty> properties = document.RootElement.EnumerateObject().ToList();
                        int discriminatorIndex = properties.FindIndex(p => p.Name == "Kind");
                        Assert.That(discriminatorIndex, Is.EqualTo(addFirst ? 0 : properties.Count - 1), json);
                        Assert.That(properties.Count(p => p.Name == "Kind"), Is.EqualTo(1), json);
                        Assert.That(properties[discriminatorIndex].Value.GetString(), Is.EqualTo("Dog"));
                    }

                    var back = (SelfDeclaredDog)JsonSerializer.Deserialize<SelfDeclaredBase>(json, options);
                    Assert.That(back.CanBark, Is.EqualTo(canBark));
                    Assert.That(back.Kind, Is.EqualTo("Dog"));
                }));
        }

        [Test]
        public void RegisteredPluginSubtypeByName_ResolvesArbitraryPayload()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip2(SafeStringGen, BoolGen)),
                (values) =>
                {
                    var (name, canBark) = values;
                    var options = new JsonSerializerOptions();
#pragma warning disable CS0618
                    options.Converters.Add(JsonSubtypesConverterBuilder
                        .Of<SelfDeclaredNameOnlyBase>("Kind")
                        .RegisterSubtypeAssembly(typeof(SelfDeclaredNameOnlyDog).Assembly)
                        .AllowUnsafeNameBasedResolution()
                        .Build());
#pragma warning restore CS0618

                    string json = JsonSerializer.Serialize(new Dictionary<string, object>
                    {
                        ["Kind"] = typeof(SelfDeclaredNameOnlyDog).FullName!,
                        ["Name"] = name,
                        ["CanBark"] = canBark
                    }, options);

                    var result = JsonSerializer.Deserialize<SelfDeclaredNameOnlyBase>(json, options);

                    Assert.That(result, Is.InstanceOf<SelfDeclaredNameOnlyDog>());
                    var dog = (SelfDeclaredNameOnlyDog)result!;
                    Assert.That(dog.Name, Is.EqualTo(name));
                    Assert.That(dog.CanBark, Is.EqualTo(canBark));
                }));
        }

        [Test]
        public void OtherAssemblyAttributeByName_ResolvesArbitraryPayload()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(BoolGen),
                (canBark) =>
                {
                    _ = typeof(PluginDog);
                    string json = "{\"Kind\":\"" + typeof(PluginDog).FullName + "\",\"CanBark\":" +
                                  (canBark ? "true" : "false") + "}";

                    var result = JsonSerializer.Deserialize<SharedAnimal>(json);

                    Assert.That(result, Is.InstanceOf<PluginDog>());
                    Assert.That(((PluginDog)result!).CanBark, Is.EqualTo(canBark));
                }));
        }

        [Test]
        public void PluginSubtypeByPropertyPresence_RoundTripsArbitraryStrings()
        {
            AssertProperty(Prop.ForAll(
                ArbOf(Zip2(SafeStringGen, SafeStringGen)),
                (values) =>
                {
                    var (firstName, jobTitle) = values;
                    var options = new JsonSerializerOptions();
                    options.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                        .Of<SelfDeclaredEmployeeBase>()
                        .RegisterSubtypeAssembly(typeof(SelfDeclaredEmployee).Assembly)
                        .Build());

                    var original = new SelfDeclaredEmployee { FirstName = firstName, JobTitle = jobTitle };
                    string json = JsonSerializer.Serialize<SelfDeclaredEmployeeBase>(original, options);

                    var result = (SelfDeclaredEmployee)JsonSerializer.Deserialize<SelfDeclaredEmployeeBase>(json, options);

                    Assert.That(result.FirstName, Is.EqualTo(firstName));
                    Assert.That(result.JobTitle, Is.EqualTo(jobTitle));
                }));
        }
    }
}
