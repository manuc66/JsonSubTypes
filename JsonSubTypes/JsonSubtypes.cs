using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
#if (!NETSTANDARD1_3)
using TypeInfo = System.Type;

#else
using System.Reflection;
#endif
#if !NET35
using System.Collections.Concurrent;
#endif

namespace JsonSubTypes
{
    //  MIT License
    //
    //  Copyright (c) 2017 Emmanuel Counasse
    //
    //  Permission is hereby granted, free of charge, to any person obtaining a copy
    //  of this software and associated documentation files (the "Software"), to deal
    //  in the Software without restriction, including without limitation the rights
    //  to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    //  copies of the Software, and to permit persons to whom the Software is
    //  furnished to do so, subject to the following conditions:
    //
    //  The above copyright notice and this permission notice shall be included in all
    //  copies or substantial portions of the Software.
    //
    //  THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    //  IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    //  FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    //  AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    //  LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
    //  OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
    //  SOFTWARE.

    /// <summary>
    /// A JSON converter that deserializes a polymorphic hierarchy from a discriminator property.
    /// The concrete subtype is resolved from an explicit mapping (<see cref="KnownSubTypeAttribute"/>)
    /// or, when no mapping is declared and name-based resolution is opted in, by matching the
    /// discriminator string against a type name.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Name-based resolution (disabled by default; opt in only with the unsafe
    /// <see cref="NameBasedResolutionMode"/> option or
    /// <see cref="JsonSubtypesConverterBuilder.AllowUnsafeNameBasedResolution"/>) is used only when no
    /// <see cref="KnownSubTypeAttribute"/> mapping is declared. It instantiates
    /// the type whose name matches the discriminator, provided it is assignable from the polymorphic
    /// base type and lives in the base type's assembly. Any such type present in that assembly can
    /// be instantiated with attacker-controlled JSON.
    /// </para>
    /// <para>
    /// Do not opt in to name-based resolution for a hierarchy exposed to untrusted JSON without
    /// validating the payload upstream; prefer an explicit <see cref="KnownSubTypeAttribute"/> mapping
    /// whenever the discriminator can come from outside your own code.
    /// </para>
    /// </remarks>
    public class JsonSubtypes : JsonConverter
    {
        [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true)]
        public class KnownSubTypeAttribute : Attribute
        {
            public Type SubType { get; }
            public object AssociatedValue { get; }

            public KnownSubTypeAttribute(Type subType, object associatedValue)
            {
                SubType = subType;
                AssociatedValue = associatedValue;
            }
        }

        [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface)]
        public class FallBackSubTypeAttribute : Attribute
        {
            public Type SubType { get; }

            public FallBackSubTypeAttribute(Type subType)
            {
                SubType = subType;
            }
        }

        [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, AllowMultiple = true)]
        public class KnownSubTypeWithPropertyAttribute : Attribute
        {
            public Type SubType { get; }
            public string PropertyName { get; }
            public bool StopLookupOnMatch { get; set; }

            public KnownSubTypeWithPropertyAttribute(Type subType, string propertyName)
            {
                SubType = subType;
                PropertyName = propertyName;
            }
        }

        protected readonly string JsonDiscriminatorPropertyName;
        protected readonly bool AllowNameBasedResolution;

        internal Action<UnresolvedSubtypeInfo> OnUnresolvedSubtype { get; set; }

        [ThreadStatic] private static bool _isInsideRead;

        [ThreadStatic] private static JsonReader _reader;

#if NET35
        private static readonly Dictionary<TypeInfo, IEnumerable<object>> _attributesCache = new Dictionary<TypeInfo, IEnumerable<object>>();
        private static readonly Dictionary<TypeInfo, NullableDictionary<object, Type>> _subTypeMappingCache = new Dictionary<TypeInfo, NullableDictionary<object, Type>>();
        private static readonly Dictionary<TypeInfo, List<TypeWithPropertyMatchingAttributes>> _typesByPropertyPresenceCache = new Dictionary<TypeInfo, List<TypeWithPropertyMatchingAttributes>>();
