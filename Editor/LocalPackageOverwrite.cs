// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using UnityEngine;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Replaces only a confirmed package source folder after Unity has installed the verified release.</summary>
    internal static class LocalPackageOverwrite
    {
        [Serializable] private sealed class Manifest { public string name, version; }

        internal static void ValidateTarget(string folder, string id)
        {
            string path = Normalize(folder);
            string project = Normalize(CatalogueService.ProjectRoot);
            if (!id.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal) || path == Path.GetPathRoot(path) ||
                SameOrInside(project, path) || SameOrInside(path, Path.Combine(project, "Assets")) ||
                SameOrInside(path, Path.Combine(project, "Library")) || SameOrInside(path, Path.Combine(project, "ProjectSettings")) ||
                SameOrInside(path, Path.Combine(project, "Docs")) || SameOrInside(path, Path.Combine(project, "GeurtsGameForgeDocumentation")))
                throw new InvalidOperationException("The overwrite target must be a package source folder, not a project, generated package cache, or documentation folder.");
            ValidateParents(path);
            var manifest = ReadManifest(path);
            if (manifest?.name != id) throw new InvalidDataException("The overwrite folder no longer contains package " + id + ".");
            ValidateTree(path);
        }

        internal static void Apply(string source, string target, string id, string version)
        {
            source = Normalize(source); target = Normalize(target);
            ValidateTarget(target, id);
            if (SameOrInside(source, target) || SameOrInside(target, source)) throw new InvalidOperationException("Published and local package folders must be separate.");
            ValidateParents(source); ValidateTree(source);
            var manifest = ReadManifest(source);
            if (manifest?.name != id || manifest.version != version) throw new InvalidDataException("Published package identity/version changed before local overwrite.");
            // No backup: the confirmed warning explicitly authorizes losing edits and extra package files.
            foreach (string entry in Directory.GetFileSystemEntries(target))
            {
                if (Path.GetFileName(entry).Equals(".git", StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.Exists(entry)) Directory.Delete(entry, true); else File.Delete(entry);
            }
            CopyTree(source, target);
        }

        private static Manifest ReadManifest(string folder) => JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(folder, "package.json")));
        private static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("A package source folder is required.");
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        private static bool SameOrInside(string path, string parent) => string.Equals(path, parent, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(parent.TrimEnd('/', '\\') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        private static void ValidateParents(string path)
        {
            for (var directory = new DirectoryInfo(path); directory != null; directory = directory.Parent)
                if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Package overwrite does not follow symbolic links or junctions: " + directory.FullName);
        }
        private static void ValidateTree(string folder)
        {
            foreach (string entry in Directory.GetFileSystemEntries(folder))
            {
                if (Path.GetFileName(entry).Equals(".git", StringComparison.OrdinalIgnoreCase)) continue;
                var attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Package overwrite does not follow symbolic links or junctions: " + entry);
                if ((attributes & FileAttributes.Directory) != 0) ValidateTree(entry);
            }
        }
        private static void CopyTree(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (string entry in Directory.GetFileSystemEntries(source))
            {
                if (Path.GetFileName(entry).Equals(".git", StringComparison.OrdinalIgnoreCase)) continue;
                string destination = Path.Combine(target, Path.GetFileName(entry));
                if (Directory.Exists(entry)) CopyTree(entry, destination); else File.Copy(entry, destination, true);
            }
        }
    }
}
