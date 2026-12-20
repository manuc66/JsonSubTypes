using System;
using System.Text.Json;
using JsonSubTypes.Text.Json;
using JsonSubTypes.Text.Json.Tests.Plugin;
using JsonSubTypes.Text.Json.Tests.Shared;
using NUnit.Framework;

namespace JsonSubTypes.Tests
{
    [TestFixture]
    public class PluginPatternTests
    {
        // --- helper declarations scanned from this assembly by RegisterSubtypeAssembly ---

        public class UnrelatedBase
        {
            public string Kind { get; set; }
        }

        [KnownSubTypeOf(typeof(UnrelatedBase), "x")]
        public class NotAnUnrelatedSubtype
        {
        }

        public class AbstractBase
        {
            public string Kind { get; set; }
        }

        [KnownSubTypeOf(typeof(AbstractBase), "x")]
        public abstract class AbstractDeclaredSubtype : AbstractBase
        {
        }

        public class DuplicateValueBase
        {
            public string Kind { get; set; }
        }

        [KnownSubTypeOf(typeof(DuplicateValueBase), "dup")]
        public class DuplicateValueOne : DuplicateValueBase
        {
        }

        [KnownSubTypeOf(typeof(DuplicateValueBase), "dup")]
        public class DuplicateValueTwo : DuplicateValueBase
        {
        }

        public class UnrelatedPresenceBase
        {
            public string Name { get; set; }
        }

        [KnownSubTypeWithPropertyOf(typeof(UnrelatedPresenceBase), "Flag")]
        public class NotAPresenceSubtype
        {
        }

        public class PresenceBase
        {
            public string Name { get; set; }
        }

        [KnownSubTypeWithPropertyOf(typeof(PresenceBase), "Exclusive", stopLookupOnMatch: true)]
        public class ExclusivePresenceSubtype : PresenceBase
        {
            public string Exclusive { get; set; }
        }

        [JsonSubTypeConverter(typeof(JsonSubtypes<CrossAssemblyNoOptInBase>), "Kind")]
        [KnownSubTypeOtherAssembly("JsonSubTypes.Text.Json.Tests.Plugin")]
        public class CrossAssemblyNoOptInBase
        {
            public string Kind { get; set; }
        }

#pragma warning disable CS0618
        [JsonSubTypeConverter(typeof(JsonSubtypes<MissingAssemblyBase>), "Kind", NameBasedResolution = NameBasedResolutionMode.Unsafe)]
#pragma warning restore CS0618
        [KnownSubTypeOtherAssembly("JsonSubTypes.Does.Not.Exist")]
        public class MissingAssemblyBase
        {
            public string Kind { get; set; }
        }

        public abstract class AbstractSelfDeclaredSubtype : SelfDeclaredBase
        {
        }

        public class EmptyPropertyBase
        {
            public string Name { get; set; }
        }

        [KnownSubTypeWithPropertyOf(typeof(EmptyPropertyBase), "")]
        public class EmptyPropertySubtype : EmptyPropertyBase
        {
        }

        // --- RegisterSubtypeAssembly validation ---

