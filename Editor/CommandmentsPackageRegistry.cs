// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Geurts.GameForge.God.Editor.Commandments;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Validated, read-only package membership and selected-document metadata from one local Commandments copy.</summary>
    /// <remarks>Help: use Read with the explicit project root, then GetVersion or GetSelectedMetadataJson. Reads are bounded and local, never install content or inspect game design. Invalid new data never falls back to a historical inventory.</remarks>
    public sealed class CommandmentsPackageRegistry
    {
        /// <summary>Exact archive-relative path of the manifest-owned schema-1 registry.</summary>
        public const string RegistryPath = "GeurtsTechniques/GeurtsDocumentationRegistry.json";
        /// <summary>Single startup authority used by Commandments 0.68.0 and newer.</summary>
        public const string EntryPath = "AGENTS.md";
        private const string ManifestPath = "GeurtsTechniqueManifest.md";
        private const string InventoryBegin = "<!-- GEURTS-PACKAGE-FILES:BEGIN -->";
        private const string InventoryEnd = "<!-- GEURTS-PACKAGE-FILES:END -->";
        private const string Declaration = "<!-- GEURTS-REGISTRY: " + RegistryPath + " -->";
        private static readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);
        private readonly RegistryData _data;
        private readonly Dictionary<string, FileRecord> _files;

        /// <summary>Exact same-copy documentation package version, distinct from brick and schema versions.</summary>
        public string PackageVersion => _data.packageVersion;
        /// <summary>Whether this manifest explicitly selected the supported JSON format.</summary>
        public bool UsesJsonRegistry { get; }
        /// <summary>Registered paths in source order; membership grants no execution or project access.</summary>
        public IReadOnlyList<string> Paths { get; }
        /// <summary>Files that define this index and must be included in guidance fingerprints.</summary>
        public IReadOnlyList<string> SourcePaths { get; }
        /// <summary>The selected startup/registry source, retained for exact context and stale-review checks.</summary>
        public string EntryRelativePath { get; }

        /// <summary>Creates an immutable view after complete shape, identity and record validation.</summary>
        private CommandmentsPackageRegistry(RegistryData data, bool usesJson, string entryPath)
        {
            _data = data;
            UsesJsonRegistry = usesJson;
            _files = data.files.ToDictionary(file => file.path, StringComparer.Ordinal);
            Paths = Array.AsReadOnly(data.files.Select(file => file.path).ToArray());
            EntryRelativePath = entryPath;
            SourcePaths = Array.AsReadOnly(usesJson ? new[] { entryPath, RegistryPath } : new[] { entryPath });
        }

        /// <summary>Reads the explicit project's managed copy through God's existing bounded, regular-path byte reader.</summary>
        /// <param name="projectRoot">Explicit Unity root; no root discovery or content acquisition occurs.</param>
        /// <returns>A validated local index, or an actionable exception without changing any file.</returns>
        public static CommandmentsPackageRegistry Read(string projectRoot)
        {
            string entryPath = GetEntryPath(projectRoot);
            var registry = Parse(Decode(CommandmentsIntegration.ReadLocalBytes(projectRoot, entryPath)),
                path => CommandmentsIntegration.ReadLocalBytes(projectRoot, path), entryPath);
            if (entryPath != EntryPath && new Version(registry.PackageVersion) >= new Version(0, 68, 0))
                throw new InvalidDataException("Commandments 0.68.0 and newer require their complete AGENTS.md startup authority.");
            return registry;
        }

        /// <summary>Selects the local authority without network work; an existing invalid AGENTS entry never falls back.</summary>
        /// <param name="projectRoot">Explicit project root containing the managed documentation copy.</param>
        /// <returns>AGENTS.md when present, otherwise the historical manifest for older complete packages.</returns>
        public static string GetEntryPath(string projectRoot)
        {
            string relative = CommandmentsIntegration.ManagedContentDirectory + "/" + EntryPath;
            DocumentationFileOperations.EnsureManagedTargetIsRegular(projectRoot, relative, false);
            return File.Exists(DocumentationFileOperations.GetSafeFullPath(projectRoot, relative)) ? EntryPath : ManifestPath;
        }

        /// <summary>Resolves an explicitly supplied manifest, using a caller-owned bounded regular-package reader only when JSON is declared.</summary>
        /// <param name="manifest">Complete manifest from the selected package copy.</param>
        /// <param name="readFile">Same-copy, read-only guarded byte reader; required for declared JSON data.</param>
        /// <returns>The sole selected inventory; conflicting, unsupported and malformed formats fail visibly.</returns>
        public static CommandmentsPackageRegistry Parse(string manifest, Func<string, byte[]> readFile = null) => Parse(manifest, readFile, ManifestPath);

        /// <summary>Parses the explicitly selected startup source without substituting a legacy source after failure.</summary>
        /// <param name="manifest">Complete selected entry text.</param>
        /// <param name="readFile">Guarded read-only same-copy byte reader.</param>
        /// <param name="entryPath">AGENTS.md or the historical manifest identity.</param>
        /// <returns>Validated metadata bound to its exact authority source.</returns>
        public static CommandmentsPackageRegistry Parse(string manifest, Func<string, byte[]> readFile, string entryPath)
        {
            if (entryPath != ManifestPath && entryPath != EntryPath) throw new InvalidDataException("Unsupported documentation entry path.");
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));
            if (_utf8.GetByteCount(manifest) > 4 * 1024 * 1024) throw new InvalidDataException("The manifest exceeds the 4 MiB read bound.");
            var versions = Regex.Matches(manifest, @"(?m)^\*\*Version:\*\*[ \t]+(?<version>(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*))[ \t]*\r?$");
            if (versions.Count != 1) throw new InvalidDataException("The package manifest must declare one semantic version.");
            string packageVersion = versions[0].Groups["version"].Value;
            bool jsonSelected = manifest.Contains("GEURTS-REGISTRY");
            RegistryData data;
            if (jsonSelected)
            {
                if (Regex.Matches(manifest, Regex.Escape(Declaration)).Count != 1 ||
                    Regex.Matches(manifest, "GEURTS-REGISTRY").Count != 1 || manifest.Contains("GEURTS-PACKAGE-FILES:") ||
                    manifest.Contains("GEURTS-READ-SECTIONS:"))
                    throw new InvalidDataException("Unsupported, duplicate or conflicting package registry declaration.");
                if (readFile == null) throw new InvalidDataException("The declared JSON registry requires a complete same-copy package reader.");
                string json = Decode(readFile(RegistryPath));
                DocumentationContractJsonShapeValidator.ValidateRegistry(json);
                data = JsonUtility.FromJson<RegistryData>(json);
                if (data == null || data.schemaVersion != "1.0.0" || data.packageVersion != packageVersion)
                    throw new InvalidDataException("Unsupported registry schema or package version mismatch; update the complete compatible copy.");
            }
            else data = ReadLegacyInventory(manifest, packageVersion);
            if (entryPath == EntryPath && !jsonSelected) throw new InvalidDataException("AGENTS.md must declare the supported JSON registry.");
            ValidateRecords(data, jsonSelected, entryPath);
            return new CommandmentsPackageRegistry(data, jsonSelected, entryPath);
        }

        /// <summary>Returns the registered document version and refuses unknown paths.</summary>
        /// <param name="path">Exact case-sensitive package-relative file identity.</param>
        /// <returns>The document version, not an installed brick version.</returns>
        public string GetVersion(string path)
        {
            if (!_files.TryGetValue(path, out FileRecord record)) throw new InvalidDataException("Unregistered Commandments document: " + path);
            return record.version;
        }

        /// <summary>Projects only explicitly selected document records and their conditions for an AI context or preview.</summary>
        /// <param name="documents">Already selected exact paths; this method does not classify a task or select owners.</param>
        /// <returns>Clearly labelled metadata, never a complete inventory or proof that rules have been read.</returns>
        public string GetSelectedMetadataJson(IEnumerable<string> documents)
        {
            if (documents == null) throw new ArgumentNullException(nameof(documents));
            var selected = new HashSet<string>(documents, StringComparer.Ordinal);
            foreach (string path in selected) GetVersion(path);
            var metadata = new SelectedMetadata
            {
                schemaVersion = _data.schemaVersion, packageVersion = PackageVersion,
                files = _data.files.Where(file => selected.Contains(file.path)).ToArray(),
                controlledSections = _data.controlledSections.Where(section => selected.Contains(section.document)).ToArray()
            };
            return JsonUtility.ToJson(metadata);
        }

        /// <summary>Reads only the demonstrated historical table format, preserving its version and role meanings.</summary>
        private static RegistryData ReadLegacyInventory(string manifest, string packageVersion)
        {
            var blocks = Regex.Matches(manifest, "(?s)" + Regex.Escape(InventoryBegin) + "(?<rows>.*?)" + Regex.Escape(InventoryEnd));
            if (blocks.Count != 1 || Regex.Matches(manifest, Regex.Escape(InventoryBegin)).Count != 1 ||
                Regex.Matches(manifest, Regex.Escape(InventoryEnd)).Count != 1)
                throw new InvalidDataException("The legacy package-file inventory is missing or ambiguous.");
            var files = new List<FileRecord>();
            foreach (string line in blocks[0].Groups["rows"].Value.Replace("\r\n", "\n").Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line) || line == "| Path | Version | Role |" || line == "|---|---:|---|") continue;
                var row = Regex.Match(line, @"^\| `(?<path>[^`]+)` \| (?<version>[^|]+) \| (?<role>.+) \|$");
                if (!row.Success) throw new InvalidDataException("Malformed legacy package-file row.");
                files.Add(new FileRecord { path = row.Groups["path"].Value, version = row.Groups["version"].Value, role = row.Groups["role"].Value });
            }
            return new RegistryData { schemaVersion = "legacy_markdown", packageVersion = packageVersion, files = files.ToArray(), controlledSections = Array.Empty<SectionRecord>() };
        }

        /// <summary>Checks complete record shape, safe identities, uniqueness and protected-section boundaries before exposing metadata.</summary>
        private static void ValidateRecords(RegistryData data, bool jsonSelected, string entryPath)
        {
            if (data.files == null || data.files.Length == 0 || data.files.Length > 10000 || data.controlledSections == null || data.controlledSections.Length > 10000)
                throw new InvalidDataException("Registry arrays are absent, empty or exceed the supported record bound.");
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FileRecord file in data.files)
            {
                if (file == null) throw new InvalidDataException("Empty package file record.");
                ValidatePath(file.path);
                if (!paths.Add(file.path) || !IsDocumentVersion(file.version) || string.IsNullOrWhiteSpace(file.role))
                    throw new InvalidDataException("Duplicate path or invalid file version/role: " + file.path);
            }
            if (jsonSelected)
                foreach (string required in entryPath == EntryPath ? new[] { EntryPath, RegistryPath } : new[] { "AI_READ_FIRST.md", ManifestPath, RegistryPath })
                    if (!data.files.Any(file => file.path == required && file.version == data.packageVersion))
                        throw new InvalidDataException("Missing or mismatched registry bootstrap record: " + required);
            var identifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var headings = new HashSet<string>(StringComparer.Ordinal);
            foreach (SectionRecord section in data.controlledSections)
            {
                if (section == null || !data.files.Any(file => file.path == section.document) ||
                    !section.document.EndsWith(".md", StringComparison.Ordinal) || IsProtected(section.document) ||
                    section.id == null || section.id == "core" || !Regex.IsMatch(section.id, @"^[a-z][a-z0-9]*(?:_[a-z0-9]+)*$") ||
                    !identifiers.Add(section.document + "|" + section.id) || string.IsNullOrWhiteSpace(section.heading) ||
                    string.IsNullOrWhiteSpace(section.whenRequired) || !headings.Add(section.document + "|" + section.heading))
                    throw new InvalidDataException("Invalid, duplicate, protected or ambiguous controlled-section record.");
            }
        }

        /// <summary>Preserves package containment and rejects Windows aliases and metadata paths before any caller uses them.</summary>
        private static void ValidatePath(string path)
        {
            DocumentationFileOperations.ValidateRelativePath(path);
            foreach (string segment in path.Split('/'))
                if (segment.Equals(".git", StringComparison.OrdinalIgnoreCase) || segment.EndsWith(".", StringComparison.Ordinal) || segment.EndsWith(" ", StringComparison.Ordinal) ||
                    segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Regex.IsMatch(segment, @"^(?i:con|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|$)"))
                    throw new InvalidDataException("Unsafe package registry path: " + path);
        }

        /// <summary>Recognizes document-version spellings retained by the current and historical package inventories.</summary>
        private static bool IsDocumentVersion(string value) => value != null && Regex.IsMatch(value, @"^(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*))?$");

        /// <summary>Identifies entries and exact installer payloads that never permit partial selection.</summary>
        private static bool IsProtected(string path) => path == EntryPath || path == "AI_READ_FIRST.md" || path == ManifestPath ||
            path == "GeurtsTechniques/GeurtsAgentTechnique.md" || path == "GeurtsTechniques/GeurtsGitIgnoreTechnique.md" ||
            path == "GeurtsTechniques/GeurtsGitAttributesTechnique.md" || path.StartsWith("Tools/AIAgentInstructionTemplates/", StringComparison.Ordinal);

        /// <summary>Strictly decodes a bounded local UTF-8 source without altering its stored bytes.</summary>
        private static string Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length > 4 * 1024 * 1024) throw new InvalidDataException("Registry source is missing or exceeds the 4 MiB read bound.");
            return _utf8.GetString(bytes).TrimStart('\ufeff');
        }

        /// <summary>Closed schema-1 wire data validated before Unity deserialization.</summary>
        [Serializable] private sealed class RegistryData
        {
            public string schemaVersion = null, packageVersion = null;
            public FileRecord[] files = null;
            public SectionRecord[] controlledSections = null;
        }
        /// <summary>Exact registered package file identity, document version and descriptive role.</summary>
        [Serializable] private sealed class FileRecord
        {
            public string path = null, version = null, role = null;
        }
        /// <summary>Manifest-owned conditional section data, never a second task-routing authority.</summary>
        [Serializable] private sealed class SectionRecord
        {
            public string document = null, id = null, heading = null, whenRequired = null;
        }
        /// <summary>Explicitly labelled projection for selected documents; it is not a complete package registry.</summary>
        [Serializable] private sealed class SelectedMetadata
        {
            public string schemaVersion = null, packageVersion = null;
            public string scope = "selected_document_records_only_metadata_is_not_rule_reading";
            public FileRecord[] files = null;
            public SectionRecord[] controlledSections = null;
        }
    }
}
