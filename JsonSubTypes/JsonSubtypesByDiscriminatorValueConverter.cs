using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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

    public class JsonSubtypesByDiscriminatorValueConverter : JsonSubtypesConverter
    {
        [ThreadStatic] private static bool _isInsideWrite;
        [ThreadStatic] private static bool _allowNextWrite;

        private readonly bool _addDiscriminatorFirst;
        private readonly bool _serializeDiscriminatorProperty;
        private readonly Dictionary<Type, object> _supportedTypes = new Dictionary<Type, object>();
        private readonly NullableDictionary<object, Type> _subTypeMapping;

        // this constructor is part of the public api since it's protected and this class is public
        protected internal JsonSubtypesByDiscriminatorValueConverter(Type baseType, string discriminatorProperty,
            NullableDictionary<object, Type> subTypeMapping, bool serializeDiscriminatorProperty, bool addDiscriminatorFirst, Type fallbackType)
            : this(baseType, discriminatorProperty, subTypeMapping, serializeDiscriminatorProperty, addDiscriminatorFirst, fallbackType, false, null)
        {
        }

        protected internal JsonSubtypesByDiscriminatorValueConverter(Type baseType, string discriminatorProperty,
            NullableDictionary<object, Type> subTypeMapping, bool serializeDiscriminatorProperty, bool addDiscriminatorFirst, Type fallbackType, bool allowNameBasedResolution)
            : this(baseType, discriminatorProperty, subTypeMapping, serializeDiscriminatorProperty, addDiscriminatorFirst, fallbackType, allowNameBasedResolution, null)
        {
        }

        protected internal JsonSubtypesByDiscriminatorValueConverter(Type baseType, string discriminatorProperty,
            NullableDictionary<object, Type> subTypeMapping, bool serializeDiscriminatorProperty, bool addDiscriminatorFirst, Type fallbackType, Action<UnresolvedSubtypeInfo> onUnresolvedSubtype)
            : this(baseType, discriminatorProperty, subTypeMapping, serializeDiscriminatorProperty, addDiscriminatorFirst, fallbackType, false, onUnresolvedSubtype)
        {
        }

        protected internal JsonSubtypesByDiscriminatorValueConverter(Type baseType, string discriminatorProperty,
            NullableDictionary<object, Type> subTypeMapping, bool serializeDiscriminatorProperty, bool addDiscriminatorFirst, Type fallbackType, bool allowNameBasedResolution, Action<UnresolvedSubtypeInfo> onUnresolvedSubtype) : base(baseType, discriminatorProperty, fallbackType, allowNameBasedResolution, onUnresolvedSubtype)
        {
            _serializeDiscriminatorProperty = serializeDiscriminatorProperty;
            _subTypeMapping = subTypeMapping;
            _addDiscriminatorFirst = addDiscriminatorFirst;
            foreach (KeyValuePair<object, Type> type in _subTypeMapping.Entries())
            {
                if (_supportedTypes.ContainsKey(type.Value))
                {
                    if (_serializeDiscriminatorProperty)
                    {
                        throw new InvalidOperationException(
                            "Multiple discriminators on single type are not supported " +
                            "when discriminator serialization is enabled");
                    }
                }
                else
                {
                    _supportedTypes.Add(type.Value, type.Key);
                }
            }
        }

        internal override NullableDictionary<object, Type> GetSubTypeMapping(Type type)
        {
            return _subTypeMapping;
        }

        public override bool CanConvert(Type objectType)
        {
            if (base.CanConvert(objectType) || _supportedTypes.ContainsKey(objectType))
            {
                return true;
            }

            // Claim closed forms of registered generic subtypes only, e.g.
            // Nested1<int> when Nested1<> is registered. Matching against the
            // base type would also claim unrelated types that merely implement
            // the generic base interface.
            foreach (Type registeredType in _supportedTypes.Keys)
            {
                if (ToTypeInfo(registeredType).IsGenericTypeDefinition &&
                    IsClosedGenericFormOf(objectType, registeredType))
                {
                    return true;
                }
            }

            return false;
        }

        public override bool CanWrite
        {
            get
            {
                if (!_serializeDiscriminatorProperty)
                    return false;

                if (!_isInsideWrite)
                    return true;

                if (_allowNextWrite)
                {
                    _allowNextWrite = false;
                    return true;
                }

                _allowNextWrite = true;
                return false;
            }
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            JObject jsonObj;
            _isInsideWrite = true;
            _allowNextWrite = false;
            try
            {
                jsonObj = JObject.FromObject(value, serializer);
            }
            finally
            {
                _isInsideWrite = false;
            }

            if (!_supportedTypes.TryGetValue(value.GetType(), out object supportedType))
            {
                var matchingGenericSupportedType = _supportedTypes.Keys
                    .FirstOrDefault(x => IsClosedGenericFormOf(value.GetType(), x));

                if (matchingGenericSupportedType == null ||
                    !_supportedTypes.TryGetValue(matchingGenericSupportedType, out supportedType))
                {
                    throw new JsonSerializationException("Impossible to serialize type: " + value.GetType().FullName +
                                                         " because there is no registered mapping for the discriminator property");
                }
            }
            JToken typeMappingPropertyValue;
            if ((supportedType is string || supportedType is int) &&
                !serializer.Converters.Any(c => c.CanConvert(supportedType.GetType())))
            {
                // Fast path for the dominant string/int discriminators, taken only when no
                // converter registered on the serializer handles the discriminator type. In that
                // case JToken.FromObject would produce a plain JValue anyway, so the output is
                // identical. A converter for the type (custom int/string converters, ...) keeps
                // the serializer-aware path below.
                typeMappingPropertyValue = new JValue(supportedType);
            }
            else
            {
                typeMappingPropertyValue = JToken.FromObject(supportedType, serializer);
            }
            if (_addDiscriminatorFirst)
            {
                jsonObj.AddFirst(new JProperty(JsonDiscriminatorPropertyName, typeMappingPropertyValue));
            }
            else
            {
                jsonObj.Add(JsonDiscriminatorPropertyName, typeMappingPropertyValue);
            }
            jsonObj.WriteTo(writer);
        }
    }
}
