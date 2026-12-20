using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsonSubTypes.Text.Json;
using NUnit.Framework;

namespace JsonSubTypes.Tests
{
    [TestFixture]
    public class SubtypeResolverTests
    {
        public class ResolverBase
        {
            public string Name { get; set; }
        }

        public class ResolverSub : ResolverBase
        {
            public int Value { get; set; }
        }

        public class OtherSub : ResolverBase
        {
            public bool Flag { get; set; }
        }

        public abstract class AbstractSubtype : ResolverBase
        {
        }

        public class ResolverFallback : ResolverBase
        {
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<AttributeResolverBase>), "Kind",
            ResolverType = typeof(AttributeResolver))]
        public class AttributeResolverBase
        {
            public string Name { get; set; }
        }

        public sealed class AttributeResolverSub : AttributeResolverBase
        {
            public int Value { get; set; }
        }

        public sealed class AttributeResolver : ISubtypeResolver
        {
            public Type Resolve(in SubtypeResolutionContext context)
            {
                return context.DiscriminatorValue is "sub" ? typeof(AttributeResolverSub) : null;
            }
        }

        public sealed class NotAResolver
        {
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<InvalidResolverBase>), "Kind",
            ResolverType = typeof(NotAResolver))]
        public class InvalidResolverBase
        {
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<PresenceResolverBase>),
            ResolverType = typeof(AttributeResolver))]
        public class PresenceResolverBase
        {
            public string Name { get; set; }
        }

        public abstract class AbstractResolver : ISubtypeResolver
        {
            public abstract Type Resolve(in SubtypeResolutionContext context);
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<AbstractResolverBase>), "Kind",
            ResolverType = typeof(AbstractResolver))]
        public class AbstractResolverBase
        {
        }

        public sealed class NoDefaultCtorResolver : ISubtypeResolver
        {
            private NoDefaultCtorResolver()
            {
            }

            public Type Resolve(in SubtypeResolutionContext context) => null;
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<NoDefaultCtorResolverBase>), "Kind",
            ResolverType = typeof(NoDefaultCtorResolver))]
        public class NoDefaultCtorResolverBase
        {
        }

        public sealed class GenericResolver<T> : ISubtypeResolver
        {
            public Type Resolve(in SubtypeResolutionContext context) => null;
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<GenericResolverBase>), "Kind",
            ResolverType = typeof(GenericResolver<>))]
        public class GenericResolverBase
        {
        }

        public interface IResolverResultSubtype : InterfaceResultResolverBase
        {
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<InterfaceResultResolverBase>), "Kind",
            ResolverType = typeof(InterfaceResultResolverImpl))]
        public interface InterfaceResultResolverBase
        {
        }

        public sealed class InterfaceResultResolverImpl : ISubtypeResolver
        {
            public Type Resolve(in SubtypeResolutionContext context) => typeof(IResolverResultSubtype);
        }

        [Test]
        public void BuilderResolver_ReceivesContextAndResolvesSubtype()
        {
            JsonSerializerOptions capturedOptions = null;
            Type capturedParent = null;
            string capturedPropertyName = null;
            bool? capturedHasDiscriminator = null;
            object capturedValue = null;
            string capturedRaw = null;
            JsonValueKind? capturedKind = null;
            Type capturedFallback = null;

            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .SetFallbackSubtype<ResolverFallback>()
                .ResolveSubtypeBy((in SubtypeResolutionContext context) =>
                {
                    capturedOptions = context.SerializerOptions;
                    capturedParent = context.ParentType;
                    capturedPropertyName = context.DiscriminatorPropertyName;
                    capturedHasDiscriminator = context.HasDiscriminator;
                    capturedValue = context.DiscriminatorValue;
                    capturedRaw = context.DiscriminatorElement.GetRawText();
                    capturedKind = context.DiscriminatorElement.ValueKind;
                    capturedFallback = context.FallbackSubtype;
                    return context.DiscriminatorValue switch
                    {
                        "sub" => typeof(ResolverSub),
                        "other" => typeof(OtherSub),
                        _ => null
                    };
                })
                .Build());

            var result = JsonSerializer.Deserialize<ResolverBase>(
                "{\"Kind\":\"sub\",\"Name\":\"n\",\"Value\":7}", options);

            Assert.That(result, Is.InstanceOf<ResolverSub>());
            Assert.That(((ResolverSub)result).Name, Is.EqualTo("n"));
            Assert.That(((ResolverSub)result).Value, Is.EqualTo(7));
            Assert.That(capturedOptions, Is.SameAs(options));
            Assert.That(capturedParent, Is.EqualTo(typeof(ResolverBase)));
            Assert.That(capturedPropertyName, Is.EqualTo("Kind"));
            Assert.That(capturedHasDiscriminator, Is.True);
            Assert.That(capturedValue, Is.EqualTo("sub"));
            Assert.That(capturedRaw, Is.EqualTo("\"sub\""));
            Assert.That(capturedKind, Is.EqualTo(JsonValueKind.String));
            Assert.That(capturedFallback, Is.EqualTo(typeof(ResolverFallback)));
        }

        [Test]
        public void BuilderResolver_ReceivesNormalizedNonStringValueAndJsonElement()
        {
            object capturedValue = null;
            string capturedRaw = null;
            JsonValueKind? capturedKind = null;

            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .ResolveSubtypeBy((in SubtypeResolutionContext context) =>
                {
                    capturedValue = context.DiscriminatorValue;
                    capturedRaw = context.DiscriminatorElement.GetRawText();
                    capturedKind = context.DiscriminatorElement.ValueKind;
                    return typeof(OtherSub);
                })
                .Build());

            var result = JsonSerializer.Deserialize<ResolverBase>(
                "{\"Kind\":42.5,\"Name\":\"n\",\"Flag\":true}", options);

            Assert.That(result, Is.InstanceOf<OtherSub>());
            Assert.That(((OtherSub)result).Flag, Is.True);
            Assert.That(capturedValue, Is.EqualTo(42.5d));
            Assert.That(capturedRaw, Is.EqualTo("42.5"));
            Assert.That(capturedKind, Is.EqualTo(JsonValueKind.Number));
        }

        [Test]
        public void BuilderResolver_NullResultUsesConfiguredFallback()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .SetFallbackSubtype<ResolverFallback>()
                .ResolveSubtypeBy((in SubtypeResolutionContext context) => null)
                .Build());

            var result = JsonSerializer.Deserialize<ResolverBase>("{\"Kind\":\"unknown\",\"Name\":\"n\"}", options);

            Assert.That(result, Is.InstanceOf<ResolverFallback>());
            Assert.That(result.Name, Is.EqualTo("n"));
        }

        [Test]
        public void BuilderResolver_IsNotCalledWhenExplicitMappingMatches()
        {
            var called = false;
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .RegisterSubtype<ResolverSub>("sub")
                .ResolveSubtypeBy((in SubtypeResolutionContext context) =>
                {
                    called = true;
                    return typeof(OtherSub);
                })
                .Build());

            var result = JsonSerializer.Deserialize<ResolverBase>("{\"Kind\":\"sub\",\"Name\":\"n\"}", options);

            Assert.That(result, Is.InstanceOf<ResolverSub>());
            Assert.That(called, Is.False);
        }

        [Test]
        public void BuilderResolver_RejectsNonAssignableType()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .ResolveSubtypeBy((in SubtypeResolutionContext context) => typeof(JsonSerializer))
                .Build());

            var exception = Assert.Throws<JsonException>(() =>
                JsonSerializer.Deserialize<ResolverBase>("{\"Kind\":\"x\"}", options));

            Assert.That(exception.Message, Does.Contain(nameof(ResolverBase)));
        }

        [Test]
        public void BuilderResolver_RejectsAbstractType()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .ResolveSubtypeBy((in SubtypeResolutionContext context) => typeof(AbstractSubtype))
                .Build());

            var exception = Assert.Throws<JsonException>(() =>
                JsonSerializer.Deserialize<ResolverBase>("{\"Kind\":\"x\"}", options));

            Assert.That(exception.Message, Does.Contain(typeof(AbstractSubtype).FullName));
        }

        [Test]
        public void BuilderResolver_AcceptsResolverInstance()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .ResolveSubtypeBy(new InstanceResolver())
                .Build());

            var result = JsonSerializer.Deserialize<ResolverBase>("{\"Kind\":\"sub\",\"Name\":\"n\"}", options);

            Assert.That(result, Is.InstanceOf<ResolverSub>());
        }

        private sealed class InstanceResolver : ISubtypeResolver
        {
            public Type Resolve(in SubtypeResolutionContext context)
            {
                return context.DiscriminatorValue is "sub" ? typeof(ResolverSub) : null;
            }
        }

        [Test]
        public void AttributeResolverType_ResolvesSubtype()
        {
            var result = JsonSerializer.Deserialize<AttributeResolverBase>(
                "{\"Kind\":\"sub\",\"Name\":\"n\",\"Value\":3}");

            Assert.That(result, Is.InstanceOf<AttributeResolverSub>());
            Assert.That(((AttributeResolverSub)result).Name, Is.EqualTo("n"));
            Assert.That(((AttributeResolverSub)result).Value, Is.EqualTo(3));
        }

        [Test]
        public void AttributeResolverType_MustImplementInterface()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                JsonSerializer.Deserialize<InvalidResolverBase>("{\"Kind\":\"x\"}"));

            Assert.That(exception.Message, Does.Contain(nameof(ISubtypeResolver)));
            Assert.That(exception.Message, Does.Contain(nameof(NotAResolver)));
        }

        [Test]
        public void BuildResolver_RejectsResolveSubtypeBy()
        {
            var builder = JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .SerializeDiscriminatorProperty()
                .ResolveSubtypeBy((in SubtypeResolutionContext context) => typeof(ResolverSub));

            var exception = Assert.Throws<NotSupportedException>(() => builder.BuildResolver());

            Assert.That(exception.Message, Does.Contain("ResolveSubtypeBy"));
        }

        [Test]
        public void BuildResolvers_RejectsResolveSubtypeBy()
        {
            var withResolver = JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .SerializeDiscriminatorProperty()
                .ResolveSubtypeBy((in SubtypeResolutionContext context) => typeof(ResolverSub));
            var other = JsonSubtypesConverterBuilder
                .Of<OtherSub>("Kind")
                .SerializeDiscriminatorProperty()
                .RegisterSubtype<OtherSub>("other");

            var exception = Assert.Throws<NotSupportedException>(() =>
                JsonSubtypesConverterBuilder.BuildResolvers(withResolver, other));

            Assert.That(exception.Message, Does.Contain("ResolveSubtypeBy"));
        }

        [Test]
        public void BuilderResolver_IsInvokedForMissingDiscriminator()
        {
            var called = 0;
            bool? hasDiscriminator = null;
            object capturedValue = "not-null";
            JsonValueKind? elementKind = null;

            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .ResolveSubtypeBy((in SubtypeResolutionContext context) =>
                {
                    called++;
                    hasDiscriminator = context.HasDiscriminator;
                    capturedValue = context.DiscriminatorValue;
                    elementKind = context.DiscriminatorElement.ValueKind;
                    return typeof(OtherSub);
                })
                .Build());

            var result = JsonSerializer.Deserialize<ResolverBase>("{\"Name\":\"n\",\"Flag\":true}", options);

            Assert.That(result, Is.InstanceOf<OtherSub>());
            Assert.That(called, Is.EqualTo(1));
            Assert.That(hasDiscriminator, Is.False);
            Assert.That(capturedValue, Is.Null);
            Assert.That(elementKind, Is.EqualTo(JsonValueKind.Undefined));
        }

        [Test]
        public void BuilderResolver_IsNotInvokedForMissingDiscriminatorWhenMappingDeclared()
        {
            var called = false;
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<ResolverBase>("Kind")
                .RegisterSubtype<ResolverSub>("sub")
                .SetFallbackSubtype<ResolverFallback>()
                .ResolveSubtypeBy((in SubtypeResolutionContext context) =>
                {
                    called = true;
                    return typeof(OtherSub);
                })
                .Build());

            var result = JsonSerializer.Deserialize<ResolverBase>("{\"Name\":\"n\"}", options);

            Assert.That(result, Is.InstanceOf<ResolverFallback>());
            Assert.That(called, Is.False);
        }

        [Test]
        public void ResolverTypeWithoutDiscriminator_IsRejected()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                JsonSerializer.Deserialize<PresenceResolverBase>("{\"Name\":\"n\"}"));

            Assert.That(exception.Message, Does.Contain("discriminator property name"));
            Assert.That(exception.Message, Does.Contain("ResolverType"));
        }

        [Test]
        public void DirectConverterWithResolverAndNoDiscriminator_IsRejected()
        {
            var exception = Assert.Throws<ArgumentException>(() =>
                new JsonSubtypes<ResolverBase>(null, (SubtypeResolver)((in SubtypeResolutionContext context) => null)));

            Assert.That(exception.ParamName, Is.EqualTo("jsonDiscriminatorPropertyName"));
        }

        [Test]
        public void BuilderResolver_NullArgumentsThrow()
        {
            var builder = JsonSubtypesConverterBuilder.Of<ResolverBase>("Kind");

            Assert.Throws<ArgumentNullException>(() =>
                builder.ResolveSubtypeBy((SubtypeResolver)null));
            Assert.Throws<ArgumentNullException>(() =>
                builder.ResolveSubtypeBy((ISubtypeResolver)null));
        }

        [Test]
        public void AttributeResolverType_MustBeConcreteAndHaveParameterlessConstructor()
        {
            var abstractException = Assert.Throws<InvalidOperationException>(() =>
                JsonSerializer.Deserialize<AbstractResolverBase>("{\"Kind\":\"x\"}"));

            Assert.That(abstractException.Message, Does.Contain(nameof(AbstractResolver)));

            var ctorException = Assert.Throws<InvalidOperationException>(() =>
                JsonSerializer.Deserialize<NoDefaultCtorResolverBase>("{\"Kind\":\"x\"}"));

            Assert.That(ctorException.Message, Does.Contain(nameof(NoDefaultCtorResolver)));
            Assert.That(ctorException.Message, Does.Contain("parameterless"));
        }

        [Test]
        public void AttributeResolverType_RejectsOpenGenericResolver()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                JsonSerializer.Deserialize<GenericResolverBase>("{\"Kind\":\"x\"}"));

            Assert.That(exception.Message, Does.Contain("GenericResolver"));
        }

        [Test]
        public void BuilderResolver_RejectsInterfaceResult()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<InterfaceResultResolverBase>("Kind")
                .ResolveSubtypeBy(new InterfaceResultResolverImpl())
                .Build());

            var exception = Assert.Throws<JsonException>(() =>
                JsonSerializer.Deserialize<InterfaceResultResolverBase>("{\"Kind\":\"x\"}", options));

            Assert.That(exception.Message, Does.Contain(nameof(IResolverResultSubtype)));
        }
    }
}
