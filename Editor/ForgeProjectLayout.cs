// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Reads the documentation's folder registry without maintaining a second directory template.</summary>
    internal static class ForgeProjectLayout
    {
        internal const string DefinitionPath = "GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureDefinition.json";
        private const string Profile = "bootstrap";
        private static readonly char[] _invalidPathCharacters = { ':', '*', '?', '"', '<', '>', '|', '\0' };

        /// <summary>Carries the local folder registry and its declared bootstrap profile.</summary>
        [Serializable] private sealed class Definition
        {
            public string schemaVersion = null;
            public string definitionVersion = null;
            public int managedFolderCount = 0;
            public int projectStructureFolderCount = 0;
            public ProfileDefinition[] creationProfiles = null;
            public string[] contentCategories = null;
            public Folder[] managedFolders = null;
        }
        /// <summary>Declares the identity, owner and expected size of one creation profile.</summary>
        [Serializable] private sealed class ProfileDefinition { public string id = null, owner = null; public int folderCount = 0; }
        /// <summary>Identifies the delegate allowed to use a managed folder for bootstrap.</summary>
        [Serializable] private sealed class DelegatedOwners { public string bootstrap = null; }
        /// <summary>Carries one managed path, parent, requirement and creation permissions.</summary>
        [Serializable] private sealed class Folder
        {
            public string path = null;
            public string requirement = null;
            public string parent = null;
            public string contentCategory = null;
            public Automation automation = null;
        }
        /// <summary>Declares who may create this folder and which profiles apply.</summary>
        [Serializable] private sealed class Automation
        {
            public bool mayCreate = false;
            public bool mayRemove = false;
            public string owner = null;
            public string[] creationProfiles = null;
            public DelegatedOwners delegatedOwners = null;
        }

        /// <summary>Reads and validates both local folder authorities for God's bootstrap profile.</summary>
        /// <param name="root">The Unity project containing the local Commandments.</param>
        /// <param name="checkFolderConflicts">Whether to reject files occupying bootstrap paths.</param>
        /// <returns>The verified bootstrap paths in parent-first order.</returns>
        internal static string[] Read(string root, bool checkFolderConflicts = true)
        {
            string source = SafePath(root, DefinitionPath);
            if (!File.Exists(source))
                throw new InvalidOperationException("Build Forge needs the installed documentation folder template. Use Update Geurts Game Forge Commandments to install the project guidance first.");
            string json = CommandmentsIntegration.ReadLocalDocumentAt(root, "GeurtsTechniques/GeurtsFolderStructureDefinition.json");
            string markdown = CommandmentsIntegration.ReadLocalDocumentAt(root, "GeurtsTechniques/GeurtsFolderStructureTechnique.md");
            var registry = Regex.Match(markdown, @"(?ms)<!-- GEURTS-FOLDER-PATHS:BEGIN -->\s*```text\s*(.*?)\s*```\s*<!-- GEURTS-FOLDER-PATHS:END -->");
            var definition = JsonUtility.FromJson<Definition>(json);
            if (!registry.Success || Regex.Matches(markdown, "GEURTS-FOLDER-PATHS:BEGIN").Count != 1 || Regex.Matches(markdown, "GEURTS-FOLDER-PATHS:END").Count != 1 || definition?.managedFolders == null ||
                !registry.Groups[1].Value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(item => item.Trim()).OrderBy(item => item, StringComparer.Ordinal).SequenceEqual(definition.managedFolders.Select(item => item.path).OrderBy(item => item, StringComparer.Ordinal)))
                throw new InvalidOperationException("The Commandments folder definition and Markdown registry disagree.");
            return Validate(root, definition, checkFolderConflicts);
        }

        /// <summary>Checks whether all previously selected directories exist without creating them.</summary>
        /// <param name="root">The selected Unity project.</param>
        /// <param name="folders">The authorized template paths to inspect.</param>
        /// <param name="detail">The current missing or complete count.</param>
        /// <returns>Whether each selected directory exists.</returns>
        internal static bool Complete(string root, string[] folders, out string detail)
        {
            int missing = 0;
            foreach (string folder in folders)
            {
                string path = SafePath(root, folder);
                if (File.Exists(path)) throw new InvalidOperationException("A file blocks the required folder: " + folder);
                if (!Directory.Exists(path)) missing++;
            }
            detail = missing == 0 ? "All " + folders.Length + " project folders are present." :
                missing + " of " + folders.Length + " project folders still need to be created.";
            return missing == 0;
        }

        /// <summary>Parses one machine-readable definition and checks the bootstrap contract.</summary>
        /// <param name="root">The Unity project used to validate regular paths.</param>
        /// <param name="json">The machine-readable folder definition.</param>
        /// <param name="checkFolderConflicts">Whether to reject files occupying bootstrap paths.</param>
        /// <returns>The verified bootstrap paths in parent-first order.</returns>
        internal static string[] Parse(string root, string json, bool checkFolderConflicts = true) =>
            Validate(root, JsonUtility.FromJson<Definition>(json), checkFolderConflicts);

        /// <summary>Verifies ownership, parent order, exact bootstrap selection and optional folder conflicts.</summary>
        /// <param name="root">The selected Unity project.</param>
        /// <param name="definition">The parsed managed folder registry.</param>
        /// <param name="checkFolderConflicts">Whether occupying files should stop validation.</param>
        /// <returns>The eight allowed parent-first bootstrap paths.</returns>
        private static string[] Validate(string root, Definition definition, bool checkFolderConflicts)
        {
            if (definition == null || definition.schemaVersion != "1.0.0" ||
                !Version.TryParse(definition.definitionVersion, out var version) || version < new Version(0, 13, 0) ||
                definition.managedFolders == null || definition.managedFolders.Length != definition.managedFolderCount)
                throw new InvalidOperationException("Update Commandments: bootstrap needs folder definition 0.13.0 or newer (schema 1.0.0).");

            if (definition.contentCategories == null || !definition.contentCategories.OrderBy(item => item).SequenceEqual(new[] { "unity-project", "generated-content", "tooling", "documentation", "third-party-content" }.OrderBy(item => item)) ||
                definition.creationProfiles == null || definition.creationProfiles.Length != 4 || !definition.creationProfiles.Select(item => item.id).OrderBy(item => item).SequenceEqual(new[] { "bootstrap", "full-project-structure", "native-entry", "gdd-scaffolding" }.OrderBy(item => item)))
                throw new InvalidOperationException("Unsupported folder categories or creation profiles.");
            var profile = definition.creationProfiles?.SingleOrDefault(item => item.id == Profile);
            if (profile == null || profile.owner != "god-bootstrap" || profile.folderCount != 8 || definition.contentCategories == null)
                throw new InvalidOperationException("The bootstrap profile must delegate exactly eight folders to god-bootstrap.");

            var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var directoryNames = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            var selected = new List<Folder>();
            foreach (var folder in definition.managedFolders)
            {
                if (folder == null) throw new InvalidOperationException("The folder definition contains an empty entry.");
                if (!definition.contentCategories.Contains(folder.contentCategory)) throw new InvalidOperationException("Unknown folder category: " + folder.path);
                SafePath(root, folder.path, directoryNames);
                if (!known.TryAdd(folder.path, folder.path))
                    throw new InvalidOperationException("Duplicate folder definition: " + folder.path);
                string parent = folder.path.Contains('/') ? folder.path.Substring(0, folder.path.LastIndexOf('/')) : null;
                // Unity's JSON serializer represents a JSON null string as an empty string.
                if (!string.Equals(parent ?? "", folder.parent ?? "", StringComparison.Ordinal))
                    throw new InvalidOperationException("Incorrect parent in folder definition: " + folder.path);
                if (folder.requirement != "required" && folder.requirement != "optional" || folder.automation?.creationProfiles == null || folder.automation.creationProfiles.Any(id => !definition.creationProfiles.Any(item => item.id == id)))
                    throw new InvalidOperationException("Invalid folder requirement or profile scope: " + folder.path);
                if (folder.automation?.creationProfiles?.Contains(Profile) != true) continue;
                if (!folder.automation.mayCreate || folder.automation.mayRemove || folder.automation.owner != "folder-structure-tool" || folder.automation.delegatedOwners?.bootstrap != profile.owner)
                    throw new InvalidOperationException("Folder creation is not authorized by the definition: " + folder.path);
                selected.Add(folder);
            }
            foreach (var folder in definition.managedFolders)
                if (!string.IsNullOrEmpty(folder.parent) &&
                    (!known.TryGetValue(folder.parent, out string parentPath) || parentPath != folder.parent))
                    throw new InvalidOperationException("The registry omits a parent: " + folder.path);
            if (selected.Count != profile.folderCount)
                throw new InvalidOperationException("The folder definition's bootstrap count is invalid.");
            var allowed = new[] { "Assets", "Assets/_Project", "Assets/_Project/Scenes", "Assets/_Project/Scenes/Boot", "Assets/_Project/Scenes/Frontend", "Assets/_Project/Scenes/Gameplay", "Assets/_Project/Scenes/Test", "Assets/_Project/Scenes/Sandbox" };
            if (!selected.Select(item => item.path).OrderBy(item => item, StringComparer.Ordinal).SequenceEqual(allowed.OrderBy(item => item, StringComparer.Ordinal)))
                throw new InvalidOperationException("The bootstrap profile contains unsupported folders.");
            foreach (var folder in selected)
            {
                if (!string.IsNullOrEmpty(folder.parent) && !selected.Any(item => item.path == folder.parent))
                    throw new InvalidOperationException("The folder profile omits a parent: " + folder.path);
                if (checkFolderConflicts && File.Exists(SafePath(root, folder.path)))
                    throw new InvalidOperationException("A file blocks the required folder: " + folder.path);
            }
            foreach (string sceneFolder in new[] { "Boot", "Frontend", "Gameplay", "Test", "Sandbox" })
                if (!selected.Any(item => item.path == "Assets/_Project/Scenes/" + sceneFolder && item.requirement == "required"))
                    throw new InvalidOperationException("Update Documentation: the required scene folder is missing from its definition: " + sceneFolder);
            return selected.OrderBy(item => item.path.Count(character => character == '/')).ThenBy(item => item.path, StringComparer.Ordinal)
                .Select(item => item.path).ToArray();
        }

        /// <summary>Resolves a project-relative target after rejecting unsafe syntax, case aliases and linked components.</summary>
        /// <param name="root">The project directory used to contain the target.</param>
        /// <param name="relative">The forward-slash path to resolve below the project root.</param>
        /// <returns>The checked absolute path.</returns>
        internal static string SafePath(string root, string relative) => SafePath(root, relative, null);

        /// <summary>Checks path containment and links while allowing one folder validation to reuse sibling names.</summary>
        /// <param name="root">The project directory used to contain the target.</param>
        /// <param name="relative">The forward-slash path to resolve below the project root.</param>
        /// <param name="directoryNames">Optional case lookup owned by the current synchronous validation.</param>
        /// <returns>The checked absolute path.</returns>
        private static string SafePath(string root, string relative,
            Dictionary<string, Dictionary<string, string>> directoryNames)
        {
            if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\') || Path.IsPathRooted(relative))
                throw new InvalidOperationException("Invalid project-relative path: " + relative);

            string[] parts = relative.Split('/');
            foreach (string part in parts)
                if (!IsSafeSegment(part)) throw new InvalidOperationException("Invalid project-relative path: " + relative);

            string current = Path.GetFullPath(root);
            for (string ancestor = current; !string.IsNullOrEmpty(ancestor); ancestor = Path.GetDirectoryName(ancestor))
                CheckLink(ancestor);

            foreach (string part in parts)
            {
                if (Directory.Exists(current))
                {
                    string existingName = ExistingName(current, part, directoryNames);
                    if (existingName != null && existingName != part)
                        throw new InvalidOperationException("Existing path differs only in case: " + Path.Combine(current, existingName));
                }
                current = Path.Combine(current, part);
                CheckLink(current);
            }
            return current;
        }

        /// <summary>Finds the first case-insensitive sibling match and optionally indexes the directory for this read.</summary>
        /// <param name="directory">The checked directory to enumerate.</param>
        /// <param name="requested">The requested name at this path segment.</param>
        /// <param name="directoryNames">The current validation's optional sibling cache.</param>
        /// <returns>The existing spelling or null when that sibling is absent.</returns>
        private static string ExistingName(string directory, string requested,
            Dictionary<string, Dictionary<string, string>> directoryNames)
        {
            if (directoryNames == null)
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
                {
                    string name = Path.GetFileName(entry);
                    if (string.Equals(name, requested, StringComparison.OrdinalIgnoreCase)) return name;
                }
                return null;
            }

            if (!directoryNames.TryGetValue(directory, out var siblings))
            {
                siblings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
                {
                    string name = Path.GetFileName(entry);
                    siblings.TryAdd(name, name);
                }
                directoryNames.Add(directory, siblings);
            }
            return siblings.TryGetValue(requested, out string match) ? match : null;
        }

        /// <summary>Checks one path segment without following it or allocating a per-segment search table.</summary>
        /// <param name="segment">The candidate pathname component.</param>
        /// <returns>Whether the segment is an admissible project name under Windows path rules.</returns>
        private static bool IsSafeSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment) || segment == "." || segment == ".." ||
                segment.EndsWith(".", StringComparison.Ordinal) || segment.EndsWith(" ", StringComparison.Ordinal) ||
                segment.IndexOfAny(_invalidPathCharacters) >= 0)
                return false;
            foreach (char character in segment)
                if (char.IsControl(character)) return false;

            return !Regex.IsMatch(segment, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase);
        }

        /// <summary>Rejects existing reparse points and tolerates a currently missing path.</summary>
        /// <param name="path">One absolute root or descendant component.</param>
        private static void CheckLink(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Build Forge cannot follow a linked file or folder: " + path);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }
}
