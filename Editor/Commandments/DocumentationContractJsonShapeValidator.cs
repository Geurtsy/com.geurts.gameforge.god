// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.IO;
using System.Text;

namespace Geurts.GameForge.God.Editor.Commandments
{
    /// <summary>Strict shared JSON shape validation for the closed content contract and supporting package registry.</summary>
    internal static class DocumentationContractJsonShapeValidator
    {
        /// <summary>Checks the closed companion contract before Unity deserializes its values.</summary>
        /// <param name="json">The complete contract JSON.</param>
        internal static void Validate(string json)
        {
            new Parser(json).ValidateContract();
        }

        /// <summary>Checks schema-1 registry fields, arrays and duplicate decoded keys without trusting Unity defaults.</summary>
        /// <param name="json">The complete registry JSON.</param>
        internal static void ValidateRegistry(string json)
        {
            new Parser(json).ValidateRegistry();
        }

        /// <summary>Consumes the closed supported shapes and rejects unknown, duplicate, missing or mistyped fields.</summary>
        private sealed class Parser
        {
            // Each shape has at most seven fields. Reuse the immutable definitions and keep seen bits on the stack.
            private static readonly (string Name, Action<Parser> Read)[] _contractFields =
            {
                ("schemaVersion", static parser => parser.ReadStringValue()),
                ("packageVersion", static parser => parser.ReadStringValue()),
                ("source", static parser => parser.ReadObject(_sourceFields)),
                ("destination", static parser => parser.ReadObject(_destinationFields)),
                ("validationEntries", static parser => parser.ReadArray(parser.ReadStringValue)),
                ("updateUi", static parser => parser.ReadObject(_updateUiFields)),
                ("routeMappings", static parser => parser.ReadArray(parser.ReadRouteMapping))
            };

            private static readonly (string Name, Action<Parser> Read)[] _registryFields =
            {
                ("schemaVersion", static parser => parser.ReadStringValue()),
                ("packageVersion", static parser => parser.ReadStringValue()),
                ("files", static parser => parser.ReadArray(parser.ReadRegistryFile)),
                ("controlledSections", static parser => parser.ReadArray(parser.ReadRegistrySection))
            };

            private static readonly (string Name, Action<Parser> Read)[] _registryFileFields =
            {
                ("path", static parser => parser.ReadStringValue()),
                ("version", static parser => parser.ReadStringValue()),
                ("role", static parser => parser.ReadStringValue())
            };

            private static readonly (string Name, Action<Parser> Read)[] _registrySectionFields =
            {
                ("document", static parser => parser.ReadStringValue()),
                ("id", static parser => parser.ReadStringValue()),
                ("heading", static parser => parser.ReadStringValue()),
                ("whenRequired", static parser => parser.ReadStringValue())
            };

            private static readonly (string Name, Action<Parser> Read)[] _sourceFields =
            {
                ("repository", static parser => parser.ReadStringValue()),
                ("branch", static parser => parser.ReadStringValue()),
                ("selection", static parser => parser.ReadStringValue())
            };

            private static readonly (string Name, Action<Parser> Read)[] _destinationFields =
            {
                ("projectRelativePath", static parser => parser.ReadStringValue()),
                ("replacement", static parser => parser.ReadStringValue()),
                ("access", static parser => parser.ReadStringValue())
            };

            private static readonly (string Name, Action<Parser> Read)[] _updateUiFields =
            {
                ("actionLabel", static parser => parser.ReadStringValue()),
                ("confirmationDefault", static parser => parser.ReadStringValue()),
                ("cancelResult", static parser => parser.ReadStringValue()),
                ("confirmationTargets", static parser => parser.ReadArray(parser.ReadConfirmationTarget))
            };

            private static readonly (string Name, Action<Parser> Read)[] _confirmationTargetFields =
            {
                ("path", static parser => parser.ReadStringValue()),
                ("effect", static parser => parser.ReadStringValue())
            };

            private static readonly (string Name, Action<Parser> Read)[] _routeMappingFields =
            {
                ("template", static parser => parser.ReadStringValue()),
                ("target", static parser => parser.ReadStringValue())
            };

            private readonly string _json;
            private int _position;

            /// <summary>Initializes a fresh cursor for one non-null JSON document.</summary>
            /// <param name="json">The complete JSON text to validate.</param>
            internal Parser(string json)
            {
                _json = json ?? throw new ArgumentNullException(nameof(json));
            }

            /// <summary>Checks the contract root and requires the input to end after that object.</summary>
            internal void ValidateContract()
            {
                ReadObject(_contractFields);
                SkipWhitespace();
                if (_position != _json.Length) Fail("Unexpected content follows the root object.");
            }

            /// <summary>Checks the registry root and requires the input to end after that object.</summary>
            internal void ValidateRegistry()
            {
                ReadObject(_registryFields);
                SkipWhitespace();
                if (_position != _json.Length) Fail("Unexpected content follows the registry root.");
            }

            /// <summary>Validates each exact package file record without permitting extension fields.</summary>
            private void ReadRegistryFile() => ReadObject(_registryFileFields);

            /// <summary>Validates every conditional-section field, including its applicability condition.</summary>
            private void ReadRegistrySection() => ReadObject(_registrySectionFields);

            /// <summary>Checks the exact field set of one reviewed confirmation target.</summary>
            private void ReadConfirmationTarget() => ReadObject(_confirmationTargetFields);

            /// <summary>Checks the source and destination fields of one managed route mapping.</summary>
            private void ReadRouteMapping() => ReadObject(_routeMappingFields);

