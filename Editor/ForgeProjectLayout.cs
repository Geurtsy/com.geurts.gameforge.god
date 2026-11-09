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
        [Serializable] private sealed class ProfileDefinition { public string id = null, owner = null; public int folderCount = 0; }
        [Serializable] private sealed class DelegatedOwners { public string bootstrap = null; }
        [Serializable] private sealed class Folder
        {
            public string path = null;
            public string requirement = null;
            public string parent = null;
            public string contentCategory = null;
            public Automation automation = null;
        }
        [Serializable] private sealed class Automation
        {
            public bool mayCreate = false;
            public bool mayRemove = false;
            public string owner = null;
            public string[] creationProfiles = null;
            public DelegatedOwners delegatedOwners = null;
        }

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
            return Parse(root, json, checkFolderConflicts);
        }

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

        internal static string[] Parse(string root, string json, bool checkFolderConflicts = true)
        {
            var definition = JsonUtility.FromJson<Definition>(json);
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

            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var selected = new List<Folder>();
            foreach (var folder in definition.managedFolders)
            {
                if (folder == null) throw new InvalidOperationException("The folder definition contains an empty entry.");
                if (!definition.contentCategories.Contains(folder.contentCategory)) throw new InvalidOperationException("Unknown folder category: " + folder.path);
                SafePath(root, folder.path);
                if (!known.Add(folder.path)) throw new InvalidOperationException("Duplicate folder definition: " + folder.path);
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
                if (!string.IsNullOrEmpty(folder.parent) && !definition.managedFolders.Any(item => item.path == folder.parent)) throw new InvalidOperationException("The registry omits a parent: " + folder.path);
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

        // Check every existing ancestor before writing; links cannot redirect setup outside this project.
        internal static string SafePath(string root, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\') || Path.IsPathRooted(relative) ||
                relative.Split('/').Any(part => string.IsNullOrWhiteSpace(part) || part == "." || part == ".." ||
                    part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal) ||
                    part.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|', '\0' }) >= 0 ||
                    part.Any(char.IsControl) || Regex.IsMatch(part, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|$)", RegexOptions.IgnoreCase)))
                throw new InvalidOperationException("Invalid project-relative path: " + relative);
            string current = Path.GetFullPath(root);
            for (string ancestor = current; !string.IsNullOrEmpty(ancestor); ancestor = Path.GetDirectoryName(ancestor)) CheckLink(ancestor);
            foreach (string part in relative.Split('/'))
            {
                if (Directory.Exists(current))
                {
                    string actual = Directory.EnumerateFileSystemEntries(current).Select(Path.GetFileName).FirstOrDefault(item => string.Equals(item, part, StringComparison.OrdinalIgnoreCase));
                    if (actual != null && actual != part) throw new InvalidOperationException("Existing path differs only in case: " + Path.Combine(current, actual));
                }
                current = Path.Combine(current, part);
                CheckLink(current);
            }
            return current;
        }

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
