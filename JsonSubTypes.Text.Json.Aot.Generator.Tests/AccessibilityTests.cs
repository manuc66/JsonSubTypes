#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace JsonSubTypes.Text.Json.Aot.Generator.Tests
{
    [TestFixture]
    public class AccessibilityTests
    {
        private const string InternalBase = @"
using System.Text.Json;
using JsonSubTypes.Text.Json;
using JsonSubTypes.Text.Json.Aot.Generated;

[JsonSubTypesAotConverter(""role"")]
[KnownSubType(typeof(DiarizeReport), ""diarize"")]
internal abstract record RoleReport;

internal sealed record DiarizeReport(string Source) : RoleReport;

public static class Program
{
    public static void Main()
    {
        var options = new JsonSerializerOptions
        {
            Converters = { JsonSubTypesAotConverters.RoleReport },
        };
        string json = JsonSerializer.Serialize<RoleReport>(new DiarizeReport(""a.wav""), options);
        RoleReport? back = JsonSerializer.Deserialize<RoleReport>(json, options);
    }
}
";

        [Test]
        public void Generate_InternalBase_CompilesWithInternalConverterAndRegistryEntry()
        {
            GeneratorRun run = GeneratorDriverRunner.GetRun(InternalBase);

            AssertNoCompilationErrors(run);

            string? converter = GeneratorDriverRunner.GetGeneratedSource(run, "RoleReportJsonSubTypesConverter.g.cs");
            Assert.That(converter, Does.Contain("internal sealed class RoleReportJsonSubTypesConverter"));

            string? registry = GeneratorDriverRunner.GetGeneratedSource(run, "JsonSubTypesAotConverters.g.cs");
            Assert.That(registry, Does.Contain("internal static readonly RoleReportJsonSubTypesConverter RoleReport"));
        }

        [Test]
        public void Generate_InternalBase_RoundTripsThroughGeneratedConverter()
        {
            GeneratorRun run = GeneratorDriverRunner.GetRun(InternalBase);
            AssertNoCompilationErrors(run);

            using MemoryStream assemblyStream = new MemoryStream();
            var emitResult = run.OutputCompilation.Emit(assemblyStream);
            Assert.That(emitResult.Success, Is.True,
                string.Join("\n", emitResult.Diagnostics.Select(d => d.ToString())));

            Assembly assembly = Assembly.Load(assemblyStream.ToArray());
            FieldInfo registryField = assembly.GetType("JsonSubTypes.Text.Json.Aot.Generated.JsonSubTypesAotConverters")!
                .GetField("RoleReport", BindingFlags.Static | BindingFlags.NonPublic)!;
            Assert.That(registryField, Is.Not.Null);

            var options = new JsonSerializerOptions { Converters = { (JsonConverter)registryField.GetValue(null)! } };
            Type baseType = assembly.GetType("RoleReport")!;
            Type subType = assembly.GetType("DiarizeReport")!;
            object value = Activator.CreateInstance(subType, "a.wav")!;

            string json = JsonSerializer.Serialize(value, baseType, options);
            Assert.That(json, Does.Contain("\"role\":\"diarize\""));

            object? back = JsonSerializer.Deserialize(json, baseType, options);
            Assert.That(back, Is.Not.Null);
            Assert.That(back!.GetType(), Is.EqualTo(subType));
            Assert.That(subType.GetProperty("Source")!.GetValue(back), Is.EqualTo("a.wav"));
        }

        [Test]
        public void Generate_PublicNestedInInternalContainer_EmitsInternalConverter()
        {
            const string domain = @"
using JsonSubTypes.Text.Json;

internal static class Container
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    public class Base { }

    public class Sub : Base { }
}
";
            GeneratorRun run = GeneratorDriverRunner.GetRun(domain);
            AssertNoCompilationErrors(run);

            string? converter = GeneratorDriverRunner.GetGeneratedSource(run, "BaseJsonSubTypesConverter.g.cs");
            Assert.That(converter, Does.Contain("internal sealed class BaseJsonSubTypesConverter"));

            string? registry = GeneratorDriverRunner.GetGeneratedSource(run, "JsonSubTypesAotConverters.g.cs");
            Assert.That(registry, Does.Contain("internal static readonly BaseJsonSubTypesConverter Base"));
        }

        [Test]
        public void Generate_MixedPublicAndInternalBases_EmitsMatchingAccessibility()
        {
            const string domain = @"
using JsonSubTypes.Text.Json;

[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(PublicSub), ""sub"")]
public class PublicBase { }
public class PublicSub : PublicBase { }

[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(InternalSub), ""sub"")]
internal class InternalBase { }
internal class InternalSub : InternalBase { }
";
            GeneratorRun run = GeneratorDriverRunner.GetRun(domain);
            AssertNoCompilationErrors(run);

            string? converter = GeneratorDriverRunner.GetGeneratedSource(run, "InternalBaseJsonSubTypesConverter.g.cs");
            Assert.That(converter, Does.Contain("internal sealed class InternalBaseJsonSubTypesConverter"));

            string? publicConverter = GeneratorDriverRunner.GetGeneratedSource(run, "PublicBaseJsonSubTypesConverter.g.cs");
            Assert.That(publicConverter, Does.Contain("public sealed class PublicBaseJsonSubTypesConverter"));

            string? registry = GeneratorDriverRunner.GetGeneratedSource(run, "JsonSubTypesAotConverters.g.cs");
            Assert.That(registry, Does.Contain("public static readonly PublicBaseJsonSubTypesConverter PublicBase"));
            Assert.That(registry, Does.Contain("internal static readonly InternalBaseJsonSubTypesConverter InternalBase"));
        }

        [Test]
        public void Generate_InternalBaseInPresenceMode_Compiles()
        {
            const string domain = @"
using JsonSubTypes.Text.Json;

[JsonSubTypesAotConverter]
[KnownSubTypeWithProperty(typeof(InternalSub), ""Marker"")]
internal class InternalBase { }
internal class InternalSub : InternalBase { public int Marker { get; set; } }
";
            GeneratorRun run = GeneratorDriverRunner.GetRun(domain);
            AssertNoCompilationErrors(run);

            string? converter = GeneratorDriverRunner.GetGeneratedSource(run, "InternalBaseJsonSubTypesConverter.g.cs");
            Assert.That(converter, Does.Contain("internal sealed class InternalBaseJsonSubTypesConverter"));
        }

        private static void AssertNoCompilationErrors(GeneratorRun run)
        {
            string[] errors = run.OutputCompilation.GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => d.ToString()).ToArray();
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }
    }
}
