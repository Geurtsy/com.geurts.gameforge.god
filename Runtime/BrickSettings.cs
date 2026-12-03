// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using UnityEngine;

namespace Geurts.GameForge.God
{
    /// <summary>Compatible per-package settings envelope retaining the package identity, enabled preference and object payload string.</summary>
    [Serializable]
    public sealed class BrickSettingsRecord
    {
        public string id;
        public bool enabled = true;
        public string json = "{}";
    }

    /// <summary>Build-exported project defaults supplied to the runtime per-package settings store.</summary>
    [Serializable]
    public sealed class BrickSettingsBundle { public BrickSettingsRecord[] bricks = Array.Empty<BrickSettingsRecord>(); }

    /// <summary>One owned JSON file per package. Package updates never write or reset these files.</summary>
    public sealed class BrickSettingsStore
    {
        private readonly string _root;
        private readonly BrickSettingsBundle _defaults;
        private readonly Dictionary<string, Type> _payloadTypes = new Dictionary<string, Type>(StringComparer.Ordinal);
        private readonly Dictionary<string, Action<string>> _validations = new Dictionary<string, Action<string>>(StringComparer.Ordinal);
        public string Root => _root;

        /// <summary>Creates a store in the supplied ownership directory without writing any files.</summary>
        /// <param name="root">The directory that owns the per-package settings files.</param>
        /// <param name="defaults">Optional build-exported defaults used only when a saved file is absent.</param>
        public BrickSettingsStore(string root, BrickSettingsBundle defaults = null)
        {
            _root = Path.GetFullPath(root);
            _defaults = defaults ?? new BrickSettingsBundle();
        }

        /// <summary>Validates a package identifier before it is used as a file name.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <returns>True when the supplied value meets the shared predicate; otherwise false.</returns>
        public static bool ValidId(string id) => id != null && Regex.IsMatch(id, @"^com\.geurts\.gameforge\.[a-z0-9][a-z0-9.-]*$") && !id.Contains("..");

        /// <summary>Registers the installed owner's pure payload admission check without reading or writing configuration.</summary>
        /// <param name="id">The exact package identity owning this validation.</param>
        /// <param name="validation">A read-only check that throws an actionable error for unsupported saved values.</param>
        public void RegisterValidation(string id, Action<string> validation)
        { PathFor(id); _validations[id] = validation ?? throw new ArgumentNullException(nameof(validation)); }

        /// <summary>Releases both the payload validator and the remembered schema for a stopped owner.</summary>
        /// <param name="id">The package identity whose registrations to remove.</param>
        internal void RemoveValidation(string id) { _validations.Remove(id); _payloadTypes.Remove(id); }

        /// <summary>Checks a typed payload's JSON fields and owner-specific values without applying repairs or starting its owner.</summary>
        /// <param name="json">The complete supported object payload.</param>
        /// <typeparam name="T">The owning serializable payload type with supported constructor defaults.</typeparam>
        public static void ValidateJson<T>(string json) where T : new()
        { BrickSettingsJson.Object(json).Validate(typeof(T)); var value = new T(); JsonUtility.FromJsonOverwrite(json, value); ValidateValue(value); }

        /// <summary>Runs the registered owner check before returning a record to its caller.</summary>
        /// <param name="record">A saved or default record with a verified package identity.</param>
        /// <returns>The same record if the owner check accepts its payload.</returns>
        private BrickSettingsRecord Checked(BrickSettingsRecord record)
        { if (_validations.TryGetValue(record.id, out var validation)) validation(record.json); return record; }

        /// <summary>Reads an owned file, falling back to build-exported or fresh defaults when the file is absent.</summary>
        /// <param name="id">The exact package identity owning the settings.</param>
        /// <returns>A validated record containing the enabled preference and object payload.</returns>
        /// <exception cref="InvalidDataException">The saved data or selected defaults could not be read or validated.</exception>
        public BrickSettingsRecord Read(string id)
        {
            string path = PathFor(id);
            try
            {
                if (Directory.Exists(path)) throw new InvalidDataException("The settings file path is occupied by a directory.");
                if (File.Exists(path)) return Checked(Record(id, BrickSettingsJson.Object(ReadFile(path))));
                foreach (var record in _defaults.bricks)
                    if (record.id == id)
                    {
                        BrickSettingsJson.Object(record.json);
                        return Checked(new BrickSettingsRecord { id = id, enabled = record.enabled, json = record.json });
                    }
                return Checked(new BrickSettingsRecord { id = id });
            }
            catch (Exception error) { throw Failure(path, error); }
        }

