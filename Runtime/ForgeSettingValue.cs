// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Globalization;

namespace Geurts.GameForge.God
{
    /// <summary>Closed primitive representations; structured values use explicitly registered codec identities.</summary>
    public enum FORGE_SETTING_TYPE { BOOLEAN, INTEGER, FLOAT, STRING, CHOICE, STRUCTURED }
    /// <summary>Explicit owner signals, never inferred from an arbitrary scene load.</summary>
    public enum FORGE_SETTING_TIMING { AFTER_APPLY, NEXT_SCENE, NEXT_RUN, RESTART }
    /// <summary>Immutable, culture-independent value. File data never identifies executable CLR types.</summary>
    public sealed class ForgeSettingValue : IEquatable<ForgeSettingValue>
    {
        public FORGE_SETTING_TYPE Type { get; }
        public string Text { get; }
        public string Codec { get; }

        /// <summary>Stores the canonical text and codec after the public factory has selected the value kind.</summary>
        /// <param name="type">The closed setting representation.</param>
        /// <param name="text">Canonical primitive text or the inert structured payload.</param>
        /// <param name="codec">The registered codec identifier carried with the value.</param>
        private ForgeSettingValue(FORGE_SETTING_TYPE type, string text, string codec)
        { Type = type; Text = text; Codec = codec; }

        /// <summary>Creates a Boolean value.</summary>
        /// <param name="value">The bool value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeSettingValue result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeSettingValue Boolean(bool value) => new ForgeSettingValue(FORGE_SETTING_TYPE.BOOLEAN, value ? "true" : "false", "Boolean");
        /// <summary>Creates a signed integer value.</summary>
        /// <param name="value">The int value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeSettingValue result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeSettingValue Integer(int value) => new ForgeSettingValue(FORGE_SETTING_TYPE.INTEGER, value.ToString(CultureInfo.InvariantCulture), "Integer");
        /// <summary>Creates a finite Unity-compatible binary32 value; NaN, infinity and overflow are rejected.</summary>
        /// <param name="value">The double value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The ForgeSettingValue result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeSettingValue Float(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), "A finite number is required.");
            float number = (float)value;
            if (float.IsInfinity(number)) throw new ArgumentOutOfRangeException(nameof(value), "The value exceeds the supported floating point range.");
            return new ForgeSettingValue(FORGE_SETTING_TYPE.FLOAT, number.ToString("R", CultureInfo.InvariantCulture), "Float");
        }
        /// <summary>Creates bounded text or a stable choice, without interpreting its contents.</summary>
        /// <param name="value">The string value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <param name="choice">Caller-supplied bool input selecting the choice for this operation.</param>
        /// <returns>The ForgeSettingValue result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeSettingValue String(string value, bool choice = false)
        {
            if (value == null || value.Length > 32768) throw new ArgumentException("Text must be non-null and at most 32768 characters.", nameof(value));
            if (choice && string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A stable choice identity is required.", nameof(value));
            return new ForgeSettingValue(choice ? FORGE_SETTING_TYPE.CHOICE : FORGE_SETTING_TYPE.STRING, value, choice ? "Choice" : "String");
        }
        /// <summary>Creates inert bounded data for an explicitly registered domain codec.</summary>
        /// <param name="codec">Caller-supplied string input selecting the codec for this operation.</param>
        /// <param name="payload">Caller-supplied string input selecting the payload for this operation.</param>
        /// <returns>The ForgeSettingValue result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeSettingValue Structured(string codec, string payload)
        {
            if (string.IsNullOrWhiteSpace(codec) || codec.Length > 128 || payload == null || payload.Length > 32768)
                throw new ArgumentException("A bounded codec identity and payload are required.");
            return new ForgeSettingValue(FORGE_SETTING_TYPE.STRUCTURED, payload, codec);
        }
        /// <summary>Parses a primitive using invariant, strict syntax, or retains a named structured codec as inert data.</summary>
        /// <param name="codec">Caller-supplied string input selecting the codec for this operation.</param>
        /// <param name="text">Caller-supplied string input selecting the text for this operation.</param>
        /// <returns>The ForgeSettingValue result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static ForgeSettingValue Parse(string codec, string text)
        {
            switch (codec)
            {
                case "Boolean": if (text != "true" && text != "false") throw new FormatException("Expected true or false."); return Boolean(text == "true");
                case "Integer": return Integer(int.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
                case "Float": return Float(double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));
                case "String": return String(text);
                case "Choice": return String(text, true);
                default: return Structured(codec, text);
            }
        }
        /// <summary>Reads the Boolean facet, rejecting a mismatched type.</summary>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool AsBoolean() => Type == FORGE_SETTING_TYPE.BOOLEAN ? Text == "true" : throw new InvalidOperationException("Not a Boolean.");
        /// <summary>Reads the integer facet, rejecting a mismatched type.</summary>
        /// <returns>The int result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public int AsInteger() => Type == FORGE_SETTING_TYPE.INTEGER ? int.Parse(Text, CultureInfo.InvariantCulture) : throw new InvalidOperationException("Not an integer.");
        /// <summary>Reads an integer or floating point numeric value.</summary>
        /// <returns>The double result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public double AsNumber() => Type == FORGE_SETTING_TYPE.INTEGER || Type == FORGE_SETTING_TYPE.FLOAT ? double.Parse(Text, CultureInfo.InvariantCulture) : throw new InvalidOperationException("Not numeric.");
        /// <summary>Compares type, codec and canonical data, including override values equal to a default.</summary>
        /// <param name="other">Caller-supplied ForgeSettingValue input selecting the other for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Equals(ForgeSettingValue other) => other != null && Type == other.Type && Codec == other.Codec && Text == other.Text;
        /// <summary>Compares immutable values.</summary>
        /// <param name="obj">Caller-supplied object input selecting the obj for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public override bool Equals(object obj) => Equals(obj as ForgeSettingValue);
        /// <summary>Returns a hash consistent with typed equality.</summary>
        /// <returns>The int result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override int GetHashCode() => ((int)Type * 397) ^ Codec.GetHashCode() ^ Text.GetHashCode();
        /// <summary>Returns readable canonical data without applying effects.</summary>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override string ToString() => Text;
    }
}
