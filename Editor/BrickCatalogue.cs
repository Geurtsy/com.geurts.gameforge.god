// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Serialized catalogue envelope describing released and planned Forge owners and their exact installation metadata.</summary>
    [Serializable]
    public sealed class BrickCatalogue
    {
        public int schemaVersion;
        public string publishedUtc;
        public CatalogueEntry[] bricks = Array.Empty<CatalogueEntry>();

        /// <summary>Parses bounded, data-only catalogue content and rejects invalid identities and sources.</summary>
        /// <param name="json">Caller-supplied string input selecting the json for this operation.</param>
        /// <returns>The BrickCatalogue result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static BrickCatalogue Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 262144) throw new InvalidDataException("Catalogue is empty or exceeds 256 KiB.");
            var value = JsonUtility.FromJson<BrickCatalogue>(json);
            if (value == null || value.schemaVersion != 1 || value.bricks == null || value.bricks.Length > 128)
                throw new InvalidDataException("Unsupported or malformed catalogue. Expected schema 1 and at most 128 entries.");
            var identities = new HashSet<string>();
            foreach (var entry in value.bricks)
            {
                if (entry == null || !BrickSettingsStore.ValidId(entry.id) || !identities.Add(entry.id) ||
                    entry.name == null || !entry.name.StartsWith("Geurts Game Forge ", StringComparison.Ordinal) ||
                    string.IsNullOrWhiteSpace(entry.description) || !Https(entry.website))
                    throw new InvalidDataException("Catalogue entry has an invalid or duplicate identity, name, description or website.");
                if (entry.dependencies == null || entry.dependencies.Any(item => item == null || !BrickSettingsStore.ValidId(item.id)))
                    throw new InvalidDataException("Invalid dependency data for " + entry.id);
                if (entry.released && (string.IsNullOrWhiteSpace(entry.version) || !ValidSource(entry)))
                    throw new InvalidDataException("Released entry has no valid installable source: " + entry.id);
                if (entry.id != BrickHost.GodId && entry.id != BrickHost.DocumentationId &&
                    entry.id != "com.geurts.gameforge.bigbang" && entry.id != "com.geurts.gameforge.compatibility" &&
                    !entry.dependencies.Any(item => item.id == BrickHost.GodId))
                    throw new InvalidDataException("Every brick must directly require Geurts Game Forge God: " + entry.id);
            }
            return value;
        }

        /// <summary>Accepts an absolute HTTPS address without embedded credentials.</summary>
        /// <param name="value">The candidate address.</param>
        /// <returns>Whether the address meets the transport and credential rules.</returns>
        internal static bool Https(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo);
        /// <summary>Admits remote Git catalogue entries with an explicit revision beyond the default alias or main branch.</summary>
        /// <param name="entry">The catalogue entry to validate.</param>
        /// <returns>Whether the source passes the catalogue checks.</returns>
        internal static bool ValidSource(CatalogueEntry entry)
        {
            if (entry.sourceKind != "git" || entry.developmentOnly || !Https(entry.source)) return false;
            try
            {
                var source = UpdateChecker.GitSource.Parse(entry.source);
                return entry.source.Contains(".git") && entry.source.Contains("#") && source.Revision != "HEAD" && source.Revision != "main";
            }
            catch (Exception) { return false; }
        }
    }

    /// <summary>One catalogue owner with its published identity, version, Git source, Unity compatibility and prerequisite declarations.</summary>
    [Serializable]
    public sealed class CatalogueEntry
    {
        public string id;
        public string name;
        public string description;
        public string website;
        public string version;
        public bool released;
        public bool developmentOnly;
        public bool compatibilityOnly;
        public string sourceKind;
        public string source;
        public string minimumUnity;
        public string maximumUnity;
        public string[] requiredTools = Array.Empty<string>();
        public CatalogueDependency[] dependencies = Array.Empty<CatalogueDependency>();
    }
    /// <summary>One required Forge provider identity and minimum compatible version in a catalogue entry.</summary>
    [Serializable]
    public sealed class CatalogueDependency { public string id; public string minimumVersion; }

    /// <summary>Semantic version ordering including numeric prerelease identifiers.</summary>
    public sealed class SemanticVersion : IComparable<SemanticVersion>
    {
        private int[] _parts;
        private string[] _pre;
        /// <summary>Parses an exact semantic version, without accepting Unity patch suffixes as package versions.</summary>
        /// <param name="text">Caller-supplied string input selecting the text for this operation.</param>
        /// <param name="value">The SemanticVersion value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public static bool TryParse(string text, out SemanticVersion value)
        {
            value = null;
            var match = Regex.Match(text ?? "", @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$");
            if (!match.Success) return false;
            var parts = new int[3];
            for (int i = 0; i < 3; i++) if (!int.TryParse(match.Groups[i + 1].Value, out parts[i])) return false;
            value = new SemanticVersion { _parts = parts, _pre = match.Groups[4].Success ? match.Groups[4].Value.Split('.') : Array.Empty<string>() };
            return true;
        }
        /// <summary>Compares release precedence; build metadata does not affect ordering.</summary>
        /// <param name="other">Caller-supplied SemanticVersion input selecting the other for this operation.</param>
        /// <returns>The int result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public int CompareTo(SemanticVersion other)
        {
            for (int i = 0; i < 3; i++) if (_parts[i] != other._parts[i]) return _parts[i].CompareTo(other._parts[i]);
            if (_pre.Length == 0 || other._pre.Length == 0) return (_pre.Length == 0 ? 1 : 0).CompareTo(other._pre.Length == 0 ? 1 : 0);
            for (int i = 0; i < Math.Min(_pre.Length, other._pre.Length); i++)
            {
                bool a = int.TryParse(_pre[i], out int av), b = int.TryParse(other._pre[i], out int bv);
                int result = a && b ? av.CompareTo(bv) : a != b ? (a ? -1 : 1) : string.CompareOrdinal(_pre[i], other._pre[i]);
                if (result != 0) return result;
            }
            return _pre.Length.CompareTo(other._pre.Length);
        }
    }
}
