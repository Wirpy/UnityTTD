using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace UnityTTD.Core
{
    /// <summary>
    /// Saves every public field of a plain data class, such as the settings or an industry type.
    /// A field added to one of them is saved without any further work.
    /// </summary>
    internal static class SaveFields
    {
        public static SaveNode Write(object source)
        {
            var node = new SaveNode();
            foreach (var field in Fields(source.GetType())) node.Values[field.Name] = ToValue(field.GetValue(source));
            return node;
        }

        /// <summary>A new object with the saved values. Fields the save lacks keep their usual values.</summary>
        public static T Read<T>(SaveNode node) where T : new() => (T)ToObject(node.Values, typeof(T));

        /// <summary>As Read, for a type only known while running.</summary>
        public static object ReadAs(SaveNode node, Type type) => ToObject(node.Values, type);

        private static FieldInfo[] Fields(Type type) => type.GetFields(BindingFlags.Public | BindingFlags.Instance);

        private static object ToValue(object value)
        {
            switch (value)
            {
                case null: return null;
                case bool _:
                case string _: return value;
                case byte _:
                case int _:
                case long _: return Convert.ToInt64(value);
                case float _:
                case double _: return Convert.ToDouble(value);
                case Enum _: return value.ToString();
                case IEnumerable items:
                    var list = new List<object>();
                    foreach (var item in items) list.Add(ToValue(item));
                    return list;
                default: return Write(value).Values;
            }
        }

        private static object ToObject(object value, Type type)
        {
            if (value == null) return null;
            if (type == typeof(bool) || type == typeof(string)) return value;
            if (type.IsEnum) return Enum.Parse(type, (string)value);
            if (type.IsPrimitive) return Convert.ChangeType(value, type, System.Globalization.CultureInfo.InvariantCulture);
            if (type.IsArray)
            {
                var items = (List<object>)value;
                var array = Array.CreateInstance(type.GetElementType(), items.Count);
                for (int i = 0; i < items.Count; i++) array.SetValue(ToObject(items[i], type.GetElementType()), i);
                return array;
            }
            if (typeof(IList).IsAssignableFrom(type))
            {
                var list = (IList)Activator.CreateInstance(type);
                foreach (var item in (List<object>)value) list.Add(ToObject(item, type.GetGenericArguments()[0]));
                return list;
            }

            var result = Activator.CreateInstance(type);
            var values = (Dictionary<string, object>)value;
            foreach (var field in Fields(type))
            {
                if (values.TryGetValue(field.Name, out var saved)) field.SetValue(result, ToObject(saved, field.FieldType));
            }
            return result;
        }
    }
}
