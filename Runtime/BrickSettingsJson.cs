// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Geurts.GameForge.God
{
    /// <summary>Optional owning-payload admission check, evaluated without repairing or changing saved configuration.</summary>
    public interface IValidatedBrickSettings
    {
        /// <summary>Checks supported configuration values without starting services or changing the payload.</summary>
        /// <returns>An actionable incompatibility reason, or null for supported values.</returns>
        string ValidateSettings();
    }

    // The bounded parser retains unknown members verbatim; JsonUtility alone discards them and accepts invalid field types.
    internal sealed class BrickSettingsJson
    {
        internal string Kind, Raw;
        internal Dictionary<string, BrickSettingsJson> Members;
        internal List<BrickSettingsJson> Items;
        internal string Text => Kind == "string" ? Decode(Raw) : Raw;

        internal static BrickSettingsJson Object(string json)
        {
            if (json == null || json.Length > 4 * 1024 * 1024) throw new InvalidDataException("JSON is missing or exceeds the supported 4 MiB limit.");
            int position = 0;
            var value = Parse(json, ref position, 0); Space(json, ref position);
            if (position != json.Length || value.Kind != "object") throw new InvalidDataException("A complete JSON object is required.");
            CheckVersion(value); return value;
        }

        private static void CheckVersion(BrickSettingsJson value)
        {
            if (value.Members.TryGetValue("formatVersion", out var version) && (version.Kind != "number" || version.Raw != "1"))
                throw new InvalidDataException("Unsupported formatVersion; this package supports an absent legacy marker or integer 1. Use the owning package version for this file.");
        }

        private static void Space(string json, ref int position)
        { while (position < json.Length && (json[position] == ' ' || json[position] == '\t' || json[position] == '\r' || json[position] == '\n')) position++; }

        private static BrickSettingsJson Parse(string json, ref int position, int depth)
        {
            if (depth > 64) throw new InvalidDataException("JSON exceeds the supported nesting depth.");
            Space(json, ref position); int start = position;
            if (position >= json.Length) throw new InvalidDataException("JSON is incomplete.");
            char first = json[position++]; var node = new BrickSettingsJson();
            if (first == '{' || first == '[')
            {
                bool map = first == '{'; char end = map ? '}' : ']'; node.Kind = map ? "object" : "array";
                if (map) node.Members = new Dictionary<string, BrickSettingsJson>(StringComparer.Ordinal); else node.Items = new List<BrickSettingsJson>();
                Space(json, ref position);
                if (position < json.Length && json[position] == end) position++;
                else while (true)
                {
                    string key = null;
                    if (map)
                    {
                        var name = Parse(json, ref position, depth + 1);
                        if (name.Kind != "string") throw new InvalidDataException("Object member names must be strings.");
                        key = name.Text; Space(json, ref position);
                        if (position >= json.Length || json[position++] != ':') throw new InvalidDataException("Missing object member separator.");
                    }
                    var child = Parse(json, ref position, depth + 1);
                    if (map) { if (node.Members.ContainsKey(key)) throw new InvalidDataException("Duplicate JSON member: " + key); node.Members.Add(key, child); }
                    else node.Items.Add(child);
                    Space(json, ref position);
                    if (position >= json.Length) throw new InvalidDataException("Unclosed JSON collection.");
                    char delimiter = json[position++]; if (delimiter == end) break;
                    if (delimiter != ',') throw new InvalidDataException("Invalid JSON collection separator.");
                }
            }
            else if (first == '"')
            {
                node.Kind = "string"; bool ended = false;
                while (position < json.Length)
                {
                    char character = json[position++];
                    if (character == '"') { ended = true; break; }
                    if (character < 32) throw new InvalidDataException("Unescaped control character in JSON string.");
                    if (character != '\\') continue;
                    if (position >= json.Length) throw new InvalidDataException("Unfinished JSON string escape.");
                    char escape = json[position++];
                    if (escape == 'u')
                    {
                        for (int index = 0; index < 4; index++)
                            if (position >= json.Length || !Uri.IsHexDigit(json[position++])) throw new InvalidDataException("Invalid Unicode JSON escape.");
                    }
                    else if (!"\"\\/bfnrt".Contains(escape)) throw new InvalidDataException("Invalid JSON string escape.");
                }
                if (!ended) throw new InvalidDataException("Unclosed JSON string.");
            }
            else
            {
                while (position < json.Length && !" \t\r\n,]}".Contains(json[position])) position++;
                string raw = json.Substring(start, position - start);
                if (raw == "true" || raw == "false") node.Kind = "bool";
                else if (raw == "null") node.Kind = "null";
                else if (Regex.IsMatch(raw, @"^-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?$")) node.Kind = "number";
                else throw new InvalidDataException("Invalid JSON value.");
            }
            node.Raw = json.Substring(start, position - start); return node;
        }

        internal static string Quote(string value)
        {
            var text = new StringBuilder("\"");
            foreach (char character in value)
            {
                if (character == '"' || character == '\\') text.Append('\\').Append(character);
                else if (character < 32) text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                else text.Append(character);
            }
            return text.Append('"').ToString();
        }

        private static string Decode(string raw)
        {
            var text = new StringBuilder();
            for (int position = 1; position < raw.Length - 1; position++)
            {
                char character = raw[position];
                if (character != '\\') { text.Append(character); continue; }
                char escape = raw[++position];
                if (escape == 'u') { text.Append((char)int.Parse(raw.Substring(position + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); position += 4; }
                else text.Append(escape == 'b' ? '\b' : escape == 'f' ? '\f' : escape == 'n' ? '\n' : escape == 'r' ? '\r' : escape == 't' ? '\t' : escape);
            }
            return text.ToString();
        }

        internal string Render() => Kind == "object" ? "{" + string.Join(",", Members.Select(pair => Quote(pair.Key) + ":" + pair.Value.Render())) + "}" :
            Kind == "array" ? "[" + string.Join(",", Items.Select(value => value.Render())) + "]" : Raw;

        internal static BrickSettingsJson Scalar(string raw) { int position = 0; return Parse(raw, ref position, 0); }

        internal static BrickSettingsJson Merge(BrickSettingsJson existing, BrickSettingsJson replacement, Type type = null)
        {
            if (existing.Kind == "object" && replacement.Kind == "object")
            {
                foreach (var pair in existing.Members)
                {
                    var field = Fields(type).FirstOrDefault(candidate => candidate.Name == pair.Key);
                    if (!replacement.Members.TryGetValue(pair.Key, out var next))
                    {
                        if (field == null) replacement.Members.Add(pair.Key, pair.Value);
                        else if (HasUnknown(pair.Value, field.FieldType)) throw new InvalidDataException("Cannot remove a known field containing unrecognized data safely. Use its owning package version.");
                    }
                    else replacement.Members[pair.Key] = Merge(pair.Value, next, field?.FieldType);
                }
            }
            else if (existing.Kind == "array" && replacement.Kind == "array")
            {
                Type element = Element(type);
                if (existing.Items.Any(value => HasUnknown(value, element)) && (existing.Items.Count != replacement.Items.Count || existing.Items.Where((value, index) => !KnownEqual(value, replacement.Items[index], element)).Any()))
                    throw new InvalidDataException("Cannot change or reorder a collection containing unrecognized fields safely. Use the package version that authored those fields.");
                for (int index = 0; index < Math.Min(existing.Items.Count, replacement.Items.Count); index++) replacement.Items[index] = Merge(existing.Items[index], replacement.Items[index], element);
            }
            else if (HasUnknown(existing, type)) throw new InvalidDataException("Cannot replace unrecognized nested data safely. Use its owning package version.");
            return replacement;
        }

        private static bool HasUnknown(BrickSettingsJson node, Type type)
        {
            if (node.Kind == "object")
            {
                var fields = Fields(type).ToDictionary(field => field.Name, StringComparer.Ordinal);
                return node.Members.Any(pair => !fields.TryGetValue(pair.Key, out var field) || HasUnknown(pair.Value, field.FieldType));
            }
            return node.Kind == "array" && node.Items.Any(value => HasUnknown(value, Element(type)));
        }

        private static bool KnownEqual(BrickSettingsJson left, BrickSettingsJson right, Type type)
        {
            if (left.Kind != right.Kind) return false;
            if (left.Kind == "object") return Fields(type).All(field => !left.Members.TryGetValue(field.Name, out var before) || right.Members.TryGetValue(field.Name, out var after) && KnownEqual(before, after, field.FieldType));
            if (left.Kind == "array") return left.Items.Count == right.Items.Count && left.Items.Where((value, index) => !KnownEqual(value, right.Items[index], Element(type))).Any() == false;
            return left.Raw == right.Raw;
        }

        private static Type Element(Type type) => type?.IsArray == true ? type.GetElementType() : type?.IsGenericType == true && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;
        private sealed class UnityReferenceShape { public int instanceID = 0; }
        private static IEnumerable<FieldInfo> Fields(Type type) => type == null ? Array.Empty<FieldInfo>() : (typeof(UnityEngine.Object).IsAssignableFrom(type) ? typeof(UnityReferenceShape) : type).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(field => !field.IsStatic && !field.IsNotSerialized && (field.IsPublic || field.IsDefined(typeof(SerializeField), true)));

        internal void Validate(Type type, string path = "payload")
        {
            if (type == null) return;
            if (Kind == "null") { if (type.IsValueType) throw new InvalidDataException(path + " cannot be null."); return; }
            if (type == typeof(string)) { Require("string", path); return; }
            if (type == typeof(bool)) { Require("bool", path); return; }
            if (type.IsEnum)
            {
                Require("number", path);
                if (!long.TryParse(Raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) || !ValidEnum(type, value))
                    throw new InvalidDataException(path + " contains an unsupported " + type.Name + " value.");
                return;
            }
            if (type.IsPrimitive || type == typeof(decimal))
            {
                Require("number", path);
                try
                {
                    if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                    {
                        double number = double.Parse(Raw, CultureInfo.InvariantCulture);
                        if (double.IsInfinity(number) || double.IsNaN(number) || type == typeof(float) && Math.Abs(number) > float.MaxValue) throw new OverflowException();
                    }
                    else Convert.ChangeType(Raw, type, CultureInfo.InvariantCulture);
                }
                catch (Exception error) { throw new InvalidDataException(path + " has an out-of-range or incompatible number.", error); }
                return;
            }
            Type element = Element(type);
            if (element != null) { Require("array", path); for (int index = 0; index < Items.Count; index++) Items[index].Validate(element, path + "[" + index + "]"); return; }
            Require("object", path);
            foreach (var field in Fields(type))
                if (Members.TryGetValue(field.Name, out var value))
                {
                    value.Validate(field.FieldType, path + "." + field.Name);
                    var range = field.GetCustomAttribute<RangeAttribute>();
                    var minimum = field.GetCustomAttribute<MinAttribute>();
                    if (value.Kind == "number" && (range != null || minimum != null))
                    {
                        double number = double.Parse(value.Raw, CultureInfo.InvariantCulture);
                        if (range != null && (number < range.min || number > range.max) || minimum != null && number < minimum.min)
                            throw new InvalidDataException(path + "." + field.Name + " is outside its supported range.");
                    }
                }
        }

        internal void Require(string kind, string path)
        { if (Kind != kind) throw new InvalidDataException(path + " must be a JSON " + kind + "."); }

        private static bool ValidEnum(Type type, long value)
        {
            try { Convert.ChangeType(value, Enum.GetUnderlyingType(type), CultureInfo.InvariantCulture); } catch (OverflowException) { return false; }
            if (Enum.IsDefined(type, Enum.ToObject(type, value))) return true;
            if (!type.IsDefined(typeof(FlagsAttribute), false)) return false;
            long allowed = 0; foreach (object item in Enum.GetValues(type)) allowed |= Convert.ToInt64(item, CultureInfo.InvariantCulture);
            return (value & ~allowed) == 0;
        }
    }
}
