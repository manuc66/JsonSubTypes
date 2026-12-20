using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonSubTypes.Text.Json;
using NUnit.Framework;

namespace JsonSubTypes.Tests.EdgeCases
{
    public class ModelWithOneArgCustomConverter
    {
        public int Value { get; set; }
    }

    public sealed class OneArgModelPlusOneConverter : JsonConverter<ModelWithOneArgCustomConverterAttributed>
    {
        public override ModelWithOneArgCustomConverterAttributed Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return new ModelWithOneArgCustomConverterAttributed { Value = reader.GetInt32() - 1 };
        }

        public override void Write(Utf8JsonWriter writer, ModelWithOneArgCustomConverterAttributed value, JsonSerializerOptions options)
        {
            writer.WriteNumberValue(value.Value + 1);
        }
    }

    [JsonSubTypeConverter(typeof(OneArgModelPlusOneConverter))]
    public class ModelWithOneArgCustomConverterAttributed
    {
        public int Value { get; set; }
    }

    public class ModelWithTwoArgCustomConverter
    {
        public int Value { get; set; }
    }

    public sealed class TwoArgModelPlusOneConverter : JsonConverter<ModelWithTwoArgCustomConverterAttributed>
    {
        public override ModelWithTwoArgCustomConverterAttributed Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return new ModelWithTwoArgCustomConverterAttributed { Value = reader.GetInt32() - 1 };
        }

        public override void Write(Utf8JsonWriter writer, ModelWithTwoArgCustomConverterAttributed value, JsonSerializerOptions options)
        {
            writer.WriteNumberValue(value.Value + 1);
        }
    }

    [JsonSubTypeConverter(typeof(TwoArgModelPlusOneConverter), "Kind")]
    public class ModelWithTwoArgCustomConverterAttributed
    {
        public int Value { get; set; }
    }

    [JsonSubTypeConverter(typeof(JsonSubtypes<ExplicitGenericBase>), "Kind")]
    [KnownSubType(typeof(ExplicitGenericSub), "sub")]
    public class ExplicitGenericBase
    {
        public string Kind { get; set; }
    }

    public sealed class ExplicitGenericSub : ExplicitGenericBase
    {
        public int Number { get; set; }
    }

    [JsonSubTypeConverter("Kind")]
    [KnownSubType(typeof(OrderedSub), "sub")]
    public class OrderedBase
    {
        public string Name { get; set; }
    }

    public sealed class SpyBaseConverter : JsonConverter<SpyBase>
    {
        public override SpyBase Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            reader.Skip();
            return new SpyBase { Value = 1 };
        }

        public override void Write(Utf8JsonWriter writer, SpyBase value, JsonSerializerOptions options)
        {
            writer.WriteStringValue("spy:" + value.Value);
        }
    }

    public sealed class SpySubTypeConverterAttribute : JsonSubTypeConverterAttribute
    {
        public SpySubTypeConverterAttribute() : base(typeof(JsonSubtypes<SpyBase>))
        {
        }

        public override JsonConverter CreateConverter(Type typeToConvert)
        {
            return new SpyBaseConverter();
        }
    }

    [SpySubTypeConverter]
    public class SpyBase
    {
        public int Value { get; set; }
    }

    public sealed class OrderedSub : OrderedBase
    {
        public int Value { get; set; }
    }

    public class UnsafeDefaultBase
    {
        public string Kind { get; set; }
    }

    public sealed class UnsafeDefaultSub : UnsafeDefaultBase
    {
    }

    public class BaseWriterModel
    {
        public string PlainName { get; set; }

        [JsonPropertyName("ExactName")]
        public string CustomName { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public string NeverIgnored { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string NullIgnored { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int DefaultIgnored { get; set; }

        [JsonIgnore]
        public string AlwaysIgnored { get; set; }

        public string WriteOnly
        {
            set => _ = value;
        }
    }

    public class CustomNamedWriterModel
    {
        public string PlainName { get; set; }

        [JsonPropertyName("ExactName")]
        public string CustomName { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public string NeverIgnored { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string NullIgnored { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int DefaultIgnored { get; set; }

        [JsonIgnore]
        public string AlwaysIgnored { get; set; }

        public string WriteOnly
        {
            set => _ = value;
        }
    }

    public class BaseWriterSub : BaseWriterModel
    {
        public int Extra { get; set; }
    }

    public class ReaderModel
    {
        public string PlainName { get; set; }

        [JsonPropertyName("ExactName")]
        public string CustomName { get; set; }

        [JsonIgnore]
        public string AlwaysIgnored { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string ReadableNullIgnore { get; set; }
    }

    public class IndexerModel
    {
        public string Name { get; set; }

        public string this[int index]
        {
            get => "index-" + index;
            set { }
        }
    }

    [FallbackSubType(typeof(AttrFallbackChoice))]
    public class BuilderVsAttributeFallbackBase
    {
        public string Kind { get; set; }
    }

    public sealed class AttrFallbackChoice : BuilderVsAttributeFallbackBase
    {
    }

    public sealed class BuilderFallbackChoice : BuilderVsAttributeFallbackBase
    {
    }

    [KnownSubTypeWithProperty(typeof(PresenceDefaultCtorSub), "Job")]
    public class PresenceDefaultCtorBase
    {
        public string Name { get; set; }
    }

    public sealed class PresenceDefaultCtorSub : PresenceDefaultCtorBase
    {
        public string Job { get; set; }
    }

    [JsonSubTypeConverter(typeof(JsonSubtypes<ArrayElement>), "Kind")]
    [KnownSubType(typeof(ArrayElementA), "a")]
    [KnownSubType(typeof(ArrayElementB), "b")]
    public class ArrayElement
    {
        public string Name { get; set; }
    }

    public sealed class ArrayElementA : ArrayElement
    {
        public int Alpha { get; set; }
    }

    public sealed class ArrayElementB : ArrayElement
    {
        public bool Beta { get; set; }
    }

    public class DiscriminatorPathBase
    {
        public string Kind { get; set; }
    }

    public sealed class DiscriminatorPathSub : DiscriminatorPathBase
    {
        public string Value { get; set; }
    }

    public class KeyedBase
    {
        public string Name { get; set; }
    }

    public sealed class KeyedSubA : KeyedBase
    {
        public string Job { get; set; }
    }

    public sealed class KeyedSubB : KeyedBase
    {
        public string Skill { get; set; }
    }

    public class MultiLevelA
    {
        public string Kind { get; set; }
    }

    public class MultiLevelB : MultiLevelA
    {
        public string KindB { get; set; }
    }

    public class MultiLevelC : MultiLevelB
    {
        public string KindC { get; set; }
    }

    public sealed class MultiLevelD : MultiLevelC
    {
        public int Leaf { get; set; }
    }

    public class MultiCallbackA
    {
        public string Kind { get; set; }
    }

    public class MultiCallbackB : MultiCallbackA
    {
        public string KindB { get; set; }
    }

    public class MultiCallbackC : MultiCallbackB
    {
        public string KindC { get; set; }
    }

    public sealed class MultiCallbackD : MultiCallbackC
    {
        public int Leaf { get; set; }
    }

    [JsonSubTypeConverter("a")]
    [KnownSubType(typeof(AttrLevelB), "b")]
    public class AttrLevelA
    {
        public string Kind { get; set; }
    }

    [JsonSubTypeConverter("b")]
    [KnownSubType(typeof(AttrLevelC), "c")]
    public class AttrLevelB : AttrLevelA
    {
        public string KindB { get; set; }
    }

    [JsonSubTypeConverter("c")]
    [KnownSubType(typeof(AttrLevelD), "d")]
    public class AttrLevelC : AttrLevelB
    {
        public string KindC { get; set; }
    }

    public sealed class AttrLevelD : AttrLevelC
    {
        public int Leaf { get; set; }
    }

    [JsonSubTypeConverter("Kind")]
    [KnownSubType(typeof(CycleB), "b")]
    public class CycleA
    {
        public string Kind { get; set; }
    }

    [JsonSubTypeConverter("KindB")]
    [KnownSubType(typeof(CycleC), "c")]
    public class CycleB : CycleA
    {
        public string KindB { get; set; }
    }

    [JsonSubTypeConverter("KindC")]
    [KnownSubType(typeof(CycleA), "a")]
    public class CycleC : CycleB
    {
        public string KindC { get; set; }
    }

    public class CallbackRoot
    {
        public string Kind { get; set; }
    }

    public class CallbackMid : CallbackRoot
    {
        public string MidKind { get; set; }
    }

    public sealed class CallbackLeaf : CallbackMid
    {
    }

    public sealed class CallbackFallback : CallbackMid
    {
    }

    [FallbackSubType(typeof(FallbackParent))]
    public class FallbackParent
    {
        public string Name { get; set; }
    }

    [JsonSubTypeConverter("Kind")]
    [KnownSubType(typeof(FallbackDerivedChild), "child")]
    public class FallbackDerived : FallbackParent
    {
        public int Number { get; set; }
    }

    public sealed class FallbackDerivedChild : FallbackDerived
    {
    }

    [FallbackSubType(typeof(ResolverAttributeFallback))]
    public class ResolverAttributeParent
    {
        public string Name { get; set; }
    }

    public class ResolverAttributeFallback : ResolverAttributeParent
    {
    }

    public sealed class ResolverDerivedWithOwnChild : ResolverAttributeParent
    {
    }

    public class ResolverDerivedForAttrInheritance : ResolverAttributeParent
    {
    }

    public sealed class ResolverDerivedChildForInherit : ResolverDerivedForAttrInheritance
    {
    }

    [KnownSubType(typeof(KnownSubtypeChild), "child")]
    public class KnownSubtypeParent
    {
    }

    public sealed class KnownSubtypeChild : KnownSubtypeParent
    {
    }

    public sealed class KnownSubtypeParentDerived : KnownSubtypeParent
    {
    }

    public class NullDiscriminatorBase
    {
        public string Kind { get; set; }
    }

    public sealed class NullDiscriminatorSub : NullDiscriminatorBase
    {
        public int Value { get; set; }
    }

    public sealed class OtherNullDiscriminatorSub : NullDiscriminatorBase
    {
    }

    [TestFixture]
    [NonParallelizable]
    public class EdgeCaseMutationTests
    {
        private static JsonSerializerOptions OptionsWithConverter(JsonConverter converter)
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(converter);
            return options;
        }

        [Test]
        public void NonJsonSubtypesConverterAttribute_IsApplied_ThroughBothConstructors()
        {
            Assert.That(
                JsonSerializer.Serialize(new ModelWithOneArgCustomConverterAttributed { Value = 10 }),
                Is.EqualTo("11"));
            Assert.That(
                JsonSerializer.Deserialize<ModelWithOneArgCustomConverterAttributed>("11").Value,
                Is.EqualTo(10));

            Assert.That(
                JsonSerializer.Serialize(new ModelWithTwoArgCustomConverterAttributed { Value = 20 }),
                Is.EqualTo("21"));
            Assert.That(
                JsonSerializer.Deserialize<ModelWithTwoArgCustomConverterAttributed>("21").Value,
                Is.EqualTo(20));
        }

        [Test]
        public void CreateConverter_HonorsCustomGenericAndClosedConverterTypes()
        {
            var oneArg = new JsonSubTypeConverterAttribute(typeof(OneArgModelPlusOneConverter));
            Assert.That(
                oneArg.CreateConverter(typeof(ModelWithOneArgCustomConverterAttributed)),
                Is.InstanceOf<OneArgModelPlusOneConverter>());

            var twoArg = new JsonSubTypeConverterAttribute(typeof(TwoArgModelPlusOneConverter), "Kind");
            Assert.That(
                twoArg.CreateConverter(typeof(ModelWithTwoArgCustomConverterAttributed)),
                Is.InstanceOf<TwoArgModelPlusOneConverter>());

            var openGeneric = new JsonSubTypeConverterAttribute(typeof(JsonSubtypes<>));
            JsonConverter openConverter = openGeneric.CreateConverter(typeof(OrderedBase));
            Assert.That(openConverter, Is.InstanceOf<JsonSubtypes<OrderedBase>>());

            var closedOneArg = new JsonSubTypeConverterAttribute(typeof(JsonSubtypes<ExplicitGenericBase>));
            JsonConverter oneArgClosedConverter = closedOneArg.CreateConverter(typeof(ExplicitGenericSub));
            Assert.That(oneArgClosedConverter, Is.InstanceOf<JsonSubtypes<ExplicitGenericBase>>());
            Assert.That(oneArgClosedConverter.CanConvert(typeof(ExplicitGenericBase)), Is.True);

            var closedGeneric = new JsonSubTypeConverterAttribute(
                typeof(JsonSubtypes<ExplicitGenericBase>), "Kind");
            JsonConverter closedConverter = closedGeneric.CreateConverter(typeof(ExplicitGenericSub));
            Assert.That(closedConverter, Is.InstanceOf<JsonSubtypes<ExplicitGenericBase>>());
            Assert.That(closedConverter.CanConvert(typeof(ExplicitGenericBase)), Is.True);
            Assert.That(closedConverter.CanConvert(typeof(ExplicitGenericSub)), Is.False);
        }

        [Test]
        public void ExplicitGenericConverterAttribute_WorksForDerivedType()
        {
            var result = JsonSerializer.Deserialize<ExplicitGenericBase>("{\"Kind\":\"sub\",\"Number\":7}");

            Assert.That(result, Is.InstanceOf<ExplicitGenericSub>());
            Assert.That(((ExplicitGenericSub)result).Number, Is.EqualTo(7));

            string json = JsonSerializer.Serialize<ExplicitGenericBase>(
                new ExplicitGenericSub { Kind = "sub", Number = 7 });
            Assert.That(json, Does.StartWith("{\"Kind\":\"sub\","));
        }

        [Test]
        public void AttributeConverter_WritesDiscriminatorFirstByDefault()
        {
            string json = JsonSerializer.Serialize<OrderedBase>(new OrderedSub { Name = "n", Value = 3 });

            Assert.That(json, Does.StartWith("{\"Kind\":\"sub\","));
        }

        [Test]
        public void SubclassedJsonSubTypeConverterAttribute_UsesOverriddenCreateConverter()
        {
            Assert.That(JsonSerializer.Serialize(new SpyBase { Value = 5 }), Is.EqualTo("\"spy:5\""));
            Assert.That(JsonSerializer.Deserialize<SpyBase>("\"anything\"").Value, Is.EqualTo(1));
        }

        [Test]
        public void StringConstructor_DoesNotEnableNameBasedResolution()
        {
            var options = OptionsWithConverter(new JsonSubtypes<UnsafeDefaultBase>("Kind"));
            string json = "{\"Kind\":\"" + typeof(UnsafeDefaultSub).FullName + "\"}";

            UnsafeDefaultBase result = JsonSerializer.Deserialize<UnsafeDefaultBase>(json, options);

            Assert.That(result, Is.TypeOf<UnsafeDefaultBase>());
        }

        [Test]
        public void WriteNull_WritesNullToken()
        {
            var converter = new JsonSubtypes<OrderedBase>("Kind");
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream))
            {
                converter.Write(writer, null, new JsonSerializerOptions());
                writer.Flush();
            }

            Assert.That(Encoding.UTF8.GetString(stream.ToArray()), Is.EqualTo("null"));
        }

        [Test]
        public void BaseWriter_UsesCustomPropertyNamesNamingPolicyAndIgnoreConditions()
        {
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<CustomNamedWriterModel>("Kind")
                .RegisterSubtype<CustomNamedWriterModel>("base")
                .SerializeDiscriminatorProperty()
                .Build());

            string json = JsonSerializer.Serialize(new CustomNamedWriterModel
            {
                PlainName = "plain",
                CustomName = "custom",
                NeverIgnored = null,
                NullIgnored = null,
                DefaultIgnored = 0,
                AlwaysIgnored = "secret",
                WriteOnly = "written"
            }, options);

            using (JsonDocument document = JsonDocument.Parse(json))
            {
                JsonProperty[] properties = document.RootElement.EnumerateObject().ToArray();
                Assert.That(properties.Select(p => p.Name), Is.EquivalentTo(new[]
                {
                    "kind", "plainName", "ExactName", "neverIgnored"
                }));
                Assert.That(document.RootElement.GetProperty("kind").GetString(), Is.EqualTo("base"));
                Assert.That(document.RootElement.GetProperty("plainName").GetString(), Is.EqualTo("plain"));
                Assert.That(document.RootElement.GetProperty("ExactName").GetString(), Is.EqualTo("custom"));
                Assert.That(document.RootElement.GetProperty("neverIgnored").ValueKind, Is.EqualTo(JsonValueKind.Null));
            }

            Assert.That(json, Does.Not.Contain("secret"));
            Assert.That(json, Does.Not.Contain("written"));
            Assert.That(json, Does.Not.Contain("NullIgnored"));
            Assert.That(json, Does.Not.Contain("DefaultIgnored"));
        }

        [Test]
        public void BaseWriter_DefaultIgnoreConditionWhenWritingDefault_DropsDefaultValues()
        {
            var options = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<BaseWriterModel>("Kind")
                .RegisterSubtype<BaseWriterModel>("base")
                .SerializeDiscriminatorProperty()
                .Build());

            string json = JsonSerializer.Serialize(new BaseWriterModel
            {
                PlainName = null,
                CustomName = null,
                NeverIgnored = null,
                NullIgnored = "kept",
                DefaultIgnored = 0,
                AlwaysIgnored = "secret"
            }, options);

            using JsonDocument document = JsonDocument.Parse(json);
            Assert.That(document.RootElement.TryGetProperty("DefaultIgnored", out _), Is.False);
            Assert.That(document.RootElement.TryGetProperty("PlainName", out _), Is.False);
            Assert.That(document.RootElement.GetProperty("NeverIgnored").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(document.RootElement.GetProperty("NullIgnored").GetString(), Is.EqualTo("kept"));
        }

        [Test]
        public void BaseWriter_JsonIgnoreNever_ReturnsFalseForAllConditions()
        {
            var options = new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault
            };
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<BaseWriterModel>("Kind")
                .RegisterSubtype<BaseWriterModel>("base")
                .SerializeDiscriminatorProperty()
                .Build());

            string json = JsonSerializer.Serialize(new BaseWriterModel
            {
                NeverIgnored = "included",
                DefaultIgnored = 12
            }, options);

            using JsonDocument document = JsonDocument.Parse(json);
            Assert.That(document.RootElement.GetProperty("NeverIgnored").GetString(), Is.EqualTo("included"));
            Assert.That(document.RootElement.GetProperty("DefaultIgnored").GetInt32(), Is.EqualTo(12));
        }

        [Test]
        public void BaseReader_HonorsNamingPolicyCustomNamesAndJsonIgnoreConditions()
        {
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = false
            };
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ReaderModel>("Kind")
                .Build());

            ReaderModel result = JsonSerializer.Deserialize<ReaderModel>(
                "{\"plainName\":\"p\",\"ExactName\":\"c\",\"AlwaysIgnored\":\"no\",\"readableNullIgnore\":\"yes\"}",
                options);

            Assert.That(result.PlainName, Is.EqualTo("p"));
            Assert.That(result.CustomName, Is.EqualTo("c"));
            Assert.That(result.AlwaysIgnored, Is.Null);
            Assert.That(result.ReadableNullIgnore, Is.EqualTo("yes"));

            // With a naming policy, the CLR name without conversion is not matched.
            ReaderModel originalNameOnly = JsonSerializer.Deserialize<ReaderModel>(
                "{\"PlainName\":\"ignored\",\"ExactName\":\"c\"}",
                options);
            Assert.That(originalNameOnly.PlainName, Is.Null);
            Assert.That(originalNameOnly.CustomName, Is.EqualTo("c"));
        }

        [Test]
        public void BaseWriterAndReader_IgnoreIndexers()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<IndexerModel>("Kind")
                .RegisterSubtype<IndexerModel>("base")
                .SerializeDiscriminatorProperty()
                .Build());

            string json = JsonSerializer.Serialize(new IndexerModel { Name = "n" }, options);
            Assert.That(json, Is.EqualTo("{\"Kind\":\"base\",\"Name\":\"n\"}"));

            IndexerModel result = JsonSerializer.Deserialize<IndexerModel>(
                "{\"Kind\":\"base\",\"Name\":\"back\",\"Item\":\"ignored\"}",
                options);
            Assert.That(result.Name, Is.EqualTo("back"));
        }

        [Test]
        public void DefaultConstructor_ResolvesByPropertyPresenceAttributes()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(new JsonSubtypes<PresenceDefaultCtorBase>());

            PresenceDefaultCtorBase result = JsonSerializer.Deserialize<PresenceDefaultCtorBase>(
                "{\"Job\":\"dev\",\"Name\":\"n\"}",
                options);

            Assert.That(result, Is.TypeOf<PresenceDefaultCtorSub>());
            Assert.That(((PresenceDefaultCtorSub)result).Job, Is.EqualTo("dev"));
        }

        [Test]
        public void CollectionConverter_ReadsArraysListsEnumerablesAndNestedArrays()
        {
            JsonSerializerOptions ListOptions() =>
                OptionsWithConverter(JsonSubtypesConverterBuilder.Of<List<ArrayElement>>("Kind").Build());
            JsonSerializerOptions ArrayOptions() =>
                OptionsWithConverter(JsonSubtypesConverterBuilder.Of<ArrayElement[]>("Kind").Build());
            JsonSerializerOptions EnumerableOptions() =>
                OptionsWithConverter(JsonSubtypesConverterBuilder.Of<IEnumerable<ArrayElement>>("Kind").Build());
            JsonSerializerOptions NestedArrayOptions() =>
                OptionsWithConverter(JsonSubtypesConverterBuilder.Of<ArrayElement[][]>("Kind").Build());

            const string json = "[" +
                                "{\"Kind\":\"a\",\"Name\":\"one\",\"Alpha\":1}," +
                                "{\"Kind\":\"b\",\"Name\":\"two\",\"Beta\":true}," +
                                "null" +
                                "]";

            List<ArrayElement> list = JsonSerializer.Deserialize<List<ArrayElement>>(json, ListOptions());
            Assert.That(list.Count, Is.EqualTo(3));
            Assert.That(list[0], Is.TypeOf<ArrayElementA>());
            Assert.That(((ArrayElementA)list[0]).Alpha, Is.EqualTo(1));
            Assert.That(list[1], Is.TypeOf<ArrayElementB>());
            Assert.That(((ArrayElementB)list[1]).Beta, Is.True);
            Assert.That(list[2], Is.Null);

            ArrayElement[] array = JsonSerializer.Deserialize<ArrayElement[]>(json, ArrayOptions());
            Assert.That(array.Length, Is.EqualTo(3));
            Assert.That(array[0], Is.TypeOf<ArrayElementA>());
            Assert.That(array[1], Is.TypeOf<ArrayElementB>());
            Assert.That(array[2], Is.Null);

            IEnumerable<ArrayElement> enumerable =
                JsonSerializer.Deserialize<IEnumerable<ArrayElement>>(json, EnumerableOptions());
            Assert.That(enumerable.ToArray().Length, Is.EqualTo(3));
            Assert.That(enumerable.First(), Is.TypeOf<ArrayElementA>());

            var empty = JsonSerializer.Deserialize<ArrayElement[]>("[]", ArrayOptions());
            Assert.That(empty, Is.Not.Null);
            Assert.That(empty.Length, Is.EqualTo(0));

            ArrayElement[][] nested = JsonSerializer.Deserialize<ArrayElement[][]>(
                "[[{\"Kind\":\"a\",\"Name\":\"nested\",\"Alpha\":2}],[]]",
                NestedArrayOptions());
            Assert.That(nested.Length, Is.EqualTo(2));
            Assert.That(nested[0].Length, Is.EqualTo(1));
            Assert.That(((ArrayElementA)nested[0][0]).Alpha, Is.EqualTo(2));
            Assert.That(nested[1].Length, Is.EqualTo(0));
        }

        [Test]
        public void CollectionConverter_ReadsArraysWithComments()
        {
            var options = OptionsWithConverter(JsonSubtypesConverterBuilder.Of<ArrayElement[]>("Kind").Build());
            options.ReadCommentHandling = JsonCommentHandling.Skip;

            ArrayElement[] array = JsonSerializer.Deserialize<ArrayElement[]>(
                "[/* first */{\"Kind\":\"a\",\"Name\":\"one\"}/* middle */,/* last */{\"Kind\":\"b\",\"Name\":\"two\"}]",
                options);

            Assert.That(array.Length, Is.EqualTo(2));
            Assert.That(array[0], Is.TypeOf<ArrayElementA>());
            Assert.That(array[1], Is.TypeOf<ArrayElementB>());
        }

        [Test]
        public void DirectRead_SkipsLeadingCommentTokens()
        {
            var converter = new JsonSubtypes<ArrayElement>("Kind");
            byte[] bytes = Encoding.UTF8.GetBytes("/* first *//* second */ null");
            var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
            {
                CommentHandling = JsonCommentHandling.Allow
            });
            Assert.That(reader.Read(), Is.True);
            Assert.That(reader.TokenType, Is.EqualTo(JsonTokenType.Comment));

            ArrayElement result = converter.Read(
                ref reader,
                typeof(ArrayElement),
                new JsonSerializerOptions());

            Assert.That(result, Is.Null);
        }

        [Test]
        public void NamingPolicyAndCaseInsensitive_DiscriminatorLookup()
        {
            JsonSerializerOptions BuildOptions(bool caseInsensitive)
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                    PropertyNameCaseInsensitive = caseInsensitive
                };
                options.Converters.Add(JsonSubtypesConverterBuilder
                    .Of<DiscriminatorPathBase>("KindName")
                    .RegisterSubtype<DiscriminatorPathSub>("sub")
                    .Build());
                return options;
            }

            // Serialized with snake_case discriminator name.
            var value = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"kind_name\":\"sub\",\"value\":\"v\"}", BuildOptions(false));
            Assert.That(value.Value, Is.EqualTo("v"));

            // Original CLR name still accepted.
            var byOriginal = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"KindName\":\"sub\",\"value\":\"v2\"}", BuildOptions(false));
            Assert.That(byOriginal.Value, Is.EqualTo("v2"));

            // Case-insensitive matching of the converted name.
            var byConvertedCaseInsensitive = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"KIND_NAME\":\"sub\",\"VALUE\":\"v3\"}", BuildOptions(true));
            Assert.That(byConvertedCaseInsensitive.Value, Is.EqualTo("v3"));

            // Case-insensitive matching of the original name.
            var byOriginalCaseInsensitive = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"kindname\":\"sub\",\"value\":\"v4\"}", BuildOptions(true));
            Assert.That(byOriginalCaseInsensitive.Value, Is.EqualTo("v4"));

            // Case-insensitive lookup still fails when disabled.
            var fallback = JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"KIND_NAME\":\"sub\",\"value\":\"v5\"}", BuildOptions(false));
            Assert.That(fallback, Is.TypeOf<DiscriminatorPathBase>());

            // An unrelated property before the discriminator must not satisfy the lookup.
            var afterUnrelated = JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"unrelated\":1,\"KIND_NAME\":\"sub\",\"value\":\"v6\"}",
                BuildOptions(true));
            Assert.That(afterUnrelated, Is.InstanceOf<DiscriminatorPathSub>());
            Assert.That(((DiscriminatorPathSub)afterUnrelated).Value, Is.EqualTo("v6"));
        }

        [Test]
        public void DottedPathLookup_WithNamingPolicyCaseInsensitiveAndNonObjectIntermediate()
        {
            JsonSerializerOptions BuildOptions(JsonNamingPolicy policy, bool caseInsensitive)
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = policy,
                    PropertyNameCaseInsensitive = caseInsensitive
                };
                options.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                    .Of<DiscriminatorPathBase>()
                    .RegisterSubtypeWithProperty<DiscriminatorPathSub>("Nested.Value")
                    .Build());
                return options;
            }

            var byDirect = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"Nested\":{\"Value\":\"n\"},\"Value\":\"v\"}",
                BuildOptions(null, false));
            Assert.That(byDirect.Value, Is.EqualTo("v"));

            var byLiteralDottedKey = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"Nested.Value\":\"literal\",\"Value\":\"v-literal\"}",
                BuildOptions(null, false));
            Assert.That(byLiteralDottedKey.Value, Is.EqualTo("v-literal"));

            var byNestedPolicy = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"nested\":{\"value\":\"n2\"},\"value\":\"v2\"}",
                BuildOptions(JsonNamingPolicy.SnakeCaseLower, false));
            Assert.That(byNestedPolicy.Value, Is.EqualTo("v2"));

            var byCaseInsensitive = (DiscriminatorPathSub)JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"NESTED\":{\"VALUE\":\"n3\"},\"VALUE\":\"v3\"}",
                BuildOptions(null, true));
            Assert.That(byCaseInsensitive.Value, Is.EqualTo("v3"));

            var nonObjectIntermediate = JsonSerializer.Deserialize<DiscriminatorPathBase>(
                "{\"Nested\":5}",
                BuildOptions(null, false));
            Assert.That(nonObjectIntermediate, Is.TypeOf<DiscriminatorPathBase>());
        }

        [Test]
        public void PropertyPresence_DefaultBuilderDoesNotStopOnFirstMatch()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                .Of<KeyedBase>()
                .RegisterSubtypeWithProperty<KeyedSubA>("Job")
                .RegisterSubtypeWithProperty<KeyedSubB>("Skill")
                .Build());

            Assert.Throws<JsonException>(() =>
                JsonSerializer.Deserialize<KeyedBase>("{\"Job\":\"j\",\"Skill\":\"s\"}", options));
        }

        [Test]
        public void PropertyPresence_GenericFallbackSubtype()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                .Of<KeyedBase>()
                .RegisterSubtypeWithProperty<KeyedSubA>("Job")
                .SetFallbackSubtype<KeyedSubB>()
                .Build());

            KeyedBase result = JsonSerializer.Deserialize<KeyedBase>("{\"Name\":\"unknown\"}", options);

            Assert.That(result, Is.TypeOf<KeyedSubB>());
            Assert.That(result.Name, Is.EqualTo("unknown"));
        }

        [Test]
        public void MultiLevelAttributeHierarchy_ResolvesThreeLevelsDeep()
        {
            var result = JsonSerializer.Deserialize<AttrLevelA>(
                "{\"a\":\"b\",\"b\":\"c\",\"c\":\"d\",\"Kind\":\"b\",\"KindB\":\"c\",\"KindC\":\"d\",\"Leaf\":42}");

            Assert.That(result, Is.TypeOf<AttrLevelD>());
            Assert.That(((AttrLevelD)result).Leaf, Is.EqualTo(42));
        }

        [Test]
        public void MultiLevelDynamicHierarchy_ResolvesThreeLevelsDeep()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<MultiLevelA>("$a")
                .RegisterSubtype<MultiLevelB>("b")
                .Build());
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<MultiLevelB>("$b")
                .RegisterSubtype<MultiLevelC>("c")
                .Build());
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<MultiLevelC>("$c")
                .RegisterSubtype<MultiLevelD>("d")
                .Build());

            var result = JsonSerializer.Deserialize<MultiLevelA>(
                "{\"$a\":\"b\",\"$b\":\"c\",\"$c\":\"d\",\"Leaf\":7}",
                options);

            Assert.That(result, Is.TypeOf<MultiLevelD>());
            Assert.That(((MultiLevelD)result).Leaf, Is.EqualTo(7));
        }

        [Test]
        public void MultiLevelDynamicHierarchy_PropagatesParentCallbackToDeepestResolver()
        {
            var notifications = new List<UnresolvedSubtypeInfo>();
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<MultiCallbackA>("$a")
                .RegisterSubtype<MultiCallbackB>("b")
                .OnUnresolvedSubtype(notifications.Add)
                .Build());
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<MultiCallbackB>("$b")
                .RegisterSubtype<MultiCallbackC>("c")
                .Build());
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<MultiCallbackC>("$c")
                .RegisterSubtype<MultiCallbackD>("d")
                .Build());

            MultiCallbackA result = JsonSerializer.Deserialize<MultiCallbackA>(
                "{\"$a\":\"b\",\"$b\":\"c\",\"$c\":\"unknown\"}",
                options);

            Assert.That(result, Is.TypeOf<MultiCallbackC>());
            Assert.That(notifications.Count, Is.EqualTo(1));
            Assert.That(notifications[0].ParentType, Is.EqualTo(typeof(MultiCallbackC)));
            Assert.That(notifications[0].DiscriminatorPropertyName, Is.EqualTo("$c"));
            Assert.That(notifications[0].DiscriminatorValue, Is.EqualTo("unknown"));
            Assert.That(notifications[0].HasDiscriminator, Is.True);
        }

        [Test]
        public void PropertyPresence_LeadingDotPathIsResolvedAsNestedPath()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                .Of<KeyedBase>()
                .RegisterSubtypeWithProperty<KeyedSubA>(".Job")
                .Build());

            KeyedBase result = JsonSerializer.Deserialize<KeyedBase>(
                "{\"\":{\"Job\":\"j\"}}",
                options);

            Assert.That(result, Is.TypeOf<KeyedSubA>());
        }

        [Test]
        public void CycleInResolvers_StopsAndFallsBackToVisitedType()
        {
            Assert.DoesNotThrow(() => JsonSerializer.Deserialize<CycleA>(
                "{\"Kind\":\"b\",\"KindB\":\"c\",\"KindC\":\"a\"}"));
        }

        [Test]
        public void UnresolvedCallback_NestedResolverUsesItsOwnCallbackOverParentCallback()
        {
            var outer = new List<UnresolvedSubtypeInfo>();
            var inner = new List<UnresolvedSubtypeInfo>();
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<CallbackRoot>("Kind")
                .RegisterSubtype<CallbackMid>("mid")
                .OnUnresolvedSubtype(outer.Add)
                .Build());
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<CallbackMid>("MidKind")
                .RegisterSubtype<CallbackLeaf>("leaf")
                .SetFallbackSubtype<CallbackFallback>()
                .OnUnresolvedSubtype(inner.Add)
                .Build());

            var result = JsonSerializer.Deserialize<CallbackRoot>(
                "{\"Kind\":\"mid\",\"MidKind\":\"missing\"}",
                options);

            Assert.That(result, Is.TypeOf<CallbackFallback>());
            Assert.That(outer, Is.Empty);
            Assert.That(inner.Count, Is.EqualTo(1));
            Assert.That(inner[0].ParentType, Is.EqualTo(typeof(CallbackMid)));
            Assert.That(inner[0].DiscriminatorPropertyName, Is.EqualTo("MidKind"));
            Assert.That(inner[0].DiscriminatorValue, Is.EqualTo("missing"));
        }

        [Test]
        public void FallbackSubtypeAttribute_IsNotInheritedByDerivedType()
        {
            FallbackDerived result = JsonSerializer.Deserialize<FallbackDerived>(
                "{\"Kind\":\"unknown\",\"Number\":3}");

            Assert.That(result, Is.TypeOf<FallbackDerived>());
            Assert.That(result.Number, Is.EqualTo(3));
        }

        [Test]
        public void BuildResolver_BuilderFallbackBaseOverridesFallbackSubtypeAttribute()
        {
            JsonSubtypesResolver resolver = JsonSubtypesConverterBuilder
                .Of<ResolverAttributeParent>("$type")
                .RegisterSubtype<ResolverDerivedForAttrInheritance>("child")
                .SetFallbackSubtype<ResolverAttributeParent>()
                .SerializeDiscriminatorProperty()
                .BuildResolver();

            // The base type's FallbackSubType attribute points to another subtype; the explicit
            // builder fallback (the base itself) must win.
            var options = new JsonSerializerOptions { TypeInfoResolver = resolver };
            ResolverAttributeParent result =
                JsonSerializer.Deserialize<ResolverAttributeParent>("{\"$type\":\"unknown\"}", options);
            Assert.That(result, Is.TypeOf<ResolverAttributeParent>());
        }

        [Test]
        public void BuildResolver_DoesNotInheritKnownSubTypeOrFallbackAttributes()
        {
            var inheritedKnown = Assert.Throws<InvalidOperationException>(() =>
                JsonSubtypesConverterBuilder
                    .Of<KnownSubtypeParentDerived>("$type")
                    .SerializeDiscriminatorProperty()
                    .BuildResolver());
            StringAssert.Contains("Cannot build a type info resolver without any registered subtype", inheritedKnown.Message);

            JsonSubtypesResolver resolver = JsonSubtypesConverterBuilder
                .Of<ResolverDerivedForAttrInheritance>("$type")
                .RegisterSubtype<ResolverDerivedChildForInherit>("child")
                .SerializeDiscriminatorProperty()
                .BuildResolver();
            var options = new JsonSerializerOptions { TypeInfoResolver = resolver };

            Assert.Throws<JsonException>(() =>
                JsonSerializer.Deserialize<ResolverDerivedForAttrInheritance>("{\"$type\":\"unknown\"}", options));
        }

        [Test]
        public void FallbackSubtype_BuilderFallbackOverridesAttributeFallback()
        {
            var attributeOptions = OptionsWithConverter(new JsonSubtypes<BuilderVsAttributeFallbackBase>("Kind"));
            BuilderVsAttributeFallbackBase fromAttribute = JsonSerializer.Deserialize<BuilderVsAttributeFallbackBase>(
                "{\"Kind\":\"unknown\"}", attributeOptions);
            Assert.That(fromAttribute, Is.TypeOf<AttrFallbackChoice>());

            var builderOptions = OptionsWithConverter(JsonSubtypesConverterBuilder
                .Of<BuilderVsAttributeFallbackBase>("Kind")
                .SetFallbackSubtype<BuilderFallbackChoice>()
                .Build());
            BuilderVsAttributeFallbackBase fromBuilder = JsonSerializer.Deserialize<BuilderVsAttributeFallbackBase>(
                "{\"Kind\":\"unknown\"}", builderOptions);
            Assert.That(fromBuilder, Is.TypeOf<BuilderFallbackChoice>());
        }

        [Test]
        public void AotConverterAttribute_DefaultsAndSetters()
        {
            var noArgs = new JsonSubTypesAotConverterAttribute();
            Assert.That(noArgs.DiscriminatorPropertyName, Is.Null);
            Assert.That(noArgs.AddDiscriminatorFirst, Is.True);
            noArgs.AddDiscriminatorFirst = false;
            Assert.That(noArgs.AddDiscriminatorFirst, Is.False);

            var named = new JsonSubTypesAotConverterAttribute("Kind");
            Assert.That(named.DiscriminatorPropertyName, Is.EqualTo("Kind"));
            Assert.That(named.AddDiscriminatorFirst, Is.True);
        }

        [Test]
        public void BuilderValidationExceptions_HaveActionableMessages()
        {
            var noBuilders = Assert.Throws<ArgumentException>(() =>
                JsonSubtypesConverterBuilder.BuildResolvers());
            Assert.That(noBuilders.Message, Does.Contain("At least one builder is required."));

            var duplicate = Assert.Throws<ArgumentException>(() =>
                JsonSubtypesConverterBuilder.BuildResolvers(
                    JsonSubtypesConverterBuilder
                        .Of<DiscriminatorPathBase>("$type")
                        .RegisterSubtype<DiscriminatorPathSub>("sub")
                        .SerializeDiscriminatorProperty(),
                    JsonSubtypesConverterBuilder.Of<DiscriminatorPathBase>("$type")));
            Assert.That(duplicate.Message, Does.Contain("Several builders target the same base type"));

            var callback = Assert.Throws<NotSupportedException>(() =>
                JsonSubtypesConverterBuilder
                    .Of<DiscriminatorPathBase>("$type")
                    .RegisterSubtype<DiscriminatorPathSub>("sub")
                    .SerializeDiscriminatorProperty()
                    .OnUnresolvedSubtype(_ => { })
                    .BuildResolver());
            Assert.That(callback.Message, Does.Contain("OnUnresolvedSubtype is not supported by the native type info resolver"));
        }

        [Test]
        public void NullDiscriminator_MappingIsResolved()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<NullDiscriminatorBase>("Kind")
                .RegisterSubtype<NullDiscriminatorSub>(null)
                .Build());

            var result = JsonSerializer.Deserialize<NullDiscriminatorBase>(
                "{\"Kind\":null,\"Value\":7}", options);

            Assert.That(result, Is.InstanceOf<NullDiscriminatorSub>());
            Assert.That(((NullDiscriminatorSub)result!).Value, Is.EqualTo(7));
        }

        [Test]
        public void NullDiscriminator_DuplicateMappingThrowsWithMessage()
        {
            var exception = Assert.Throws<ArgumentException>(() =>
                JsonSubtypesConverterBuilder
                    .Of<NullDiscriminatorBase>("Kind")
                    .RegisterSubtype<NullDiscriminatorSub>(null)
                    .RegisterSubtype<OtherNullDiscriminatorSub>(null));

            Assert.That(exception!.Message, Does.Contain("same key"));
        }
    }
}
