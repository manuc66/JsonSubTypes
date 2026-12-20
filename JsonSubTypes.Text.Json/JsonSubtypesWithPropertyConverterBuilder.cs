using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;

namespace JsonSubTypes.Text.Json;

[RequiresUnreferencedCode("JsonSubtypesWithPropertyConverterBuilder uses reflection to instantiate converters.")]
[RequiresDynamicCode("JsonSubtypesWithPropertyConverterBuilder requires dynamic code to construct generic converter types.")]
public class JsonSubtypesWithPropertyConverterBuilder
{
    private readonly Type _baseType;
    private readonly Dictionary<string, TypeWithPropertyMatchingAttributes> _types = new();
    private Type? _fallbackType;
    private Action<UnresolvedSubtypeInfo>? _onUnresolvedSubtype;

    private JsonSubtypesWithPropertyConverterBuilder(Type baseType)
    {
        _baseType = baseType;
    }

    public static JsonSubtypesWithPropertyConverterBuilder Of(Type baseType)
    {
        return new JsonSubtypesWithPropertyConverterBuilder(baseType);
    }

    public static JsonSubtypesWithPropertyConverterBuilder Of<T>()
    {
        return new JsonSubtypesWithPropertyConverterBuilder(typeof(T));
    }

    public JsonSubtypesWithPropertyConverterBuilder RegisterSubtypeWithProperty(Type subtype, string propertyName,
        bool stopLookupOnMatch)
    {
        _types.Add(propertyName, new TypeWithPropertyMatchingAttributes(subtype, propertyName, stopLookupOnMatch));
        return this;
    }

    public JsonSubtypesWithPropertyConverterBuilder RegisterSubtypeWithProperty(Type subtype, string propertyName)
    {
        return RegisterSubtypeWithProperty(subtype, propertyName, false);
    }

    public JsonSubtypesWithPropertyConverterBuilder RegisterSubtypeWithProperty<T>(string propertyName)
    {
        return RegisterSubtypeWithProperty(typeof(T), propertyName);
    }

    public JsonSubtypesWithPropertyConverterBuilder SetFallbackSubtype(Type fallbackSubtype)
    {
        _fallbackType = fallbackSubtype;
        return this;
    }

    public JsonSubtypesWithPropertyConverterBuilder SetFallbackSubtype<T>()
    {
        return SetFallbackSubtype(typeof(T));
    }

    /// <summary>
    /// Adds an assembly whose self-declared subtypes are registered by property presence. Types
    /// in the assembly that carry <c>[KnownSubTypeWithPropertyOf(base, "Property")]</c> are added
    /// as subtypes of the base type, identified by the presence of that property in the JSON.
    /// </summary>
    public JsonSubtypesWithPropertyConverterBuilder RegisterSubtypeAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            // Skip unloadable types; a self-declared subtype must be loadable to be instantiated.
            types = e.Types.Where(t => t != null).Cast<Type>().ToArray();
        }

        foreach (Type type in types)
        {
            foreach (KnownSubTypeWithPropertyOfAttribute attribute in type.GetCustomAttributes<KnownSubTypeWithPropertyOfAttribute>(inherit: false))
            {
                if (attribute.BaseType != _baseType)
                {
                    continue;
                }

                if (!_baseType.IsAssignableFrom(type) || type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
                {
                    throw new InvalidOperationException(
                        $"{type.FullName} declares [KnownSubTypeWithPropertyOf(typeof({_baseType.FullName}), ...)] but is not a concrete subtype of {_baseType.FullName}.");
                }

                if (string.IsNullOrEmpty(attribute.PropertyName))
                {
                    throw new InvalidOperationException(
                        $"{type.FullName} declares [KnownSubTypeWithPropertyOf(typeof({_baseType.FullName}), ...)] without a property name.");
                }

                _types.Add(attribute.PropertyName, new TypeWithPropertyMatchingAttributes(type, attribute.PropertyName, attribute.StopLookupOnMatch));
            }
        }

        return this;
    }

    public JsonSubtypesWithPropertyConverterBuilder OnUnresolvedSubtype(Action<UnresolvedSubtypeInfo> onUnresolvedSubtype)
    {
        _onUnresolvedSubtype = onUnresolvedSubtype;
        return this;
    }

    [RequiresUnreferencedCode("JsonSubTypes.Text.Json uses reflection to create the subtype converter.")]
    [RequiresDynamicCode("JsonSubTypes.Text.Json uses reflection to create the subtype converter.")]
    public JsonConverter Build()
    {
        Type converterType = typeof(JsonSubtypes<>).MakeGenericType(_baseType);
        ConstructorInfo? constructor = converterType.GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
            [
                typeof(string),
                typeof(NullableDictionary<object, Type>),
                typeof(List<TypeWithPropertyMatchingAttributes>),
                typeof(Type),
                typeof(bool),
                typeof(bool),
                typeof(SubtypeResolver),
                typeof(Action<UnresolvedSubtypeInfo>),
                typeof(Assembly[])
            ], null);
        if (constructor == null)
        {
            throw new InvalidOperationException(
                $"Unable to locate the expected internal constructor of {converterType.FullName}. The builder and converter constructor signatures are out of sync.");
        }

        return (JsonConverter)constructor.Invoke(
            [null, null, _types.Values.ToList(), _fallbackType, false, false, null, _onUnresolvedSubtype, Array.Empty<Assembly>()]);
    }
}
