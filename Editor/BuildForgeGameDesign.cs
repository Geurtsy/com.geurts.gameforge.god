// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Imports a user-selected Markdown document and owns only its primary and imported-document routing sections in the project manifest.</summary>
    internal static class BuildForgeGameDesign
    {
        internal const string ManifestPath = "Docs/GameDesign/GameDesignManifest.md";
        private const string DesignFolder = "Docs/GameDesign";
        private const string TemplatePath = "GeurtsGameForgeCommandments/Tools/AIAgentInstructionTemplates/GameDesign/GameDesignManifest.md";
        private const string PrimaryBegin = "<!-- GEURTS-GDD-PRIMARY-BEGIN version=\"1.0.0\" -->";
        private const string PrimaryEnd = "<!-- GEURTS-GDD-PRIMARY-END -->";
        private const string IndexBegin = "<!-- GEURTS-GDD-MANIFEST-BEGIN version=\"0.7.0\" -->";
        private const string IndexEnd = "<!-- GEURTS-GDD-MANIFEST-END -->";
        private const string PrimaryLabel = "**Primary document:** `";

        private const string ImportsBegin = "<!-- GEURTS-GDD-IMPORTS-BEGIN version=\"1.0.0\" -->";
        private const string ImportsEnd = "<!-- GEURTS-GDD-IMPORTS-END -->";

        // Retain the explicit single-primary operation for existing callers.
        internal static string Import(string root, string sourcePath) => ImportBatch(root, new[] { sourcePath }, sourcePath, false)[0];

        /// <summary>Imports an explicitly selected batch, preserving the primary unless a selected source is supplied. Returns null when replacement is cancelled.</summary>
        internal static string[] ImportDocuments(string root, string[] sources, string primarySource = null, Func<string[], bool> confirmOverwrite = null) =>
            ImportBatch(root, sources, primarySource, true, confirmOverwrite);

        private sealed class PendingDocument
        {
            internal string Source;
            internal string Relative;
            internal byte[] Bytes;
            internal byte[] Expected;
            internal bool NeedsWrite => Expected == null || !Expected.SequenceEqual(Bytes);
        }

        private static string[] ImportBatch(string root, string[] sources, string primarySource, bool registerImports, Func<string[], bool> confirmOverwrite = null)
        {
            root = ValidateRoot(root);
            if (sources == null || sources.Length == 0) throw new InvalidOperationException("Select at least one Markdown document.");
            var pending = new List<PendingDocument>();
            string designRoot = ForgeProjectLayout.SafePath(root, DesignFolder);
            foreach (string selected in sources)
            {
                string source = ValidateSourcePath(selected);
                string relative = DesignFolder + "/" + (IsWithin(source, designRoot)
                    ? source.Substring(designRoot.Length + 1).Replace('\\', '/') : Path.GetFileName(source));
                string destination = ValidateDocumentPath(root, relative);
                byte[] bytes = File.ReadAllBytes(source);
                ReadText(bytes, "The selected Game Design Document");
                if (Directory.Exists(destination)) throw new InvalidOperationException("A folder blocks the imported document: " + relative);
                byte[] expected = File.Exists(destination) ? File.ReadAllBytes(destination) : null;
                if (expected != null && !expected.SequenceEqual(bytes) && (File.GetAttributes(destination) & FileAttributes.ReadOnly) != 0)
                    throw new InvalidOperationException("The existing document is read-only. Make it writable before importing: " + relative);
                if (pending.Any(item => string.Equals(item.Relative, relative, StringComparison.OrdinalIgnoreCase) && !item.Bytes.SequenceEqual(bytes)))
                    throw new InvalidOperationException("Selected documents have the same destination: " + relative + ". Rename one before importing.");
                pending.Add(new PendingDocument { Source = source, Relative = relative, Bytes = bytes, Expected = expected });
            }
            string manifestPath = ForgeProjectLayout.SafePath(root, ManifestPath);
            if (Directory.Exists(manifestPath)) throw new InvalidOperationException("A folder blocks " + ManifestPath + ".");
            byte[] expectedManifest = File.Exists(manifestPath) ? File.ReadAllBytes(manifestPath) : null;
            byte[] manifestBytes = expectedManifest;
            if (manifestBytes == null)
            {
                string template = ForgeProjectLayout.SafePath(root, TemplatePath);
                if (!File.Exists(template)) throw new InvalidOperationException("The installed Game Design manifest template is missing. Update the Documentation companion first: " + TemplatePath);
                manifestBytes = File.ReadAllBytes(template);
            }
            var manifest = ReadText(manifestBytes, "The Game Design manifest");
            var section = ReadSection(root, manifest.Text, false);
            var imports = ReadImports(manifest.Text);
            string primary = section.Path;
            if (primarySource != null)
            {
                string source = ValidateSourcePath(primarySource);
                primary = pending.FirstOrDefault(item => string.Equals(item.Source, source, StringComparison.OrdinalIgnoreCase))?.Relative;
                if (primary == null) throw new InvalidOperationException("Choose the primary from the selected documents.");
            }
            if (primary == null) throw new InvalidOperationException("Choose one selected document as the primary game context before importing.");
            string newline = FindNewline(section.Length > 0 ? manifest.Text.Substring(section.Start, section.Length) : manifest.Text);
            var replacements = new List<(Section section, string text)>();
            string primaryBlock = RenderPrimary(primary, newline);
            if (section.Length > 0) replacements.Add((section, primaryBlock));
            string appended = section.Length == 0 ? primaryBlock : "";
            if (registerImports)
            {
                var paths = imports.Paths.Concat(pending.Select(item => item.Relative)).Concat(new[] { primary, section.Path })
                    .Where(path => path != null).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                string block = RenderImports(paths, imports.Length > 0 ? FindNewline(manifest.Text.Substring(imports.Start, imports.Length)) : newline);
                if (imports.Length > 0) replacements.Add((imports, block));
                else appended += (appended.Length > 0 ? newline + newline : "") + block;
            }
            if (appended.Length > 0)
            {
                if (IsInsideFence(manifest.Text, manifest.Text.Length)) throw new InvalidOperationException("Close the manifest's Markdown code fence before importing.");
                appended = (manifest.Text.EndsWith("\n", StringComparison.Ordinal) || manifest.Text.EndsWith("\r", StringComparison.Ordinal) ? newline : newline + newline) + appended + newline;
                replacements.Add((new Section { Start = manifest.Text.Length }, appended));
            }
            // Descending edits retain the original offsets and exact bytes outside owned sections.
            byte[] updatedManifest = manifestBytes;
            foreach (var replacement in replacements.OrderByDescending(item => item.section.Start))
                updatedManifest = ReadText(updatedManifest, "The Game Design manifest").Replace(replacement.section.Start, replacement.section.Length, replacement.text);
            bool changeManifest = expectedManifest == null || !updatedManifest.SequenceEqual(expectedManifest);
            if (changeManifest && expectedManifest != null && (File.GetAttributes(manifestPath) & FileAttributes.ReadOnly) != 0)
                throw new InvalidOperationException("The Game Design manifest is read-only. Make it writable before importing: " + ManifestPath);

            string[] overwritePaths = pending.Where(item => item.Expected != null && item.NeedsWrite).Select(item => item.Relative)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            if (overwritePaths.Length > 0)
            {
                if (confirmOverwrite == null)
                    throw new InvalidOperationException("Existing documents differ: " + string.Join(", ", overwritePaths) + ". Rename the selected files or explicitly confirm replacement in Build Forge.");
                // The complete batch and manifest are valid before asking. Cancellation performs no writes.
                if (!confirmOverwrite(overwritePaths)) return null;
            }

            var changed = new List<string>();
            try
            {
                // The warning yields control to the user: reject all drift before beginning this batch.
                foreach (var item in pending)
                {
                    ValidateSourcePath(item.Source);
                    if (!File.ReadAllBytes(item.Source).SequenceEqual(item.Bytes)) throw new InvalidOperationException("A selected document changed during import. Try importing it again.");
                    ValidateDocumentPath(root, item.Relative);
                    RequireExpectedFile(root, item.Relative, item.Expected);
                    if (item.Expected != null && item.NeedsWrite && (File.GetAttributes(ForgeProjectLayout.SafePath(root, item.Relative)) & FileAttributes.ReadOnly) != 0)
                        throw new InvalidOperationException("The existing document became read-only: " + item.Relative);
                }
                RequireExpectedFile(root, ManifestPath, expectedManifest);
                if (changeManifest && expectedManifest != null && (File.GetAttributes(ForgeProjectLayout.SafePath(root, ManifestPath)) & FileAttributes.ReadOnly) != 0)
                    throw new InvalidOperationException("The Game Design manifest became read-only. Make it writable before importing.");
                EnsureDirectory(root, "Docs");
                EnsureDirectory(root, DesignFolder);
                foreach (var item in pending.GroupBy(item => item.Relative, StringComparer.OrdinalIgnoreCase).Select(group => group.First()))
                {
                    ValidateSourcePath(item.Source);
                    if (!File.ReadAllBytes(item.Source).SequenceEqual(item.Bytes)) throw new InvalidOperationException("A selected document changed during import. Try importing it again.");
                    ValidateDocumentPath(root, item.Relative);
                    if (item.NeedsWrite)
                    {
                        AtomicWrite(root, item.Relative, item.Bytes, item.Expected);
                        changed.Add(item.Relative + (item.Expected == null ? " (copied)" : " (overwritten)"));
                    }
                }
                foreach (var item in pending)
                    if (!File.ReadAllBytes(ValidateDocumentPath(root, item.Relative)).SequenceEqual(item.Bytes))
                        throw new InvalidOperationException("An imported document changed before registration. Try importing it again.");
                if (changeManifest) AtomicWrite(root, ManifestPath, updatedManifest, expectedManifest);
                if (!File.ReadAllBytes(ForgeProjectLayout.SafePath(root, ManifestPath)).SequenceEqual(updatedManifest))
                    throw new InvalidOperationException("The Game Design manifest changed before import completed. Recheck its routing before trying again.");
                return pending.Select(item => item.Relative).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException("Game Design import failed. " + (changed.Count > 0
                    ? "These changes remain without rollback; registration did not complete: " + string.Join(", ", changed) + ". " : "No documents were changed. Any newly created folders remain. ") + exception.Message, exception);
            }
        }

        private static void RequireExpectedFile(string root, string relative, byte[] expected)
        {
            CheckAbsolutePath(root);
            string path = ForgeProjectLayout.SafePath(root, relative);
            bool matches = !Directory.Exists(path) && (expected == null ? !File.Exists(path) : File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(expected));
            if (!matches) throw new InvalidOperationException("The file changed while import was being confirmed: " + relative + ". Its current content was preserved. Review the files and try again.");
        }

        /// <summary>Reads only registered paths, including legacy primary-only manifests. Does not enumerate design files.</summary>
        internal static string[] GetDocumentPaths(string root)
        {
            root = ValidateRoot(root);
            string path = ForgeProjectLayout.SafePath(root, ManifestPath);
            if (!File.Exists(path)) return Array.Empty<string>();
            string text = ReadText(File.ReadAllBytes(path), "The Game Design manifest").Text;
            string primary = ReadSection(root, text, false).Path;
            return ReadImports(text).Paths.Concat(new[] { primary }).Where(item => item != null)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(item => item, StringComparer.Ordinal).ToArray();
        }

        /// <summary>Revalidates one registered document before opening it or selecting it as primary.</summary>
        internal static string ResolveDocument(string root, string relative)
        {
            root = ValidateRoot(root);
            if (!GetDocumentPaths(root).Contains(relative, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("This document is no longer registered. Recheck the document list.");
            string path = ValidateDocumentPath(root, relative);
            if (!File.Exists(path)) throw new InvalidOperationException("Missing document: " + relative + ". Restore it or import the original file again.");
            ReadText(File.ReadAllBytes(path), "The Game Design Document");
            return path;
        }

        private static Section ReadImports(string text)
        {
            var imports = FindBlock(text, "GEURTS-GDD-IMPORTS", ImportsBegin, ImportsEnd);
            if (imports.Length == 0) return imports;
            foreach (var other in new[] { FindBlock(text, "GEURTS-GDD-MANIFEST", IndexBegin, IndexEnd), FindBlock(text, "GEURTS-GDD-PRIMARY", PrimaryBegin, PrimaryEnd) })
                if (other.Length > 0 && imports.Start < other.Start + other.Length && imports.Start + imports.Length > other.Start)
                    throw new InvalidOperationException("Imported documents must be outside the primary section and managed index.");
            string block = NormalizeNewlines(text.Substring(imports.Start, imports.Length));
            imports.Paths = Regex.Matches(block, @"(?m)^- `([^`\r\n]+)`$").Cast<Match>().Select(match => match.Groups[1].Value).ToArray();
            foreach (string path in imports.Paths) ValidateDocumentReference(path);
            if (imports.Paths.Length == 0 || imports.Paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != imports.Paths.Length || block != RenderImports(imports.Paths, "\n"))
                throw new InvalidOperationException("The imported-document section is modified or ambiguous. Preserve manual notes outside its markers and resolve the section before importing.");
            return imports;
        }

        private static string RenderImports(string[] paths, string newline) => string.Join(newline, new[]
        {
            ImportsBegin, "## Imported Game Design Documents", "",
            "These selected documents supplement the primary game context. Import does not assign design authority or classification.", "",
            string.Join(newline, paths.Select(path => "- `" + path + "`")), ImportsEnd
        });

        /// <summary>Checks only the exact manifest and selected document; it never scans or changes project content.</summary>
        internal static bool TryGetPrimary(string root, out string relativePath, out string detail)
        {
            relativePath = null;
            try
            {
                root = ValidateRoot(root);
                string manifestPath = ForgeProjectLayout.SafePath(root, ManifestPath);
                if (Directory.Exists(manifestPath)) throw new InvalidOperationException("A folder blocks " + ManifestPath + ".");
                if (!File.Exists(manifestPath))
                {
                    detail = "No primary Game Design Document is configured. Import a Markdown (.md) document.";
                    return false;
                }
                // Expose only a structurally valid, safe relative reference before checking file state.
                // Status observers must keep watching a hidden, linked or missing source for later repair.
                string manifestText = ReadText(File.ReadAllBytes(manifestPath), "The Game Design manifest").Text;
                var section = ReadSection(root, manifestText, false);
                relativePath = section.Path;
                ReadImports(manifestText);
                if (relativePath == null)
                {
                    detail = "No primary Game Design Document is configured. Import a Markdown (.md) document.";
                    return false;
                }
                string document = ValidateDocumentPath(root, relativePath);
                if (!File.Exists(document))
                {
                    detail = "The primary Game Design Document is missing: " + relativePath + ". Restore it or import another document.";
                    return false;
                }
                ReadText(File.ReadAllBytes(document), "The primary Game Design Document");
                detail = "Primary game context: " + relativePath;
                return true;
            }
            catch (Exception exception)
            {
                detail = "Game Design Document needs attention: " + exception.Message;
                return false;
            }
        }

        private static string ValidateRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root)) throw new InvalidOperationException("Select a valid absolute Unity project root.");
            root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            CheckAbsolutePath(root);
            foreach (string folder in new[] { "Assets", "Packages", "ProjectSettings" })
                if (!Directory.Exists(ForgeProjectLayout.SafePath(root, folder)))
                    throw new InvalidOperationException("Build Forge needs a Unity project containing Assets, Packages and ProjectSettings: " + root);
            return root;
        }

        private static string ValidateSourcePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new InvalidOperationException("Select an existing Markdown (.md) Game Design Document.");
            string full = Path.GetFullPath(path);
            CheckAbsolutePath(full);
            ValidateFileName(Path.GetFileName(full));
            if (full.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(segment => (string.Equals(segment, "GeurtsGameForgeCommandments", StringComparison.OrdinalIgnoreCase) || string.Equals(segment, "GeurtsGameForgeDocumentation", StringComparison.OrdinalIgnoreCase))))
                throw new InvalidOperationException("Select a project-authored document outside GeurtsGameForgeCommandments; that folder contains replaceable technical guidance.");
            if (!File.Exists(full)) throw new InvalidOperationException("The selected Game Design Document does not exist: " + full);
            CheckVisible(full);
            return full;
        }

        private static string ValidateDocumentPath(string root, string relative)
        {
            ValidateDocumentReference(relative);
            string path = ForgeProjectLayout.SafePath(root, relative);
            string current = root;
            foreach (string part in relative.Split('/'))
            {
                current = Path.Combine(current, part);
                CheckVisible(current);
            }
            return path;
        }

        // This lexical check is deliberately independent of disk state. Full containment, link and
        // visibility checks still run in ValidateDocumentPath before reading or importing a document.
        private static void ValidateDocumentReference(string relative)
        {
            if (relative == null || !relative.StartsWith(DesignFolder + "/", StringComparison.Ordinal) ||
                relative.Contains('\\') || relative.IndexOf('`') >= 0 || relative.Any(char.IsControl) ||
                relative.Split('/').Any(part => string.IsNullOrWhiteSpace(part) || part == "." || part == ".." ||
                    part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal) ||
                    part.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|', '\0' }) >= 0))
                throw new InvalidOperationException("The primary document must use an unambiguous project-relative Markdown path inside Docs/GameDesign/.");
            ValidateFileName(Path.GetFileName(relative));
        }

        private static void ValidateFileName(string name)
        {
            if (!string.Equals(Path.GetExtension(name), ".md", StringComparison.OrdinalIgnoreCase) || name.IndexOf('`') >= 0 || name.Any(char.IsControl))
                throw new InvalidOperationException("Import a Markdown (.md) text document with a filename that has no backticks or control characters.");
            if (string.Equals(name, "GameDesignManifest.md", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("GameDesignManifest.md is the routing index and cannot be imported as a Game Design Document.");
            if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\.", RegexOptions.IgnoreCase))
                throw new InvalidOperationException("The selected filename is reserved by Windows. Rename it before importing.");
        }

        private static bool IsWithin(string path, string folder) => path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private static void CheckVisible(string path)
        {
            if (Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal))
                throw new InvalidOperationException("Game Design documents must be visible to documentation tools. Rename the hidden file or folder: " + path);
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.Hidden) != 0)
                    throw new InvalidOperationException("Game Design documents must be visible to documentation tools. Unhide the file or folder: " + path);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }

        private static void CheckAbsolutePath(string path)
        {
            for (string current = path; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
            {
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidOperationException("Build Forge cannot follow a linked file or folder: " + current);
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
        }

        private static void EnsureDirectory(string root, string relative)
        {
            CheckAbsolutePath(root);
            string path = ForgeProjectLayout.SafePath(root, relative);
            if (File.Exists(path)) throw new InvalidOperationException("A file blocks the Game Design folder: " + relative);
            Directory.CreateDirectory(path);
        }

        // Preserve bytes outside our own section, including BOM and mixed newline conventions.
        private sealed class TextFile
        {
            internal byte[] Bytes;
            internal Encoding Encoding;
            internal int Preamble;
            internal string Text;
            internal byte[] Replace(int start, int length, string replacement)
            {
                int prefix = Preamble + Encoding.GetByteCount(Text.Substring(0, start));
                int suffix = prefix + Encoding.GetByteCount(Text.Substring(start, length));
                byte[] insert = Encoding.GetBytes(replacement);
                var result = new byte[prefix + insert.Length + Bytes.Length - suffix];
                Buffer.BlockCopy(Bytes, 0, result, 0, prefix);
                Buffer.BlockCopy(insert, 0, result, prefix, insert.Length);
                Buffer.BlockCopy(Bytes, suffix, result, prefix + insert.Length, Bytes.Length - suffix);
                return result;
            }
        }

        private static TextFile ReadText(byte[] bytes, string label)
        {
            if (bytes.Length >= 4 && ((bytes[0] == 0xff && bytes[1] == 0xfe && bytes[2] == 0 && bytes[3] == 0) ||
                (bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 0xfe && bytes[3] == 0xff)))
                throw new InvalidOperationException(label + " uses unsupported UTF-32. Save it as UTF-8 or BOM-marked UTF-16.");
            Encoding encoding = new UTF8Encoding(false, true);
            int preamble = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf) preamble = 3;
            else if (bytes.Length >= 2 && bytes[0] == 0xff && bytes[1] == 0xfe) { encoding = new UnicodeEncoding(false, true, true); preamble = 2; }
            else if (bytes.Length >= 2 && bytes[0] == 0xfe && bytes[1] == 0xff) { encoding = new UnicodeEncoding(true, true, true); preamble = 2; }
            string text;
            try { text = encoding.GetString(bytes, preamble, bytes.Length - preamble); }
            catch (DecoderFallbackException exception) { throw new InvalidOperationException(label + " is not valid UTF-8 or BOM-marked UTF-16 text.", exception); }
            if (string.IsNullOrWhiteSpace(text) || text.Any(character => char.IsControl(character) && character != '\r' && character != '\n' && character != '\t'))
                throw new InvalidOperationException(label + " must contain readable Markdown text, with no binary control characters.");
            return new TextFile { Bytes = bytes, Encoding = encoding, Preamble = preamble, Text = text };
        }

        private sealed class Section
        {
            internal int Start;
            internal int Length;
            internal string Path;
            internal string[] Paths = Array.Empty<string>();
        }

        private static Section ReadSection(string root, string text, bool checkDocument = true)
        {
            var index = FindBlock(text, "GEURTS-GDD-MANIFEST", IndexBegin, IndexEnd);
            var primary = FindBlock(text, "GEURTS-GDD-PRIMARY", PrimaryBegin, PrimaryEnd);
            if (primary.Length == 0)
            {
                if (text.Contains(PrimaryLabel)) throw new InvalidOperationException("The manifest has an unmanaged primary-document declaration. Resolve it before importing.");
                if (IsInsideFence(text, text.Length)) throw new InvalidOperationException("Close the manifest's Markdown code fence before importing a primary Game Design Document.");
                return primary;
            }
            if (index.Length > 0 && primary.Start < index.Start + index.Length && primary.Start + primary.Length > index.Start)
                throw new InvalidOperationException("The primary Game Design section must be outside the managed document index.");
            string block = text.Substring(primary.Start, primary.Length);
            var match = Regex.Match(block, @"(?:\A|\r\n|\n|\r)\*\*Primary document:\*\* `([^`\r\n]+)`(?=\r\n|\n|\r|\z)");
            if (!match.Success) throw new InvalidOperationException("The primary Game Design section has no valid primary-document path.");
            primary.Path = match.Groups[1].Value;
            ValidateDocumentReference(primary.Path);
            if ((NormalizeNewlines(block) != RenderPrimary(primary.Path, "\n") &&
                 NormalizeNewlines(block) != RenderPrimary(primary.Path, "\n").Replace("GeurtsGameForgeCommandments/", "GeurtsGameForgeDocumentation/")) ||
                text.Remove(primary.Start, primary.Length).Contains(PrimaryLabel))
                throw new InvalidOperationException("The primary Game Design section is modified or ambiguous. Preserve manual notes outside its markers and resolve the section before importing.");
            if (checkDocument) ValidateDocumentPath(root, primary.Path);
            return primary;
        }

        private static Section FindBlock(string text, string token, string begin, string end)
        {
            int occurrences = Regex.Matches(text, Regex.Escape(token), RegexOptions.IgnoreCase).Count;
            if (occurrences == 0) return new Section();
            var matches = Regex.Matches(text, @"(?:\A|(?<=\n)|(?<=\r))" + Regex.Escape(begin) + @"(?:\r\n|\n|\r)[\s\S]*?(?<=\n|\r)" + Regex.Escape(end) + @"(?=\r\n|\n|\r|\z)");
            if (occurrences != 2 || matches.Count != 1)
                throw new InvalidOperationException("The manifest contains malformed, duplicate or unsupported " + token + " markers. Resolve them before importing.");
            var match = matches[0];
            if (IsInsideFence(text, match.Index)) throw new InvalidOperationException("Game Design routing markers cannot appear inside a Markdown code fence.");
            return new Section { Start = match.Index, Length = match.Length };
        }

        private static bool IsInsideFence(string text, int position)
        {
            char fence = '\0';
            int size = 0;
            foreach (string line in NormalizeNewlines(text.Substring(0, position)).Split('\n'))
            {
                var match = Regex.Match(line, @"^ {0,3}(`{3,}|~{3,})");
                if (!match.Success) continue;
                string marker = match.Groups[1].Value;
                if (fence == '\0') { fence = marker[0]; size = marker.Length; }
                else if (marker[0] == fence && marker.Length >= size && string.IsNullOrWhiteSpace(line.Substring(match.Length))) fence = '\0';
            }
            return fence != '\0';
        }

        private static string RenderPrimary(string path, string newline) => string.Join(newline, new[]
        {
            PrimaryBegin, "## Primary Game Design Document", "", PrimaryLabel + path + "`", "",
            "This document is the primary source of context about the game.",
            "Technical design and implementation guidance remains authoritative in `GeurtsGameForgeCommandments/`, entered through `AI_READ_FIRST.md` and its manifest.",
            PrimaryEnd
        });

        private static string NormalizeNewlines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');
        private static string FindNewline(string text) => Regex.Match(text, "\\r\\n|\\n|\\r") is Match match && match.Success ? match.Value : "\n";

        // An adjacent-volume staging file enables atomic promotion. No backup or rollback is performed.
        private static void AtomicWrite(string root, string relative, byte[] bytes, byte[] expected)
        {
            string temporaryRelative = ".geurts-gdd-import-" + Guid.NewGuid().ToString("N") + ".tmp";
            string temporary = ForgeProjectLayout.SafePath(root, temporaryRelative);
            bool created = false;
            try
            {
                CheckAbsolutePath(root);
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    output.Write(bytes, 0, bytes.Length);
                    output.Flush(true);
                }
                CheckAbsolutePath(root);
                temporary = ForgeProjectLayout.SafePath(root, temporaryRelative);
                string destination = ForgeProjectLayout.SafePath(root, relative);
                if (expected == null)
                {
                    if (File.Exists(destination) || Directory.Exists(destination)) throw new InvalidOperationException("A file or folder appeared during import: " + relative + ". Its content was preserved.");
                    File.Move(temporary, destination);
                }
                else
                {
                    // Disallow in-place writers during the final byte check and replacement on Windows.
                    using (var current = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                    {
                        var actual = new byte[current.Length];
                        int read = 0;
                        while (read < actual.Length)
                        {
                            int count = current.Read(actual, read, actual.Length - read);
                            if (count == 0) break;
                            read += count;
                        }
                        if (read != actual.Length || !actual.SequenceEqual(expected))
                            throw new InvalidOperationException("The file changed during import: " + relative + ". Its current content was preserved; try again.");
                        ForgeProjectLayout.SafePath(root, relative);
                        File.Replace(temporary, destination, null);
                    }
                }
                created = false;
            }
            finally
            {
                if (created)
                {
                    // A changed path is not permission to delete a file outside the validated project.
                    try { CheckAbsolutePath(root); File.Delete(ForgeProjectLayout.SafePath(root, temporaryRelative)); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (InvalidOperationException) { }
                }
            }
        }
    }
}
