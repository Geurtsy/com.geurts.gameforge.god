// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Geurts.GameForge.God
{
    [Serializable]
    public sealed class BrickSettingsRecord
    {
        public string id;
        public bool enabled = true;
        public string json = "{}";
    }

    [Serializable]
    public sealed class BrickSettingsBundle { public BrickSettingsRecord[] bricks = Array.Empty<BrickSettingsRecord>(); }

    /// <summary>One owned JSON file per package. Package updates never write or reset these files.</summary>
    public sealed class BrickSettingsStore
    {
        private readonly string _root;
        private readonly BrickSettingsBundle _defaults;
        public string Root => _root;

        /// <summary>Creates a store in the supplied ownership directory, without writing any files.</summary>
        public BrickSettingsStore(string root, BrickSettingsBundle defaults = null)
        {
            _root = Path.GetFullPath(root);
            _defaults = defaults ?? new BrickSettingsBundle();
        }

        /// <summary>Validates a package identifier before it is used as a file name.</summary>
        public static bool ValidId(string id) => id != null && Regex.IsMatch(id, @"^com\.geurts\.gameforge\.[a-z0-9][a-z0-9.-]*$") && !id.Contains("..");

        /// <summary>Reads saved data, or fresh defaults when no saved file exists. Malformed saved data is reported.</summary>
        public BrickSettingsRecord Read(string id)
        {
            string path = PathFor(id);
            if (File.Exists(path))
            {
                var record = JsonUtility.FromJson<BrickSettingsRecord>(File.ReadAllText(path));
                if (record == null || record.id != id || record.json == null)
                    throw new InvalidDataException("Saved settings are malformed for " + id + ". Inspect " + path);
                return record;
            }
            foreach (var record in _defaults.bricks)
                if (record.id == id) return new BrickSettingsRecord { id = id, enabled = record.enabled, json = record.json };
            return new BrickSettingsRecord { id = id };
        }

        /// <summary>Loads the brick's data while retaining constructor defaults for a fresh installation.</summary>
        public T Load<T>(string id) where T : new()
        {
            var value = new T();
            JsonUtility.FromJsonOverwrite(Read(id).json, value);
            return value;
        }

        /// <summary>Persists only this brick's data, preserving its enabled flag.</summary>
        public void Save<T>(string id, T value)
        {
            var record = Read(id);
            record.json = JsonUtility.ToJson(value);
            Write(record);
        }

        /// <summary>Persists a caller-validated JSON object payload, retaining a freshly read enabled flag.</summary>
        public void SaveJson(string id, string json)
        {
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                throw new ArgumentException("A validated JSON object payload is required.", nameof(json));
            var record = Read(id);
            record.json = json;
            WriteJsonAtomically(record);
        }

        private void WriteJsonAtomically(BrickSettingsRecord record)
        {
            string path = PathFor(record.id);
            Directory.CreateDirectory(_root);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(JsonUtility.ToJson(record, true));
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                PathFor(record.id);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        /// <summary>Persists the enabled state; God is always enabled.</summary>
        public void SetEnabled(string id, bool enabled)
        {
            if (id == BrickHost.GodId && !enabled) throw new InvalidOperationException("Geurts Game Forge God is always enabled.");
            var record = Read(id);
            record.enabled = enabled;
            Write(record);
        }

        /// <summary>Deletes exactly this package's settings after a successful, confirmed removal.</summary>
        public void Delete(string id) { string path = PathFor(id); if (File.Exists(path)) File.Delete(path); }

        private string PathFor(string id)
        {
            if (!ValidId(id)) throw new ArgumentException("Invalid Geurts package identity.", nameof(id));
            // Reject symlink/junction ownership directories, including an existing ancestor.
            for (var directory = new DirectoryInfo(_root); directory != null; directory = directory.Parent)
                if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Settings directory contains a symbolic link or junction: " + directory.FullName);
            var path = Path.Combine(_root, id + ".json");
            if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Settings file is a symbolic link: " + path);
            return path;
        }

        private void Write(BrickSettingsRecord record)
        {
            string path = PathFor(record.id);
            Directory.CreateDirectory(_root);
            File.WriteAllText(path, JsonUtility.ToJson(record, true));
        }
    }
}
