#nullable enable
using System.Linq;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace JsonSubTypes.Text.Json.Aot.Generator.Tests
{
    // Compile-check matrix: the generated converter is a top-level type in a separate
    // source file, so only certain type shapes can be named by the generated code.
    [TestFixture]
    public class BaseTypeShapeTests
    {
        private const string InternalTopLevelBase = @"
using JsonSubTypes.Text.Json;
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), ""sub"")]
internal abstract class Base { }
internal sealed class Sub : Base { }
";

        private const string InternalNestedInInternalOuter = @"
using JsonSubTypes.Text.Json;
internal static class Outer
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    public class Base { }
    public class Sub : Base { }
}
";

        private const string ProtectedInternalNestedBase = @"
using JsonSubTypes.Text.Json;
public class Outer
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    protected internal class Base { }
    protected internal class Sub : Base { }
}
";

        private const string InternalInterfaceBase = @"
using JsonSubTypes.Text.Json;
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), ""sub"")]
internal interface Base { }
internal sealed class Sub : Base { }
";

        private const string InternalEnumDiscriminator = @"
using JsonSubTypes.Text.Json;
internal enum Kind { A }
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), Kind.A)]
public class Base { }
public class Sub : Base { }
";

        private const string InternalPropertyTypeAndInternalCtor = @"
using JsonSubTypes.Text.Json;
internal class Payload { public int X { get; set; } }
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), ""sub"")]
internal class Base
{
    internal Base() { }
    public Payload? P { get; set; }
}
internal class Sub : Base { }
";

        private const string GenericClosedSubtype = @"
using JsonSubTypes.Text.Json;
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub<int>), ""sub"")]
public class Base { }
public class Sub<T> : Base { }
";

        private const string SameShortNameMixedAccessibility = @"
using JsonSubTypes.Text.Json;
public class A
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    internal class Base { }
    internal class Sub : Base { }
}
public class B
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    public class Base { }
    public class Sub : Base { }
}
";

        private const string PrivateNestedBase = @"
using JsonSubTypes.Text.Json;
public class Outer
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    private class Base { }
    private class Sub : Base { }
}
";

        private const string ProtectedNestedBase = @"
using JsonSubTypes.Text.Json;
public class Outer
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    protected class Base { }
    protected class Sub : Base { }
}
";

        private const string PrivateProtectedNestedBase = @"
using JsonSubTypes.Text.Json;
public class Outer
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    private protected class Base { }
    private protected class Sub : Base { }
}
";

        private const string FileLocalBase = @"
using JsonSubTypes.Text.Json;
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), ""sub"")]
file class Base { }
file class Sub : Base { }
";

        private const string OpenGenericBase = @"
using JsonSubTypes.Text.Json;
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), ""sub"")]
public class Base<T> { }
public class Sub : Base<int> { }
";

        private const string BaseInsideOpenGenericOuter = @"
using JsonSubTypes.Text.Json;
public class Outer<T>
{
    [JsonSubTypesAotConverter(""type"")]
    [KnownSubType(typeof(Sub), ""sub"")]
    public class Base { }
    public class Sub : Base { }
}
";

        private const string StaticBase = @"
using JsonSubTypes.Text.Json;
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), ""sub"")]
public static class Base { }
public class Sub { }
";

        private const string PrivateEnumDiscriminator = @"
using JsonSubTypes.Text.Json;
public class Holder { private enum Kind { A } }
[JsonSubTypesAotConverter(""type"")]
[KnownSubType(typeof(Sub), Holder.Kind.A)]
public class Base { }
public class Sub : Base { }
";

        private const string PrivateTypeInPropertyRegistration = @"
using JsonSubTypes.Text.Json;
public class Holder { private class Hidden { public int Marker { get; set; } } }
[JsonSubTypesAotConverter]
[KnownSubTypeWithProperty(typeof(Holder.Hidden), ""Marker"")]
public class Base { }
";

        private const string PrivateTypeInFallbackRegistration = @"
using JsonSubTypes.Text.Json;
public class Holder { private class Hidden : Base { } }
[JsonSubTypesAotConverter(""type"")]
[FallbackSubType(typeof(Holder.Hidden))]
public class Base { }
";

        [TestCase(InternalTopLevelBase)]
        [TestCase(InternalNestedInInternalOuter)]
        [TestCase(ProtectedInternalNestedBase)]
        [TestCase(InternalInterfaceBase)]
        [TestCase(InternalEnumDiscriminator)]
        [TestCase(InternalPropertyTypeAndInternalCtor)]
        [TestCase(GenericClosedSubtype)]
        [TestCase(SameShortNameMixedAccessibility)]
        public void SupportedShape_CompilesWithoutErrors(string source)
        {
            GeneratorRun run = GeneratorDriverRunner.GetRun(source);

            string[] errors = GetCompilerErrors(run)
                .Concat(GetGeneratorErrors(run).Select(d => d.ToString())).ToArray();
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        [TestCase(PrivateNestedBase)]
        [TestCase(ProtectedNestedBase)]
        [TestCase(PrivateProtectedNestedBase)]
        [TestCase(FileLocalBase)]
        [TestCase(OpenGenericBase)]
        [TestCase(BaseInsideOpenGenericOuter)]
        [TestCase(StaticBase)]
        public void UnsupportedShape_ReportsJSTAOT004WithoutCascadingErrors(string source)
        {
            GeneratorRun run = GeneratorDriverRunner.GetRun(source);

            Diagnostic[] generatorErrors = GetGeneratorErrors(run);
            Assert.That(generatorErrors.Length, Is.EqualTo(1), string.Join("\n", generatorErrors.Select(d => d.ToString())));
            Assert.That(generatorErrors[0].Id, Is.EqualTo("JSTAOT004"));
            Assert.That(run.DriverResults.Results.Where(r => r.Exception != null), Is.Empty,
                "the generator must not throw");
            Assert.That(run.DriverResults.Results.SelectMany(r => r.GeneratedSources), Is.Empty,
                "no converter should be emitted for an unsupported base");

            // CS0416 is the C# error on [KnownSubType(typeof(Outer<T>.Sub), ...)] itself;
            // no generated-code errors (CS0122/CS0400/CS0246/CS0718/...) should follow.
            string[] compilerErrors = GetCompilerErrors(run)
                .Where(e => !e.Contains("CS0416")).ToArray();
            Assert.That(compilerErrors, Is.Empty, string.Join("\n", compilerErrors));
        }

        [TestCase(PrivateEnumDiscriminator)]
        [TestCase(PrivateTypeInPropertyRegistration)]
        [TestCase(PrivateTypeInFallbackRegistration)]
        public void UnbindableAttributeArguments_DoNotCrashGenerator(string source)
        {
            GeneratorRun run = GeneratorDriverRunner.GetRun(source);

            Assert.That(run.DriverResults.Results.Where(r => r.Exception != null), Is.Empty,
                "the generator must not throw on unbindable attribute arguments");
            Assert.That(run.DriverResults.Diagnostics.Select(d => d.Id), Does.Not.Contain("CS8785"));

            string[] errors = GetCompilerErrors(run);
            Assert.That(errors.Any(e => e.Contains("CS0122")), Is.True, string.Join("\n", errors));
        }

        private static Diagnostic[] GetGeneratorErrors(GeneratorRun run) =>
            run.DriverResults.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();

        private static string[] GetCompilerErrors(GeneratorRun run) => run.OutputCompilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString()).ToArray();
    }
}
