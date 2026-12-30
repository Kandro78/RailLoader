using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace RailLoader.SDK
{
    // Access to obfuscated members that C# cannot name directly: Dotfuscator gave many fields
    // the same name as methods of the same type (legal in IL), so the compiler only sees the method group.
    internal static class R
    {
        private static readonly AccessTools.StructFieldRef<esj, int> esjW = AccessTools.StructFieldRefAccess<esj, int>("c");
        private static readonly AccessTools.StructFieldRef<esj, int> esjH = AccessTools.StructFieldRefAccess<esj, int>("d");

        public static int W(esj s) => esjW(ref s);
        public static int H(esj s) => esjH(ref s);

        private static readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();

        private static FieldInfo Field(Type type, string name)
        {
            string key = type.FullName + "::" + name;
            if (!fields.TryGetValue(key, out FieldInfo f))
            {
                f = AccessTools.Field(type, name);
                if (f == null) throw new MissingFieldException(type.Name, name);
                fields[key] = f;
            }
            return f;
        }

        public static T Get<T>(object obj, string name) => (T)Field(obj.GetType(), name).GetValue(obj);
        public static T Get<T>(Type owner, object obj, string name) => (T)Field(owner, name).GetValue(obj);
        public static void Set(object obj, string name, object value) => Field(obj.GetType(), name).SetValue(obj, value);
        public static void Set(Type owner, object obj, string name, object value) => Field(owner, name).SetValue(obj, value);
        public static T Static<T>(Type owner, string name) => (T)Field(owner, name).GetValue(null);

        // The first instance field of type T (for fields whose obfuscated name the decompiler had to change).
        public static T OfType<T>(Type owner, object obj) where T : class
        {
            string key = owner.FullName + "::<" + typeof(T).FullName + ">";
            if (!fields.TryGetValue(key, out FieldInfo f))
            {
                f = owner.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(x => x.FieldType == typeof(T));
                if (f == null) throw new MissingFieldException(owner.Name, "<" + typeof(T).Name + ">");
                fields[key] = f;
            }
            return f.GetValue(obj) as T;
        }

        // Frequently used skin values.
        public static Color Color(string adiField) => Static<Color>(typeof(adi), adiField);
    }
}
