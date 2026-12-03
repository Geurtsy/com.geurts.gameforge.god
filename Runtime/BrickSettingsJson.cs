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

    /// <summary>Parses and validates settings JSON while preserving unknown member values for safe round-tripping.</summary>
    /// <remarks>Retains raw scalar tokens alongside parsed objects and arrays so validation and merging can use the original values.</remarks>
    internal sealed class BrickSettingsJson
    {
        internal string Kind, Raw;
        internal Dictionary<string, BrickSettingsJson> Members;
        internal List<BrickSettingsJson> Items;
        internal string Text => Kind == "string" ? Decode(Raw) : Raw;

        /// <summary>Parses a complete JSON object and checks its optional format marker.</summary>
        /// <param name="json">The entire settings envelope or payload, up to the supported size limit.</param>
        /// <returns>The parsed object with no trailing content.</returns>
        internal static BrickSettingsJson Object(string json)
        {
            if (json == null || json.Length > 4 * 1024 * 1024) throw new InvalidDataException("JSON is missing or exceeds the supported 4 MiB limit.");
            int position = 0;
            var value = Parse(json, ref position, 0); Space(json, ref position);
            if (position != json.Length || value.Kind != "object") throw new InvalidDataException("A complete JSON object is required.");
            CheckVersion(value); return value;
        }

        /// <summary>Admits an absent legacy format marker or the supported integer version 1.</summary>
        /// <param name="value">The parsed settings object that may declare its format version.</param>
        private static void CheckVersion(BrickSettingsJson value)
        {
            if (value.Members.TryGetValue("formatVersion", out var version) && (version.Kind != "number" || version.Raw != "1"))
                throw new InvalidDataException("Unsupported formatVersion; this package supports an absent legacy marker or integer 1. Use the owning package version for this file.");
        }

        /// <summary>Advances past the whitespace permitted between JSON tokens.</summary>
        /// <param name="json">The JSON input being parsed.</param>
        /// <param name="position">The position to advance to the next token or end of input.</param>
        private static void Space(string json, ref int position)
        { while (position < json.Length && (json[position] == ' ' || json[position] == '\t' || json[position] == '\r' || json[position] == '\n')) position++; }

        /// <summary>Parses one bounded JSON value and keeps its original token text.</summary>
        /// <param name="json">The complete input that owns the token.</param>
        /// <param name="position">The input position advanced beyond the parsed value.</param>
        /// <param name="depth">The current recursive nesting depth.</param>
        /// <returns>The parsed value and any nested members or items.</returns>
        private static BrickSettingsJson Parse(string json, ref int position, int depth)
        {
            if (depth > 64) throw new InvalidDataException("JSON exceeds the supported nesting depth.");
            Space(json, ref position); int start = position;
            if (position >= json.Length) throw new InvalidDataException("JSON is incomplete.");
            char first = json[position++]; var node = new BrickSettingsJson();
            if (first == '{' || first == '[')
            {
                // Object keys and array items have different separators and duplicate-key rules.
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
                node.Raw = raw;
                return node;
            }
            node.Raw = json.Substring(start, position - start); return node;
        }

        /// <summary>Encodes a string as a JSON token, escaping quotation marks, backslashes, and control characters.</summary>
        /// <param name="value">The unescaped value to encode.</param>
        /// <returns>A quoted JSON string token.</returns>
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

        /// <summary>Decodes an accepted JSON string, allocating a temporary buffer only for escaped content.</summary>
        /// <param name="raw">The validated quoted token.</param>
        /// <returns>The string content without surrounding quotes.</returns>
        private static string Decode(string raw)
        {
            int firstEscape = raw.IndexOf('\\');
            if (firstEscape < 0) return raw.Substring(1, raw.Length - 2);

            var text = new StringBuilder();
            text.Append(raw, 1, firstEscape - 1);
            for (int position = firstEscape; position < raw.Length - 1; position++)
            {
                char character = raw[position];
                if (character != '\\') { text.Append(character); continue; }
                char escape = raw[++position];
                if (escape == 'u') { text.Append((char)int.Parse(raw.Substring(position + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); position += 4; }
                else text.Append(escape == 'b' ? '\b' : escape == 'f' ? '\f' : escape == 'n' ? '\n' : escape == 'r' ? '\r' : escape == 't' ? '\t' : escape);
            }
            return text.ToString();
        }

        /// <summary>Serializes the current parsed tree while retaining the raw text of scalar tokens.</summary>
        /// <returns>The JSON representation of the node after any merge.</returns>
        internal string Render() => Kind == "object" ? "{" + string.Join(",", Members.Select(pair => Quote(pair.Key) + ":" + pair.Value.Render())) + "}" :
            Kind == "array" ? "[" + string.Join(",", Items.Select(value => value.Render())) + "]" : Raw;

        /// <summary>Parses the first JSON value from internally generated token text.</summary>
        /// <param name="raw">The JSON source containing the generated token.</param>
        /// <returns>The parsed node beginning at the start of the input.</returns>
        internal static BrickSettingsJson Scalar(string raw) { int position = 0; return Parse(raw, ref position, 0); }

        /// <summary>Updates the replacement tree with unknown saved fields that can be safely retained.</summary>
        /// <param name="existing">The saved tree that may contain fields from another package version.</param>
        /// <param name="replacement">The proposed tree that receives retained fields.</param>
        /// <param name="type">The current schema for this node, if available.</param>
        /// <returns>The replacement node after preserving compatible unknown data.</returns>
        /// <remarks>Rejects shape changes or collection edits that would detach unrecognized data from its original owner.</remarks>
        internal static BrickSettingsJson Merge(BrickSettingsJson existing, BrickSettingsJson replacement, Type type = null)
        {
            if (existing.Kind == "object" && replacement.Kind == "object")
            {
                var fields = type != null && existing.Members.Count != 0 ? Fields(type) : null;
                Dictionary<string, FieldInfo> fieldsByName = null;
                // A small payload can find its fields before the cost of indexing the whole schema pays off.
                if (fields != null && existing.Members.Count >= 8)
                {
                    fieldsByName = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
                    foreach (var field in fields)
                    {
                        // Keep the first reflected match, including when an inherited field is hidden by name.
                        if (!fieldsByName.ContainsKey(field.Name)) fieldsByName.Add(field.Name, field);
                    }
                }

                foreach (var pair in existing.Members)
                {
                    // The schema distinguishes an intentionally removed field from data the current owner cannot interpret.
                    FieldInfo field = null;
                    if (fieldsByName != null) fieldsByName.TryGetValue(pair.Key, out field);
                    else if (fields != null) field = fields.FirstOrDefault(candidate => candidate.Name == pair.Key);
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
                // Unknown fields can be kept by index only while known data identifies the same item order.
                if (existing.Items.Any(value => HasUnknown(value, element)) && (existing.Items.Count != replacement.Items.Count || existing.Items.Where((value, index) => !KnownEqual(value, replacement.Items[index], element)).Any()))
                    throw new InvalidDataException("Cannot change or reorder a collection containing unrecognized fields safely. Use the package version that authored those fields.");
                for (int index = 0; index < Math.Min(existing.Items.Count, replacement.Items.Count); index++) replacement.Items[index] = Merge(existing.Items[index], replacement.Items[index], element);
            }
            else if (HasUnknown(existing, type)) throw new InvalidDataException("Cannot replace unrecognized nested data safely. Use its owning package version.");
            return replacement;
        }

        /// <summary>Finds any nested member absent from the current schema.</summary>
        /// <param name="node">The saved node to inspect.</param>
        /// <param name="type">The schema for the node, if known.</param>
        /// <returns>True if an object member or array element contains an unrecognized field.</returns>
        private static bool HasUnknown(BrickSettingsJson node, Type type)
        {
            if (node.Kind == "object")
            {
                var fields = Fields(type).ToDictionary(field => field.Name, StringComparer.Ordinal);
                return node.Members.Any(pair => !fields.TryGetValue(pair.Key, out var field) || HasUnknown(pair.Value, field.FieldType));
            }
            return node.Kind == "array" && node.Items.Any(value => HasUnknown(value, Element(type)));
        }

        /// <summary>Compares known saved values when deciding whether array items still line up.</summary>
        /// <param name="left">The existing node whose recognized values must be retained.</param>
        /// <param name="right">The proposed counterpart.</param>
        /// <param name="type">The schema used for matching known fields.</param>
        /// <returns>True if the saved known values match the candidate.</returns>
        private static bool KnownEqual(BrickSettingsJson left, BrickSettingsJson right, Type type)
        {
            if (left.Kind != right.Kind) return false;
            if (left.Kind == "object") return Fields(type).All(field => !left.Members.TryGetValue(field.Name, out var before) || right.Members.TryGetValue(field.Name, out var after) && KnownEqual(before, after, field.FieldType));
            if (left.Kind == "array") return left.Items.Count == right.Items.Count && left.Items.Where((value, index) => !KnownEqual(value, right.Items[index], Element(type))).Any() == false;
            return left.Raw == right.Raw;
        }

        /// <summary>Resolves the element type for a supported array or generic list.</summary>
        /// <param name="type">The schema type being checked.</param>
        /// <returns>The element type, or null for other shapes.</returns>
        private static Type Element(Type type) => type?.IsArray == true ? type.GetElementType() : type?.IsGenericType == true && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;
        /// <summary>Models the serialized instance identifier used to validate Unity object references in settings.</summary>
        private sealed class UnityReferenceShape { public int instanceID = 0; }
        /// <summary>Enumerates supported instance fields for matching saved JSON names.</summary>
        /// <param name="type">The schema type, or null when the payload has no known fields.</param>
        /// <returns>Public and explicitly serialized instance fields that are eligible for JSON validation.</returns>
        private static IEnumerable<FieldInfo> Fields(Type type) => type == null ? Array.Empty<FieldInfo>() : (typeof(UnityEngine.Object).IsAssignableFrom(type) ? typeof(UnityReferenceShape) : type).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(field => !field.IsStatic && !field.IsNotSerialized && (field.IsPublic || field.IsDefined(typeof(SerializeField), true)));

        /// <summary>Checks the parsed node against the known schema before Unity populates a typed value.</summary>
        /// <param name="type">The expected type for this node, or null to skip schema checks.</param>
        /// <param name="path">The JSON field or item path used in diagnostics.</param>
        /// <remarks>Keeps unknown object members available for later merges and checks known field types and bounds.</remarks>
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

        /// <summary>Rejects a JSON token whose parsed kind differs from the schema's expectation.</summary>
        /// <param name="kind">The expected parser kind.</param>
        /// <param name="path">The field or array item named in the diagnostic.</param>
        internal void Require(string kind, string path)
        { if (Kind != kind) throw new InvalidDataException(path + " must be a JSON " + kind + "."); }

        /// <summary>Checks the enum's underlying range and its defined values or allowed flag bits.</summary>
        /// <param name="type">The enum type declared by the payload schema.</param>
        /// <param name="value">The integer parsed from JSON.</param>
        /// <returns>True when the value is a defined member or an allowed combination of flags.</returns>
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
