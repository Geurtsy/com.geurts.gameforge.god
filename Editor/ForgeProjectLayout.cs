// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Reads the documentation's folder registry without maintaining a second directory template.</summary>
    internal static class ForgeProjectLayout
    {
        internal const string DefinitionPath = "GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureDefinition.json";
        private const string Profile = "full-project-structure";

        [Serializable] private sealed class Definition
        {
            public string schemaVersion;
            public string definitionVersion;
            public int managedFolderCount;
            public int projectStructureFolderCount;
            public Folder[] managedFolders;
        }
        [Serializable] private sealed class Folder
        {
            public string path;
            public string requirement;
            public string parent;
            public Automation automation;
        }
        [Serializable] private sealed class Automation
        {
            public bool mayCreate;
            public bool mayRemove;
            public string owner;
            public string[] creationProfiles;
        }

        internal static string[] Read(string root, bool checkFolderConflicts = true)
        {
            string source = SafePath(root, DefinitionPath);
            if (!File.Exists(source))
                throw new InvalidOperationException("Build Forge needs the installed documentation folder template. Use Update Geurts Game Forge Documentation to install the project guidance first.");
            return Parse(root, File.ReadAllText(source), checkFolderConflicts);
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
                !Version.TryParse(definition.definitionVersion, out var version) || version < new Version(0, 11, 0) ||
                definition.managedFolders == null || definition.managedFolders.Length != definition.managedFolderCount)
                throw new InvalidOperationException("Update Documentation to 0.14.0 or later: Build Forge requires a valid folder definition 0.11.0 or later (schema 1.0.0).");

            var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var selected = new List<Folder>();
            foreach (var folder in definition.managedFolders)
            {
                if (folder == null) throw new InvalidOperationException("The folder definition contains an empty entry.");
                SafePath(root, folder.path);
                if (!known.Add(folder.path)) throw new InvalidOperationException("Duplicate folder definition: " + folder.path);
                string parent = folder.path.Contains('/') ? folder.path.Substring(0, folder.path.LastIndexOf('/')) : null;
                // Unity's JSON serializer represents a JSON null string as an empty string.
                if (!string.Equals(parent ?? "", folder.parent ?? "", StringComparison.Ordinal))
                    throw new InvalidOperationException("Incorrect parent in folder definition: " + folder.path);
                if (folder.automation?.creationProfiles?.Contains(Profile) != true) continue;
                if (!folder.automation.mayCreate || folder.automation.mayRemove || folder.automation.owner != "folder-structure-tool")
                    throw new InvalidOperationException("Folder creation is not authorized by the definition: " + folder.path);
                selected.Add(folder);
            }
            if (selected.Count == 0 || selected.Count != definition.projectStructureFolderCount)
                throw new InvalidOperationException("The folder definition's project structure count is invalid.");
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
                    part.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|', '\0' }) >= 0))
                throw new InvalidOperationException("Invalid project-relative path: " + relative);
            string current = Path.GetFullPath(root);
            CheckLink(current);
            foreach (string part in relative.Split('/'))
            {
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
