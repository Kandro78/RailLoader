using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RailLoader.SDK
{
    // JSON as plain Dictionary<string, object> / object[] / string / number / bool, through .NET's own parser.
    internal static class Json
    {
        public static Dictionary<string, object> Read(string file)
        {
            object o = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(file));
            return o as Dictionary<string, object> ?? throw new FormatException("the file must contain one { ... } object");
        }

        public static string Text(IDictionary<string, object> o, string key, string def = "") =>
            o.TryGetValue(key, out object v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : def;

        public static Dictionary<string, object> Object(IDictionary<string, object> o, string key)
        {
            if (!o.TryGetValue(key, out object v) || v == null) return new Dictionary<string, object>();
            return v as Dictionary<string, object> ?? throw new FormatException("\"" + key + "\" must be an object { ... }");
        }

        // One line per key, for files people edit by hand.
        public static void Write(string file, IDictionary<string, object> values)
        {
            var js = new JavaScriptSerializer();
            string text = "{\r\n" + string.Join(",\r\n", values.Select(kv => "  " + js.Serialize(kv.Key) + ": " + js.Serialize(kv.Value))) + "\r\n}\r\n";
            string temp = file + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temp, file, null); else File.Move(temp, file);
        }
    }
}