        [Test]
        public void RegisterSubtypeAssembly_NullAssembly_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                JsonSubtypesConverterBuilder.Of<SelfDeclaredBase>("Kind").RegisterSubtypeAssembly(null!));
            Assert.Throws<ArgumentNullException>(() =>
                JsonSubtypesWithPropertyConverterBuilder.Of<SelfDeclaredBase>().RegisterSubtypeAssembly(null!));
        }

        [Test]
        public void RegisterSubtypeAssembly_RejectsNonSubtypeDeclaration()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                JsonSubtypesConverterBuilder.Of<UnrelatedBase>("Kind")
                    .RegisterSubtypeAssembly(typeof(NotAnUnrelatedSubtype).Assembly));

            Assert.That(exception.Message, Does.Contain(nameof(NotAnUnrelatedSubtype)));
        }

        [Test]
        public void RegisterSubtypeAssembly_RejectsAbstractSubtypeDeclaration()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                JsonSubtypesConverterBuilder.Of<AbstractBase>("Kind")
                    .RegisterSubtypeAssembly(typeof(AbstractDeclaredSubtype).Assembly));

            Assert.That(exception.Message, Does.Contain(nameof(AbstractDeclaredSubtype)));
        }

        [Test]
        public void RegisterSubtypeAssembly_RejectsDuplicateDiscriminatorValue()
        {
            var exception = Assert.Throws<ArgumentException>(() =>
                JsonSubtypesConverterBuilder.Of<DuplicateValueBase>("Kind")
                    .RegisterSubtypeAssembly(typeof(DuplicateValueOne).Assembly));

            Assert.That(exception.Message, Does.Contain("dup"));
        }

        [Test]
        public void RegisterSubtypeAssembly_OnPropertyBuilder_RejectsNonSubtypeDeclaration()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                JsonSubtypesWithPropertyConverterBuilder.Of<UnrelatedPresenceBase>()
                    .RegisterSubtypeAssembly(typeof(NotAPresenceSubtype).Assembly));

            Assert.That(exception.Message, Does.Contain(nameof(NotAPresenceSubtype)));
        }

        [Test]
        public void RegisterSubtypeAssembly_OnPropertyBuilder_RejectsEmptyPropertyName()
        {
            var exception = Assert.Throws<InvalidOperationException>(() =>
                JsonSubtypesWithPropertyConverterBuilder.Of<EmptyPropertyBase>()
                    .RegisterSubtypeAssembly(typeof(EmptyPropertySubtype).Assembly));

            Assert.That(exception.Message, Does.Contain(nameof(EmptyPropertySubtype)));
            Assert.That(exception.Message, Does.Contain("without a property name"));
        }

        [Test]
        public void RegisterSubtypeAssembly_SkipsTypesThatCannotBeLoaded()
        {
            var assembly = new PartiallyLoadableAssembly(
                [null, typeof(SelfDeclaredDog), typeof(SelfDeclaredEmployee)]);

            var valueOptions = new JsonSerializerOptions();
            valueOptions.Converters.Add(JsonSubtypesConverterBuilder
                .Of<SelfDeclaredBase>("Kind")
                .RegisterSubtypeAssembly(assembly)
                .Build());
            var dog = JsonSerializer.Deserialize<SelfDeclaredBase>(
                "{\"Kind\":\"Dog\",\"CanBark\":true}", valueOptions);
            Assert.That(dog, Is.InstanceOf<SelfDeclaredDog>());

            var propertyOptions = new JsonSerializerOptions();
            propertyOptions.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                .Of<SelfDeclaredEmployeeBase>()
                .RegisterSubtypeAssembly(assembly)
                .Build());
            var employee = JsonSerializer.Deserialize<SelfDeclaredEmployeeBase>(
                "{\"FirstName\":\"A\",\"JobTitle\":\"Dev\"}", propertyOptions);
            Assert.That(employee, Is.InstanceOf<SelfDeclaredEmployee>());
        }

        [Test]
        public void RegisterSubtypeAssembly_NameBasedResolution_SearchesRegisteredAssembly()
        {
            var options = new JsonSerializerOptions();
#pragma warning disable CS0618
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<SelfDeclaredNameOnlyBase>("Kind")
                .RegisterSubtypeAssembly(typeof(SelfDeclaredNameOnlyDog).Assembly)
                .AllowUnsafeNameBasedResolution()
                .Build());
