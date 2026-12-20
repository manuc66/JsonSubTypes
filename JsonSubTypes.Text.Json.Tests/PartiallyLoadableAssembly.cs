using System;
using System.Reflection;

namespace JsonSubTypes.Tests
{
    // Assembly fake whose GetTypes() throws ReflectionTypeLoadException with both loadable and
    // unloadable (null) entries, like an assembly with an optional dependency that is missing.
    internal sealed class PartiallyLoadableAssembly : Assembly
    {
        private readonly Type[] _types;
        private readonly AssemblyName _name = new("JsonSubTypes.Tests.PartiallyLoadable");

        public PartiallyLoadableAssembly(Type[] types)
        {
            _types = types;
        }

        public override string FullName => _name.FullName;

        public override string Location => string.Empty;

        public override bool IsDynamic => false;

        public override bool IsCollectible => false;

        public override MethodInfo EntryPoint => null;

        public override Module ManifestModule => throw new NotSupportedException();

        public override AssemblyName GetName(bool copiedName) => _name;

        public override AssemblyName GetName() => _name;

        public override Type GetType(string name, bool throwOnError, bool ignoreCase) => throw new NotSupportedException();

        public override Type[] GetTypes() => throw new ReflectionTypeLoadException(_types, [new TypeLoadException()]);

        public override Type[] GetExportedTypes() => throw new NotSupportedException();

        public override Module GetModule(string name) => throw new NotSupportedException();

        public override Module[] GetModules(bool getResourceModules) => throw new NotSupportedException();

        public override Module[] GetLoadedModules(bool getResourceModules) => throw new NotSupportedException();

        public override AssemblyName[] GetReferencedAssemblies() => [];

        public override Type GetType(string name) => throw new NotSupportedException();

        public override Type GetType(string name, bool throwOnError) => throw new NotSupportedException();

        public override bool Equals(object o) => ReferenceEquals(this, o);

        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        public override string ToString() => FullName;
    }
}