        /// <summary>Reads a settings file with a size guard and permits concurrent readers, writers, and replacement.</summary>
        /// <param name="path">The path previously selected by the store.</param>
        /// <returns>The settings file text decoded by the UTF-8 reader.</returns>
        private static string ReadFile(string path)
        {
            if (new FileInfo(path).Length > 4 * 1024 * 1024) throw new InvalidDataException("The settings file exceeds the supported 4 MiB limit.");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, new System.Text.UTF8Encoding(false, true), true)) return reader.ReadToEnd();
        }

        /// <summary>Checks the saved envelope before exposing its enabled preference and object payload.</summary>
        /// <param name="id">The package identity expected to own the file.</param>
        /// <param name="document">The parsed settings envelope.</param>
        /// <returns>The verified identity, enabled preference, and inner JSON string.</returns>
        private static BrickSettingsRecord Record(string id, BrickSettingsJson document)
        {
            if (!document.Members.TryGetValue("id", out var identity) || identity.Kind != "string" || identity.Text != id)
                throw new InvalidDataException("The saved package identity is missing or does not match " + id + ".");
            if (!document.Members.TryGetValue("enabled", out var enabled) || enabled.Kind != "bool") throw new InvalidDataException("An explicit boolean enabled preference is required.");
            if (!document.Members.TryGetValue("json", out var payload) || payload.Kind != "string") throw new InvalidDataException("The json field must contain an object payload as a string.");
            string json = payload.Text;
            BrickSettingsJson.Object(json);
            return new BrickSettingsRecord { id = id, enabled = enabled.Raw == "true", json = json };
        }

        /// <summary>Adds the file path and original failure to a settings diagnostic.</summary>
        /// <param name="path">The owned settings file the caller should inspect.</param>
        /// <param name="error">The read, validation, or save failure.</param>
        /// <returns>An exception retaining the original error as its cause.</returns>
        private static InvalidDataException Failure(string path, Exception error) => new InvalidDataException("Settings were retained unchanged. Inspect " + path + ": " + error.Message, error);

        /// <summary>Loads validated data into a fresh value and retains its constructor defaults for absent fields.</summary>
        /// <param name="id">The exact package identity owning the settings.</param>
        /// <typeparam name="T">The serializable payload type to instantiate and validate.</typeparam>
        /// <returns>The new value with the saved or default payload applied.</returns>
        public T Load<T>(string id) where T : new()
        {
            _payloadTypes[id] = typeof(T);
            try
            {
                string json = Read(id).json;
                BrickSettingsJson.Object(json).Validate(typeof(T));
                var value = new T(); JsonUtility.FromJsonOverwrite(json, value);
                ValidateValue(value); return value;
            }
            catch (Exception error) { throw Failure(PathFor(id), error); }
        }

        /// <summary>Saves a typed payload and retains the enabled preference and safely mergeable unknown fields.</summary>
        /// <param name="id">The exact package identity owning the settings.</param>
        /// <param name="value">The non-null value to serialize and save.</param>
        /// <typeparam name="T">The serializable schema used to validate and merge the payload.</typeparam>
        public void Save<T>(string id, T value)
        {
            _payloadTypes[id] = typeof(T);
            if (value == null) throw new ArgumentNullException(nameof(value));
            SavePayload(id, JsonUtility.ToJson(value), typeof(T));
        }

        /// <summary>Saves an object payload using the remembered schema, when available, and retains the latest enabled preference.</summary>
        /// <param name="id">The exact package identity owning the settings.</param>
        /// <param name="json">The proposed replacement JSON object.</param>
        public void SaveJson(string id, string json)
        {
            _payloadTypes.TryGetValue(id, out var type);
            SavePayload(id, json, type);
        }

        /// <summary>Saves a raw object against an owner's field schema, allowing known optional fields to be removed while preserving unrecognized data.</summary>
        /// <param name="id">The exact package identity owning this configuration.</param>
        /// <param name="json">The complete replacement object with any retained unknown fields.</param>
        /// <typeparam name="T">The serializable schema defining fields this owner understands.</typeparam>
        public void SaveJson<T>(string id, string json) where T : new()
        { _payloadTypes[id] = typeof(T); SavePayload(id, json, typeof(T)); }

        /// <summary>Runs owner validation on a typed value when its type provides a check.</summary>
        /// <param name="value">The value populated with saved settings.</param>
        private static void ValidateValue(object value)
        {
            if (value is IValidatedBrickSettings validated)
            {
                string reason = validated.ValidateSettings();
                if (!string.IsNullOrEmpty(reason)) throw new InvalidDataException(reason);
            }
        }

        /// <summary>Checks the known JSON fields and runs typed owner validation when that schema supports it.</summary>
        /// <param name="payload">The parsed object to check.</param>
        /// <param name="type">The optional serializable schema registered for this package.</param>
        private void ValidatePayload(BrickSettingsJson payload, Type type)
        {
            payload.Validate(type);
            if (type != null && typeof(IValidatedBrickSettings).IsAssignableFrom(type))
            {
                object value = Activator.CreateInstance(type); JsonUtility.FromJsonOverwrite(payload.Render(), value); ValidateValue(value);
            }
        }

        /// <summary>Validates the current and proposed payloads, then merges unknown saved fields into the replacement.</summary>
        /// <param name="id">The package identity that owns the settings file.</param>
        /// <param name="json">The proposed replacement JSON object.</param>
        /// <param name="type">The current owner's schema, if known.</param>
        /// <remarks>The write uses the previously read payload and enabled preference to detect changes during the save.</remarks>
        private void SavePayload(string id, string json, Type type)
        {
            try
            {
                var record = Read(id);
                var oldPayload = BrickSettingsJson.Object(record.json); ValidatePayload(oldPayload, type);
                var newPayload = BrickSettingsJson.Object(json); ValidatePayload(newPayload, type);
                if (_validations.TryGetValue(id, out var validation)) validation(json);
                // The merge may retain fields from the existing payload. Keep the pre-merge value for the concurrency check.
                string expectedJson = record.json;
                record.json = BrickSettingsJson.Merge(oldPayload, newPayload, type).Render();
                WriteJsonAtomically(record, expectedJson, record.enabled);
            }
            catch (Exception error) { throw Failure(PathFor(id), error); }
        }

        /// <summary>Flushes an owned temporary file and replaces the settings only if the observed data still matches.</summary>
        /// <param name="record">The proposed enabled preference and merged payload.</param>
        /// <param name="expectedJson">The payload the caller last read.</param>
        /// <param name="expectedEnabled">The enabled preference the caller last read.</param>
        /// <remarks>Preserves other envelope members and removes the temporary file after success or failure.</remarks>
        private void WriteJsonAtomically(BrickSettingsRecord record, string expectedJson, bool expectedEnabled)
        {
            string path = PathFor(record.id);
            string original = File.Exists(path) ? ReadFile(path) : null;
            var document = original == null ? BrickSettingsJson.Object(JsonUtility.ToJson(record)) : BrickSettingsJson.Object(original);
            if (original != null)
            {
                var current = Record(record.id, document);
                if (current.json != expectedJson || current.enabled != expectedEnabled) throw new IOException("The saved configuration changed after it was read. Reload and review the current values.");
            }
            document.Members["enabled"] = BrickSettingsJson.Scalar(record.enabled ? "true" : "false");
            document.Members["json"] = BrickSettingsJson.Scalar(BrickSettingsJson.Quote(record.json));
            BrickSettingsJson.Object(record.json);
            Directory.CreateDirectory(_root); PathFor(record.id);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(document.Render());
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                for (int attempt = 0; ; attempt++)
                {
                    PathFor(record.id);
                    if ((File.Exists(path) ? ReadFile(path) : null) != original) throw new IOException("The settings file changed while saving. Reload and review the current values.");
                    try
                    {
                        if (File.Exists(path)) File.Replace(temporary, path, null);
                        else File.Move(temporary, path);
                        break;
                    }
                    catch (IOException) when (attempt < 4 && original != null && File.Exists(temporary) && File.Exists(path) &&
                        (File.GetAttributes(path) & FileAttributes.ReadOnly) == 0)
                    {
                        // Windows readers can briefly deny replacement. Retain the same owned
                        // temporary file and recheck the original before every bounded attempt.
                        System.Threading.Thread.Sleep(10 << attempt);
                    }
                }
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        /// <summary>Persists the enabled state; God is always enabled.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <param name="enabled">Requested enabled preference; provider startup and cleanup retain the owning lifecycle checks.</param>
        public void SetEnabled(string id, bool enabled)
        {
            if (id == BrickHost.GodId && !enabled) throw new InvalidOperationException("Geurts Game Forge God is always enabled.");
            var record = Read(id);
            _payloadTypes.TryGetValue(id, out var type); ValidatePayload(BrickSettingsJson.Object(record.json), type);
            bool previous = record.enabled;
            record.enabled = enabled;
            try { WriteJsonAtomically(record, record.json, previous); } catch (Exception error) { throw Failure(PathFor(id), error); }
        }

        /// <summary>Deletes exactly this package's settings after a successful, confirmed removal.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        public void Delete(string id) { string path = PathFor(id); if (File.Exists(path)) File.Delete(path); }

        /// <summary>Resolves the package file and rejects symbolic links or junctions within its ownership path.</summary>
        /// <param name="id">The package identity that will form the file name.</param>
        /// <returns>The absolute JSON file path inside the settings directory.</returns>
        private string PathFor(string id)
        {
            if (!ValidId(id)) throw new ArgumentException("Invalid Geurts package identity.", nameof(id));
            if (File.Exists(_root)) throw new IOException("The settings ownership directory is occupied by a file: " + _root);
            // Reject symlink/junction ownership directories, including an existing ancestor.
            for (var directory = new DirectoryInfo(_root); directory != null; directory = directory.Parent)
                if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Settings directory contains a symbolic link or junction: " + directory.FullName);
            var path = Path.Combine(_root, id + ".json");
            if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Settings file is a symbolic link: " + path);
            return path;
        }

    }
}