            /// <summary>Requires each decoded field name exactly once and consumes the field's declared value shape.</summary>
            /// <param name="fields">The fixed property names and their value readers for this object.</param>
            private void ReadObject((string Name, Action<Parser> Read)[] fields)
            {
                Expect('{');
                int seen = 0;
                if (TryConsume('}')) Fail("A required contract object is empty.");

                while (true)
                {
                    string name = ReadString(retain: true);
                    int index = 0;
                    while (index < fields.Length && !string.Equals(name, fields[index].Name, StringComparison.Ordinal))
                        index++;
                    if (index == fields.Length) Fail("Unknown contract field: " + name + ".");

                    int flag = 1 << index;
                    if ((seen & flag) != 0) Fail("Duplicate contract field: " + name + ".");
                    seen |= flag;

                    Expect(':');
                    fields[index].Read(this);
                    if (TryConsume('}')) break;
                    Expect(',');
                }

                if (seen == (1 << fields.Length) - 1) return;
                for (int index = 0; index < fields.Length; index++)
                    if ((seen & (1 << index)) == 0) Fail("Missing contract field: " + fields[index].Name + ".");
            }

            /// <summary>Consumes a complete JSON array using the configured element validator.</summary>
            /// <param name="readElement">The reader for one required element shape.</param>
            private void ReadArray(Action readElement)
            {
                Expect('[');
                SkipWhitespace();
                if (TryConsume(']'))
                {
                    return;
                }

                while (true)
                {
                    readElement();
                    SkipWhitespace();
                    if (TryConsume(']'))
                    {
                        return;
                    }

                    Expect(',');
                }
            }

            /// <summary>Validates string value syntax and escapes without constructing an unused value.</summary>
            private void ReadStringValue() => ReadString(retain: false);

            /// <summary>Validates a JSON string and decodes property names for exact matching and duplicate detection.</summary>
            /// <param name="retain">Whether to return the decoded string for field-name comparison.</param>
            /// <returns>The decoded string when requested, otherwise null.</returns>
            private string ReadString(bool retain)
            {
                SkipWhitespace();
                ExpectRaw('"');
                int start = _position;
                StringBuilder decoded = null;
                while (_position < _json.Length)
                {
                    char character = _json[_position++];
                    if (character == '"')
                    {
                        if (!retain) return null;
                        int length = _position - start - 1;
                        return decoded == null ? _json.Substring(start, length) : decoded.Append(_json, start, length).ToString();
                    }
                    if (character < 0x20) Fail("A JSON string contains an invalid control character.");
                    if (character != '\\') continue;

                    if (_position >= _json.Length) Fail("A JSON string ends with an incomplete escape.");
                    // Escaped keys must be decoded before duplicate detection. Values only need syntax validation.
                    if (retain)
                    {
                        decoded ??= new StringBuilder();
                        decoded.Append(_json, start, _position - start - 1);
                    }

                    char escape = _json[_position++];
                    char value;
                    switch (escape)
                    {
                        case '"': value = '"'; break;
                        case '\\': value = '\\'; break;
                        case '/': value = '/'; break;
                        case 'b': value = '\b'; break;
                        case 'f': value = '\f'; break;
                        case 'n': value = '\n'; break;
                        case 'r': value = '\r'; break;
                        case 't': value = '\t'; break;
                        case 'u': value = ReadUnicodeEscape(); break;
                        default: Fail("A JSON string contains an unsupported escape."); return null;
                    }
                    decoded?.Append(value);
                    start = _position;
                }

                Fail("A JSON string is not terminated.");
                return null;
            }

            /// <summary>Consumes exactly four hexadecimal digits from a JSON Unicode escape.</summary>
            /// <returns>The decoded UTF-16 code unit.</returns>
            private char ReadUnicodeEscape()
            {
                if (_position + 4 > _json.Length)
                {
                    Fail("A JSON Unicode escape is incomplete.");
                }

                int value = 0;
                for (int index = 0; index < 4; index++)
                {
                    char character = _json[_position++];
                    int digit;
                    if (character >= '0' && character <= '9') digit = character - '0';
                    else if (character >= 'a' && character <= 'f') digit = character - 'a' + 10;
                    else if (character >= 'A' && character <= 'F') digit = character - 'A' + 10;
                    else
                    {
                        Fail("A JSON Unicode escape contains a non-hexadecimal character.");
                        digit = 0;
                    }

                    value = (value * 16) + digit;
                }

                return (char)value;
            }

            /// <summary>Consumes a structural token after any allowed token whitespace.</summary>
            /// <param name="expected">The required JSON delimiter.</param>
            private void Expect(char expected)
            {
                SkipWhitespace();
                ExpectRaw(expected);
            }

            /// <summary>Consumes the exact next character or reports the malformed token.</summary>
            /// <param name="expected">The character required at the current cursor.</param>
            private void ExpectRaw(char expected)
            {
                if (_position >= _json.Length || _json[_position] != expected)
                {
                    Fail("Expected '" + expected + "'.");
                }

                _position++;
            }

            /// <summary>Consumes a matching structural token if present after whitespace.</summary>
            /// <param name="expected">The optional next delimiter.</param>
            /// <returns>Whether the delimiter was present.</returns>
            private bool TryConsume(char expected)
            {
                SkipWhitespace();
                if (_position >= _json.Length || _json[_position] != expected)
                {
                    return false;
                }

                _position++;
                return true;
            }

            /// <summary>Moves the cursor past consecutive token-separating whitespace.</summary>
            private void SkipWhitespace()
            {
                while (_position < _json.Length && char.IsWhiteSpace(_json[_position]))
                {
                    _position++;
                }
            }

            /// <summary>Reports a strict shape failure with the nearest input position.</summary>
            /// <param name="message">The actionable syntax or field error.</param>
            private void Fail(string message)
            {
                throw new InvalidDataException(
                    "The documentation JSON does not match its closed supported shape at character " +
                    _position + ": " + message);
            }
        }
    }
}