#else
        private static readonly ConcurrentDictionary<TypeInfo, IEnumerable<object>> _attributesCache = new ConcurrentDictionary<TypeInfo, IEnumerable<object>>();
        private static readonly Func<TypeInfo, IEnumerable<object>> _getCustomAttributes = ti => ti.GetCustomAttributes(false);
        private static readonly ConcurrentDictionary<TypeInfo, NullableDictionary<object, Type>> _subTypeMappingCache = new ConcurrentDictionary<TypeInfo, NullableDictionary<object, Type>>();
        private static readonly ConcurrentDictionary<TypeInfo, List<TypeWithPropertyMatchingAttributes>> _typesByPropertyPresenceCache = new ConcurrentDictionary<TypeInfo, List<TypeWithPropertyMatchingAttributes>>();
#endif

        public override bool CanRead
        {
            get
            {
                if (!_isInsideRead)
                    return true;

                return _reader.Depth != 0;
            }
        }

        public override bool CanWrite => false;

        public JsonSubtypes()
        {
        }

        public JsonSubtypes(string jsonDiscriminatorPropertyName) : this(jsonDiscriminatorPropertyName, false)
        {
        }

#pragma warning disable CS0618
        public JsonSubtypes(string jsonDiscriminatorPropertyName, NameBasedResolutionMode nameBasedResolution)
            : this(jsonDiscriminatorPropertyName, nameBasedResolution == NameBasedResolutionMode.Unsafe)
