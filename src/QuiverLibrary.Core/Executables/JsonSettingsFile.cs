using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace QuiverLibrary.Core.Executables
{
    /// <summary>
    /// Sets top-level string values in a program's JSON settings file (<see cref="ExecutableTarget.JsonSettings"/>), editing
    /// only that value's text so the rest of the file (order, layout, values we don't know) stays as the program wrote it.
    /// </summary>
    public static class JsonSettingsFile
    {
        /// <summary>
        /// Writes <paramref name="key"/> = <paramref name="value"/> into <paramref name="path"/>: replaces the value when the
        /// key is there, else adds it first in the object. Nothing is written when it already has that value, or when the
        /// result wouldn't be valid JSON. Returns whether the file has the value now.
        /// </summary>
        public static bool Set(string path, string key, string value)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            Encoding encoding;
            string text;
            using (var reader = new StreamReader(path, new UTF8Encoding(false), true))
            {
                text = reader.ReadToEnd();
                encoding = reader.CurrentEncoding;
            }

            var updated = WithValue(text, key, value);
            if (updated == null)
            {
                return false;
            }

            if (updated != text)
            {
                // Keep a BOM only if the file had one.
                var bom = File.ReadAllBytes(path);
                var hadBom = bom.Length >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF;
                File.WriteAllText(path, updated, encoding is UTF8Encoding ? new UTF8Encoding(hadBom) : encoding);
            }

            return true;
        }

        /// <summary><paramref name="text"/> with the value set; null when it isn't a JSON object or the key holds an object or list.</summary>
        public static string WithValue(string text, string key, string value)
        {
            var serializer = new JavaScriptSerializer();
            if (!(Parse(serializer, text) is Dictionary<string, object> root))
            {
                return null;
            }

            if (root.TryGetValue(key, out var current) && current is string same && same == value)
            {
                return text;
            }

            if (current is Dictionary<string, object> || (current != null && !(current is string) && current is System.Collections.IEnumerable))
            {
                return null;
            }

            var json = serializer.Serialize(value ?? string.Empty);
            var quotedKey = serializer.Serialize(key);
            string result;
            if (root.ContainsKey(key))
            {
                var pattern = new Regex(Regex.Escape(quotedKey) + @"(\s*:\s*)(""(?:[^""\\]|\\.)*""|null|true|false|-?[0-9][0-9.eE+-]*)");
                var matches = pattern.Matches(text);
                if (matches.Count != 1)
                {
                    return null;
                }

                result = pattern.Replace(text, m => quotedKey + m.Groups[1].Value + json, 1);
            }
            else
            {
                var open = text.IndexOf('{');
                var empty = root.Count == 0;
                var indent = Regex.Match(text.Substring(open + 1), @"^\r?\n([ \t]*)\S").Groups[1].Value;
                var newline = text.Contains("\r\n") ? "\r\n" : "\n";
                var entry = indent.Length > 0 || text.Contains("\n")
                    ? newline + (indent.Length > 0 ? indent : "  ") + quotedKey + ": " + json + (empty ? newline : ",")
                    : quotedKey + ":" + json + (empty ? string.Empty : ",");
                result = text.Substring(0, open + 1) + entry + text.Substring(open + 1);
            }

            // Only a result that reads back with the value.
            return Parse(serializer, result) is Dictionary<string, object> check && check.TryGetValue(key, out var written) && written as string == (value ?? string.Empty)
                ? result
                : null;
        }

        private static object Parse(JavaScriptSerializer serializer, string text)
        {
            try
            {
                return serializer.DeserializeObject(text?.TrimStart('\uFEFF') ?? string.Empty);
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }
}
