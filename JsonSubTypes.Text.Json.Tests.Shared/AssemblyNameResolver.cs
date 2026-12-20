using System;
using System.Reflection;
using JsonSubTypes.Text.Json;

namespace JsonSubTypes.Text.Json.Tests.Shared
{
    // Test resolver: explicit opt-in name-based resolution limited to the parent type's assembly,
    // matching the legacy full-name / simple-name / case-insensitive behavior.
    public sealed class AssemblyNameResolver : ISubtypeResolver
    {
        public Type? Resolve(in SubtypeResolutionContext context)
        {
            if (!context.HasDiscriminator || context.DiscriminatorValue is not string name || name.Length == 0)
            {
                return null;
            }

            Type parentType = context.ParentType;
            Assembly assembly = parentType.Assembly;
            Type? type = assembly.GetType(name, false, true);
            if (type == null && parentType.FullName is { } fullName)
            {
                string prefix = fullName[..^parentType.Name.Length];
                type = assembly.GetType(prefix + name, false, true);
            }

            if (type == null
                || !parentType.IsAssignableFrom(type)
                || type.IsAbstract
                || type.IsInterface
                || type.ContainsGenericParameters)
            {
                return null;
            }

            return type;
        }
    }
}