#pragma warning restore CS0618
        {
        }

        protected JsonSubtypes(string jsonDiscriminatorPropertyName, bool allowNameBasedResolution)
        {
            JsonDiscriminatorPropertyName = jsonDiscriminatorPropertyName;
            AllowNameBasedResolution = allowNameBasedResolution;
        }

        public override bool CanConvert(Type objectType)
        {
            return false;
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            throw new NotImplementedException();
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue,
            JsonSerializer serializer)
        {
            return ReadJson(reader, objectType, serializer);
        }

        private object ReadJson(JsonReader reader, Type objectType, JsonSerializer serializer)
        {
            while (reader.TokenType == JsonToken.Comment)
                reader.Read();

            object value;
            switch (reader.TokenType)
            {
                case JsonToken.Null:
                    value = null;
                    break;
                case JsonToken.StartObject:
                    value = ReadObject(reader, objectType, serializer);
                    break;
                case JsonToken.StartArray:
                {
                    var elementType = GetElementType(objectType);
                    if (elementType == null)
                    {
                        throw CreateJsonReaderException(reader, $"Impossible to read JSON array to fill type: {objectType.Name}");
                    }

                    value = ReadArray(reader, objectType, elementType, serializer);
                    break;
                }
                default:
                    throw CreateJsonReaderException(reader, $"Unrecognized token: {reader.TokenType}");
            }

            return value;
        }

        private static JsonReaderException CreateJsonReaderException(JsonReader reader, string message)
        {
            var lineNumber = 0;
            var linePosition = 0;
            if (reader is IJsonLineInfo lineInfo && lineInfo.HasLineInfo())
            {
                lineNumber = lineInfo.LineNumber;
                linePosition = lineInfo.LinePosition;
            }

            return new JsonReaderException(message, reader.Path, lineNumber, linePosition, null);
        }

        private IList ReadArray(JsonReader reader, Type targetType, Type elementType, JsonSerializer serializer)
        {
            var list = CreateCompatibleList(targetType, elementType);
            while (reader.Read() && reader.TokenType != JsonToken.EndArray)
            {
                list.Add(ReadJson(reader, elementType, serializer));
            }

            if (!targetType.IsArray)
                return list;

            var array = Array.CreateInstance(elementType, list.Count);
            list.CopyTo(array, 0);
            return array;
        }

        private static IList CreateCompatibleList(Type targetContainerType, Type elementType)
        {
            var typeInfo = ToTypeInfo(targetContainerType);
            if (typeInfo.IsArray || typeInfo.IsAbstract)
            {
                return (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType));
            }

            return (IList)Activator.CreateInstance(targetContainerType);
        }

        private static Type GetElementType(Type arrayOrGenericContainer)
        {
            if (arrayOrGenericContainer.IsArray)
            {
                return arrayOrGenericContainer.GetElementType();
            }

            var genericTypeArguments = GetGenericTypeArguments(arrayOrGenericContainer);
            return genericTypeArguments.FirstOrDefault();
        }

        private object ReadObject(JsonReader reader, Type objectType, JsonSerializer serializer)
        {
            var prevDateParseHandling = reader.DateParseHandling;
            reader.DateParseHandling = DateParseHandling.None;
            var jObject = JObject.Load(reader);
            reader.DateParseHandling = prevDateParseHandling;

            var targetType = GetType(jObject, objectType, serializer) ?? objectType;

            return ThreadStaticReadObject(reader, serializer, jObject, targetType);
        }

        private static JsonReader CreateAnotherReader(JToken jToken, JsonReader reader)
        {
            var jObjectReader = new JTokenReader(jToken, reader.Path);
            jObjectReader.Culture = reader.Culture;
            jObjectReader.CloseInput = reader.CloseInput;
            jObjectReader.SupportMultipleContent = reader.SupportMultipleContent;
            jObjectReader.DateTimeZoneHandling = reader.DateTimeZoneHandling;
            jObjectReader.FloatParseHandling = reader.FloatParseHandling;
            jObjectReader.DateFormatString = reader.DateFormatString;
            jObjectReader.DateParseHandling = reader.DateParseHandling;
            jObjectReader.MaxDepth = reader.MaxDepth;
            return jObjectReader;
        }

        private Type ResolveType(JObject jObject, Type parentType, JsonSerializer serializer,
            Action<UnresolvedSubtypeInfo> onUnresolvedSubtype = null)
        {
            Type resolvedType;
            if (JsonDiscriminatorPropertyName == null)
            {
                resolvedType = GetTypeByPropertyPresence(jObject, parentType);
            }
            else
            {
                resolvedType = GetTypeFromDiscriminatorValue(jObject, parentType, serializer);
            }

            if (resolvedType != null)
            {
                return resolvedType;
            }

            Type fallbackSubtype = GetFallbackSubType(parentType);
            NotifyUnresolvedSubtype(jObject, parentType, fallbackSubtype, OnUnresolvedSubtype ?? onUnresolvedSubtype);
            return fallbackSubtype;
        }

        private void NotifyUnresolvedSubtype(JObject jObject, Type parentType, Type fallbackSubtype,
            Action<UnresolvedSubtypeInfo> onUnresolvedSubtype)
        {
            if (onUnresolvedSubtype == null)
            {
                return;
            }

            object discriminatorValue = null;
            bool hasDiscriminator = false;
            if (TryGetDiscriminatorToken(jObject, out JToken discriminatorToken))
            {
                hasDiscriminator = true;
                discriminatorValue = NormalizeDiscriminatorValue(discriminatorToken);
            }

            onUnresolvedSubtype(new UnresolvedSubtypeInfo(parentType, JsonDiscriminatorPropertyName,
                discriminatorValue, hasDiscriminator, fallbackSubtype));
        }

        private Type GetType(JObject jObject, Type parentType, JsonSerializer serializer)
        {
            // Single-level resolution is the common case: resolve once with this converter and
            // only enter the nested walk (converter scan, list, cycle-protection set) when the
            // resolved type carries its own resolver, i.e. for multi-level hierarchies.
            Type targetType = ResolveType(jObject, parentType, serializer);
            if (targetType == null || targetType == parentType)
            {
                return targetType ?? parentType;
            }

            JsonSubtypes lastTypeResolver = this;
            JsonSubtypes currentTypeResolver = GetTypeResolver(ToTypeInfo(targetType),
                serializer.Converters.OfType<JsonSubtypes>().Where(c => c != this));
            if (currentTypeResolver == null)
            {
                return CloseGenericSubtype(targetType, parentType);
            }

            var visitedTypes = new HashSet<Type> { parentType, targetType };
            var jsonConverterCollection = serializer.Converters.OfType<JsonSubtypes>().Where(c => c != this).ToList();
            while (currentTypeResolver != null && currentTypeResolver != lastTypeResolver)
            {
                targetType = currentTypeResolver.ResolveType(jObject, targetType, serializer, OnUnresolvedSubtype);
                if (!visitedTypes.Add(targetType))
                {
                    break;
                }

                lastTypeResolver = currentTypeResolver;
                jsonConverterCollection = jsonConverterCollection.Where(c => c != currentTypeResolver).ToList();
                currentTypeResolver = GetTypeResolver(ToTypeInfo(targetType), jsonConverterCollection);
            }

            return CloseGenericSubtype(targetType, parentType);
        }

        private static Type CloseGenericSubtype(Type targetType, Type parentType)
        {
            if (targetType != null && ToTypeInfo(targetType).IsGenericTypeDefinition && !ToTypeInfo(parentType).IsGenericTypeDefinition)
            {
                Type[] parentTypeArguments = GetGenericTypeArguments(parentType).ToArray();
                if (GetGenericTypeParameterCount(targetType) != parentTypeArguments.Length)
                {
                    throw new JsonSerializationException(
                        "Could not close generic subtype " + targetType.FullName + " with the generic arguments of " +
                        parentType.FullName + ": different number of generic parameters.");
                }

                return ToTypeInfo(targetType).MakeGenericType(parentTypeArguments);
            }

            return targetType;
        }

        private JsonSubtypes GetTypeResolver(TypeInfo targetType, IEnumerable<JsonSubtypes> jsonConverterCollection)
        {
            if (targetType == null)
            {
                return null;
            }

            var jsonConverterAttribute = GetAttribute<JsonConverterAttribute>(targetType);
            if (jsonConverterAttribute != null && ToTypeInfo(typeof(JsonSubtypes)).IsAssignableFrom(ToTypeInfo(jsonConverterAttribute.ConverterType)))
            {
                return (JsonSubtypes)Activator.CreateInstance(jsonConverterAttribute.ConverterType, jsonConverterAttribute.ConverterParameters);
            }

            return jsonConverterCollection
                .FirstOrDefault(c => c.CanConvert(ToType(targetType)));
        }

        private Type GetTypeByPropertyPresence(JObject jObject, Type parentType)
        {
            var knownSubTypeAttributes = GetTypesByPropertyPresence(parentType);

            HashSet<Type> typesFound = new HashSet<Type>();

            foreach (TypeWithPropertyMatchingAttributes knownTypeItem in knownSubTypeAttributes)
            {
                Type matchingKnownType = null;

                if (TryGetValueInJson(jObject, knownTypeItem.JsonPropertyName, out JToken _))
                {
                    matchingKnownType = knownTypeItem.Type;
                }
                else
                {
                    JToken token = jObject.SelectToken(knownTypeItem.JsonPropertyName);
                    if (token != null)
                    {
                        matchingKnownType = knownTypeItem.Type;
                    }
                }

                if (matchingKnownType == null)
                    continue;

                if (knownTypeItem.StopLookupOnMatch)
                    return knownTypeItem.Type;

                typesFound.Add(matchingKnownType);
            }

            if (typesFound.Count > 1)
            {
                throw new JsonSerializationException(
                    "Ambiguous type resolution, expected only one type but got: " +
                    string.Join(", ", typesFound.Select(t => t.FullName).ToArray())
                );
            }

            return typesFound.SingleOrDefault();
        }

        internal virtual List<TypeWithPropertyMatchingAttributes> GetTypesByPropertyPresence(Type parentType)
        {
            var typeInfo = ToTypeInfo(parentType);
#if NET35
            lock (_typesByPropertyPresenceCache)
            {
                if (_typesByPropertyPresenceCache.TryGetValue(typeInfo, out var res))
                    return res;

                res = GetAttributes<KnownSubTypeWithPropertyAttribute>(typeInfo)
                    .Select(a => new TypeWithPropertyMatchingAttributes(a.SubType, a.PropertyName, a.StopLookupOnMatch))
                    .ToList();
                _typesByPropertyPresenceCache.Add(typeInfo, res);

                return res;
            }
#else
            return _typesByPropertyPresenceCache.GetOrAdd(typeInfo,
                ti => GetAttributes<KnownSubTypeWithPropertyAttribute>(ti)
                    .Select(a => new TypeWithPropertyMatchingAttributes(a.SubType, a.PropertyName, a.StopLookupOnMatch))
                    .ToList());
#endif
        }

        private bool TryGetDiscriminatorToken(JObject jObject, out JToken discriminatorToken)
        {
            if (JsonDiscriminatorPropertyName == null)
            {
                discriminatorToken = null;
                return false;
            }

            if (!TryGetValueInJson(jObject, JsonDiscriminatorPropertyName, out discriminatorToken))
            {
                discriminatorToken = jObject.SelectToken(JsonDiscriminatorPropertyName);
            }

            return discriminatorToken != null;
        }

        private static object NormalizeDiscriminatorValue(JToken discriminatorToken)
        {
            switch (discriminatorToken.Type)
            {
                case JTokenType.Null:
                case JTokenType.Undefined:
                    return null;
                case JTokenType.String:
                    return discriminatorToken.Value<string>();
                case JTokenType.Integer:
                case JTokenType.Float:
                    return discriminatorToken.ToObject<object>();
                case JTokenType.Boolean:
                    return discriminatorToken.Value<bool>();
                default:
                    return discriminatorToken.ToString(Formatting.None);
            }
        }

        private Type GetTypeFromDiscriminatorValue(JObject jObject, Type parentType, JsonSerializer serializer)
        {
            if (!TryGetDiscriminatorToken(jObject, out JToken discriminatorValue))
            {
                return null;
            }

            var typeMapping = GetSubTypeMapping(parentType);
            if (typeMapping.Entries().Any())
            {
                return GetTypeFromMapping(typeMapping, discriminatorValue, serializer);
            }

            if (!AllowNameBasedResolution)
            {
                return null;
            }

            return GetTypeByName(discriminatorValue.Value<string>(), ToTypeInfo(parentType));
        }

        private static bool TryGetValueInJson(IDictionary<string, JToken> jObject, string propertyName, out JToken value)
        {
            if (jObject.TryGetValue(propertyName, out value))
            {
                return true;
            }

            var matchingProperty = jObject
                .Keys
                .FirstOrDefault(jsonProperty => string.Equals(jsonProperty, propertyName, StringComparison.OrdinalIgnoreCase));

            if (matchingProperty == null)
            {
                return false;
            }

            value = jObject[matchingProperty];
            return true;
        }

        private static Type GetTypeByName(string typeName, TypeInfo parentType)
        {
            if (typeName == null)
            {
                return null;
            }

            var insideAssembly = parentType.Assembly;

            var parentTypeFullName = parentType.FullName;

            var typeByName = insideAssembly.GetType(typeName);
            if (parentTypeFullName != null && typeByName == null)
            {
                var searchLocation = parentTypeFullName.Substring(0, parentTypeFullName.Length - parentType.Name.Length);
                typeByName = insideAssembly.GetType(searchLocation + typeName, false, true);
            }

            TypeInfo typeByNameInfo = ToTypeInfo(typeByName);
            if (typeByNameInfo == null)
            {
                return null;
            }

            if (parentType.IsAssignableFrom(typeByNameInfo) || (parentType.IsGenericType && IsSubclassOfRawGeneric(parentType, typeByNameInfo)))
            {
                return typeByName;
            }

            return null;
        }

        static bool IsSubclassOfRawGeneric(TypeInfo generic, TypeInfo toCheck)
        {
            TypeInfo cur = toCheck;
            TypeInfo objectTypeInfo = ToTypeInfo(typeof(object));
            while (generic != cur && toCheck != objectTypeInfo)
            {
                cur = toCheck.IsGenericType ? ToTypeInfo(toCheck.GetGenericTypeDefinition()) : toCheck;
                toCheck = ToTypeInfo(toCheck.BaseType);
            }

            return generic == cur;
        }

        private static Type GetTypeFromMapping(NullableDictionary<object, Type> typeMapping, JToken discriminatorToken, JsonSerializer serializer)
        {
            if (discriminatorToken.Type == JTokenType.Null)
            {
                typeMapping.TryGetValue(null, out Type targetType);

                return targetType;
            }

            var key = typeMapping.NotNullKeys().FirstOrDefault();
            if (key != null)
            {
                var lookupValue = GetLookupValue(key, discriminatorToken, serializer);

                if (typeMapping.TryGetValue(lookupValue, out Type targetType))
                {
                    return targetType;
                }
            }

            return null;
        }

        private static object GetLookupValue(object key, JToken discriminatorToken, JsonSerializer serializer)
        {
            // Fast path for the dominant string/int mappings, taken only when no converter
            // registered on the serializer handles the key type: a custom converter must keep
            // the serializer-aware ToObject path, mirroring the discriminator write path.
            if (key is string || key is int)
            {
                Type keyType = key.GetType();
                bool hasConverter = false;
                IList<JsonConverter> converters = serializer.Converters;
                for (int i = 0; i < converters.Count; i++)
                {
                    if (converters[i].CanConvert(keyType))
                    {
                        hasConverter = true;
                        break;
                    }
                }

                if (!hasConverter)
                {
                    if (key is string && discriminatorToken.Type == JTokenType.String)
                    {
                        return discriminatorToken.Value<string>();
                    }

                    if (key is int && discriminatorToken.Type == JTokenType.Integer)
                    {
                        return discriminatorToken.Value<int>();
                    }
                }
            }

            return discriminatorToken.ToObject(key.GetType(), serializer);
        }

        internal virtual NullableDictionary<object, Type> GetSubTypeMapping(Type type)
        {
            var typeInfo = ToTypeInfo(type);
#if NET35
            lock (_subTypeMappingCache)
            {
                if (_subTypeMappingCache.TryGetValue(typeInfo, out var res))
                    return res;

                res = BuildAttributeSubTypeMapping(typeInfo);
                _subTypeMappingCache.Add(typeInfo, res);

                return res;
            }
#else
            return _subTypeMappingCache.GetOrAdd(typeInfo, BuildAttributeSubTypeMapping);
#endif
        }

        private static NullableDictionary<object, Type> BuildAttributeSubTypeMapping(TypeInfo typeInfo)
        {
            var dictionary = new NullableDictionary<object, Type>();

            GetAttributes<KnownSubTypeAttribute>(typeInfo)
                .ToList()
                .ForEach(x => dictionary.Add(x.AssociatedValue, x.SubType));

            return dictionary;
        }

        internal virtual Type GetFallbackSubType(Type type)
        {
            return GetAttribute<FallBackSubTypeAttribute>(ToTypeInfo(type))?.SubType;
        }

        private static object ThreadStaticReadObject(JsonReader reader, JsonSerializer serializer, JToken jToken, Type targetType)
        {
            _reader = CreateAnotherReader(jToken, reader);
            _isInsideRead = true;
            try
            {
                return serializer.Deserialize(_reader, targetType);
            }
            finally
            {
                _isInsideRead = false;
            }
        }

        private static IEnumerable<object> GetAttributes(TypeInfo typeInfo)
        {
#if NET35
            lock (_attributesCache)
            {
                if (_attributesCache.TryGetValue(typeInfo, out var res))
                    return res;

                res = typeInfo.GetCustomAttributes(false);
                _attributesCache.Add(typeInfo, res);

                return res;
            }
#else
            return _attributesCache.GetOrAdd(typeInfo, _getCustomAttributes);
#endif
        }

        private static IEnumerable<T> GetAttributes<T>(TypeInfo typeInfo) where T : Attribute
        {
            return GetAttributes(typeInfo)
                .OfType<T>();
        }

        private static T GetAttribute<T>(TypeInfo typeInfo) where T : Attribute
        {
            return GetAttributes<T>(typeInfo).FirstOrDefault();
        }

        private static IEnumerable<Type> GetGenericTypeArguments(Type type)
        {
#if (NET35 || NET40)
            return type.GetGenericArguments();
#else
            return type.GenericTypeArguments;
#endif
        }

        private static int GetGenericTypeParameterCount(Type type)
        {
#if (NETSTANDARD1_3)
            return type.GetTypeInfo().GenericTypeParameters.Length;
#else
            return type.GetGenericArguments().Length;
#endif
        }

        internal static TypeInfo ToTypeInfo(Type type)
        {
#if (!NETSTANDARD1_3)
            return type;
#else
            return type?.GetTypeInfo();
#endif
        }

        internal static Type ToType(TypeInfo typeInfo)
        {
#if (!NETSTANDARD1_3)
            return typeInfo;
#else
            return typeInfo?.AsType();
#endif
        }
    }
}