#pragma warning restore CS0618

            var result = JsonSerializer.Deserialize<SelfDeclaredNameOnlyBase>(
                $"{{\"Kind\":\"{typeof(SelfDeclaredNameOnlyDog).FullName}\",\"Name\":\"Rex\",\"CanBark\":true}}",
                options);

            Assert.That(result, Is.InstanceOf<SelfDeclaredNameOnlyDog>());
            var dog = (SelfDeclaredNameOnlyDog)result!;
            Assert.That(dog.Name, Is.EqualTo("Rex"));
            Assert.That(dog.CanBark, Is.True);
        }

        [Test]
        public void OtherAssemblyAttribute_WithUnsafeOptIn_ResolvesByName()
        {
            _ = typeof(PluginDog);
            var result = JsonSerializer.Deserialize<SharedAnimal>(
                $"{{\"Kind\":\"{typeof(PluginDog).FullName}\",\"CanBark\":true}}");

            Assert.That(result, Is.InstanceOf<PluginDog>());
            Assert.That(((PluginDog)result!).CanBark, Is.True);
        }

        [Test]
        public void SelfDeclaredPresenceSubtype_HonorsStopLookupOnMatch()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesWithPropertyConverterBuilder
                .Of<PresenceBase>()
                .RegisterSubtypeAssembly(typeof(ExclusivePresenceSubtype).Assembly)
                .Build());

            var result = JsonSerializer.Deserialize<PresenceBase>(
                "{\"Name\":\"A\",\"Exclusive\":\"yes\"}", options);

            Assert.IsInstanceOf<ExclusivePresenceSubtype>(result);
        }

        // --- name-based resolution opt-in for cross-assembly declarations ---

        [Test]
        public void OtherAssemblyAttribute_WithoutUnsafeOptIn_DoesNotResolveByName()
        {
            _ = typeof(PluginDog);
            var result = JsonSerializer.Deserialize<CrossAssemblyNoOptInBase>(
                $"{{\"Kind\":\"{typeof(PluginDog).FullName}\"}}");

            Assert.IsInstanceOf<CrossAssemblyNoOptInBase>(result);
            Assert.IsNotInstanceOf<PluginDog>(result);
        }

        [Test]
        public void OtherAssemblyAttribute_MissingAssembly_IsIgnored()
        {
            var result = JsonSerializer.Deserialize<MissingAssemblyBase>("{\"Kind\":\"DoesNotExist\"}");

            Assert.IsInstanceOf<MissingAssemblyBase>(result);
        }

        // --- write paths for plugin and dynamic registrations ---

        [Test]
        public void SelfDeclaredSubtypeValue_WritesDiscriminator()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(JsonSubtypesConverterBuilder
                .Of<SelfDeclaredBase>("Kind")
                .RegisterSubtypeAssembly(typeof(SelfDeclaredDog).Assembly)
                .SerializeDiscriminatorProperty()
                .Build());

            var json = JsonSerializer.Serialize<SelfDeclaredBase>(new SelfDeclaredDog { CanBark = true }, options);

            Assert.That(json, Does.Contain("\"Kind\":\"Dog\""));
            Assert.That(json, Does.Contain("\"CanBark\":true"));
        }

        [Test]
        public void DynamicSubtypeRegisteredAtRuntime_WritesDiscriminator()
        {
            var converter = (JsonSubtypes<SelfDeclaredBase>)JsonSubtypesConverterBuilder
                .Of<SelfDeclaredBase>("Kind")
                .SerializeDiscriminatorProperty()
                .Build();
            converter.RegisterDynamicSubtype("dog", typeof(SelfDeclaredDog));

            var options = new JsonSerializerOptions();
            options.Converters.Add(converter);

            var json = JsonSerializer.Serialize<SelfDeclaredBase>(new SelfDeclaredDog { CanBark = true }, options);

            Assert.That(json, Does.Contain("\"Kind\":\"dog\""));
            Assert.That(json, Does.Contain("\"CanBark\":true"));
        }

        // --- RegisterDynamicSubtype validation ---

        [Test]
        public void RegisterDynamicSubtype_ValidatesArguments()
        {
            var converter = (JsonSubtypes<SelfDeclaredBase>)JsonSubtypesConverterBuilder
                .Of<SelfDeclaredBase>("Kind")
                .Build();

            Assert.Throws<ArgumentNullException>(() =>
                converter.RegisterDynamicSubtype(null!, typeof(SelfDeclaredDog)));
            Assert.Throws<ArgumentNullException>(() =>
                converter.RegisterDynamicSubtype("dog", null!));
            Assert.Throws<ArgumentException>(() =>
                converter.RegisterDynamicSubtype("dog", typeof(UnrelatedBase)));
            Assert.Throws<ArgumentException>(() =>
                converter.RegisterDynamicSubtype("dog", typeof(AbstractSelfDeclaredSubtype)));

            var invalidType = Assert.Throws<ArgumentException>(() =>
                converter.RegisterDynamicSubtype("dog", typeof(UnrelatedBase)));
            Assert.That(invalidType!.Message, Does.Contain(nameof(UnrelatedBase)));
            Assert.That(invalidType.Message, Does.Contain(typeof(SelfDeclaredBase).FullName!));
        }

        [Test]
        public void RegisterDynamicSubtype_RejectsAttributeCreatedConverter()
        {
            var converter = new JsonSubtypes<SelfDeclaredBase>("Kind");

            var exception = Assert.Throws<InvalidOperationException>(() =>
                converter.RegisterDynamicSubtype("dog", typeof(SelfDeclaredDog)));

            Assert.That(exception.Message, Does.Contain("JsonSubtypesConverterBuilder.Build"));
        }
    }
}
