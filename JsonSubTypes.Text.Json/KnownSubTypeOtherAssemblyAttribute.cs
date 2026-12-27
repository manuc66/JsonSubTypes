using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace JsonSubTypes.Text.Json;

/// <summary>
/// Declares another assembly to search, in addition to the base type's own assembly, for
/// explicitly self-declared types (<see cref="KnownSubTypeOfAttribute"/>) when resolving a
/// subtype by type name for the decorated polymorphic base type. The assembly is referenced by
/// name so the base type does not need a compile-time reference to it, which is what keeps the
/// plugin pattern cycle-free: the plugin references the base, the base merely names the plugin.
/// </summary>
/// <remarks>
/// <para>
/// Only types assignable from the base type and carrying
/// <see cref="KnownSubTypeOfAttribute"/> for that base type take part in name-based resolution;
/// arbitrary types present in the searched assembly are never instantiated. An application
/// resolver set with <see cref="JsonSubTypeConverterAttribute.ResolverType"/> or
/// <see cref="JsonSubtypesConverterBuilder.ResolveSubtypeBy(SubtypeResolver)"/> replaces this
/// built-in lookup.
/// </para>
/// <para>
/// This attribute replaces the global <c>JsonSubTypesTypeResolution.AddAssembly</c> registry,
/// which leaked state across serialization profiles. Declaring the assembly on the base type
/// keeps resolution per base type; only the declared assembly names are cached (in a weak table
/// keyed by the base type), and loaded assemblies are resolved on use, so a plugin loaded later
/// is found and collectible assemblies are not pinned by the cache.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
public class KnownSubTypeOtherAssemblyAttribute(string assemblyName) : Attribute
{
    public string AssemblyName { get; } = assemblyName;
}

internal static class OtherAssemblyTypeResolution
{
    // Cache only the assembly *names* declared on the base type, keyed weakly by the base type.
    // Assembly instances are resolved on each call instead: caching them in a process-wide
    // dictionary pinned collectible plugin assemblies and permanently cached a miss when the
    // plugin was loaded after the base type was first used.
    private static readonly ConditionalWeakTable<TypeInfo, string[]> DeclaredAssemblyNames = new();

    public static string[] GetDeclaredAssemblyNames(TypeInfo baseType)
    {
        return DeclaredAssemblyNames.GetValue(baseType, static type =>
        {
            List<string> names = [];
            foreach (object attribute in type.GetCustomAttributes(false))
            {
                if (attribute is KnownSubTypeOtherAssemblyAttribute otherAssembly
                    && !string.IsNullOrEmpty(otherAssembly.AssemblyName)
                    && !names.Contains(otherAssembly.AssemblyName))
                {
                    names.Add(otherAssembly.AssemblyName);
                }
            }

            return [.. names];
        });
    }

    public static Assembly? FindLoadedAssembly(string assemblyName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (string.Equals(assembly.GetName().Name, assemblyName, StringComparison.Ordinal))
            {
                return assembly;
            }
        }

        return null;
    }
}
