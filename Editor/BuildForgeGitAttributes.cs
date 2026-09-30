// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Installs the documentation-owned FMOD attributes by preserving existing bytes and appending only.</summary>
    internal static class BuildForgeGitAttributes
    {
        internal const string TechniquePath = "GeurtsTechniques/GeurtsGitAttributesTechnique.md";
        internal const string DocumentationPath = "GeurtsGameForgeDocumentation/" + TechniquePath;
        private const string TemplateVersion = "1.0.1";
        private const string PayloadHash = "d051cf466ba5bffc055905a79ae76f93a60e27a3dbb8fcd16b968bb80c3e3d2d";
        private static readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);

        internal static bool Complete(string root, out string detail)
        {
            string payload = ReadPayload(root);
            string target = Target(root);
            if (!File.Exists(target))
            {
                detail = "Install the FMOD LF rules in the project-root .gitattributes. Existing attributes are preserved.";
                return false;
            }
            bool complete = HasFinalRules(Decode(File.ReadAllBytes(target)), payload);
            detail = complete ? "The final .gitattributes rules preserve LF for FMOD bundles and Info.plist files." :
                "Add the FMOD LF rules after existing attributes. Earlier rules and comments will be preserved.";
            return complete;
        }

        internal static string Install(string root)
        {
            string payload = ReadPayload(root);
            string target = Target(root);
            byte[] before = File.Exists(target) ? File.ReadAllBytes(target) : null;
            string existing = before == null ? "" : Decode(before);
            if (HasFinalRules(existing, payload)) return "FMOD .gitattributes rules are already verified; no file was changed.";

            // Keep existing encoding/BOM/newlines byte-for-byte. New files use the Windows authoring convention.
            string newline = existing.Contains("\r\n") ? "\r\n" : existing.Contains("\n") ? "\n" : "\r\n";
            string separator = existing.Length > 0 && !existing.EndsWith("\n", StringComparison.Ordinal) &&
                !existing.EndsWith("\r", StringComparison.Ordinal) ? newline : "";
            byte[] addition = _utf8.GetBytes(separator + payload.Replace("\n", newline));
            Target(root); // Recheck containment and links immediately before opening the exact target.
            using (var stream = new FileStream(target, before == null ? FileMode.CreateNew : FileMode.Open,
                FileAccess.ReadWrite, FileShare.Read))
            {
                if (before != null)
                {
                    if (stream.Length != before.Length) throw ChangedTarget();
                    byte[] current = new byte[before.Length];
                    int read = 0;
                    while (read < current.Length)
                    {
                        int count = stream.Read(current, read, current.Length - read);
                        if (count == 0) throw ChangedTarget();
                        read += count;
                    }
                    if (!current.SequenceEqual(before)) throw ChangedTarget();
                }
                stream.Seek(0, SeekOrigin.End);
                stream.Write(addition, 0, addition.Length);
                stream.Flush();
            }
            if (!Complete(root, out string detail)) throw new IOException(detail);
            return before == null ? "Created and verified FMOD .gitattributes rules." :
                "Added and verified FMOD .gitattributes rules; all existing bytes were preserved.";
        }

        private static IOException ChangedTarget() => new IOException(".gitattributes changed during setup. Recheck and try again; it was preserved.");

        private static string Target(string root)
        {
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException("The Unity project root is missing.");
            string target = ForgeProjectLayout.SafePath(root, ".gitattributes");
            if (Directory.Exists(target)) throw new IOException("A folder occupies .gitattributes. Move it before installing the file.");
            return target;
        }

        private static string Decode(byte[] bytes)
        {
            int offset = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
            try
            {
                string text = _utf8.GetString(bytes, offset, bytes.Length - offset);
                if (text.Contains('\0')) throw new DecoderFallbackException();
                return text;
            }
            catch (DecoderFallbackException error)
            {
                throw new InvalidOperationException("The attributes file or template must be valid UTF-8 text. Review its encoding; existing content was preserved.", error);
            }
        }

        private static bool HasFinalRules(string text, string payload)
        {
            string[] rules = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
                .Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith("#", StringComparison.Ordinal)).ToArray();
            string[] expected = payload.TrimEnd('\n').Split('\n');
            return rules.Length >= expected.Length && rules.Skip(rules.Length - expected.Length).SequenceEqual(expected);
        }

        private static string ReadPayload(string root)
        {
            string path = ForgeProjectLayout.SafePath(root, DocumentationPath);
            if (!File.Exists(path)) throw new InvalidOperationException("Update Geurts Game Forge Documentation to 0.28.1 or later to install the FMOD .gitattributes template.");
            string text = Decode(File.ReadAllBytes(path)).Replace("\r\n", "\n").Replace('\r', '\n');
            var match = Regex.Match(text, "(?ms)^<!-- GEURTS-GITATTRIBUTES-BEGIN version=\"(?<Version>[0-9]+\\.[0-9]+\\.[0-9]+)\" target=\"\\.gitattributes\" sha256=\"(?<Hash>[0-9a-f]{64})\" -->\\n```gitattributes\\n(?<Payload>.*?)^```\\n<!-- GEURTS-GITATTRIBUTES-END -->\\n?\\z");
            string manifestPath = ForgeProjectLayout.SafePath(root, "GeurtsGameForgeDocumentation/GeurtsTechniqueManifest.md");
            string manifest = File.Exists(manifestPath) ? Decode(File.ReadAllBytes(manifestPath)).Replace("\r\n", "\n") : "";
            bool versionsMatch = Regex.IsMatch(text, "(?m)^\\*\\*Version:\\*\\* " + Regex.Escape(TemplateVersion) + "$") &&
                Regex.IsMatch(manifest, "(?m)^\\| `" + Regex.Escape(TechniquePath) + "` \\| " + Regex.Escape(TemplateVersion) + " \\|");
            string payload = match.Groups["Payload"].Value;
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(_utf8.GetBytes(payload))).Replace("-", "").ToLowerInvariant();
            if (!match.Success || !versionsMatch || match.Groups["Version"].Value != TemplateVersion ||
                match.Groups["Hash"].Value != PayloadHash || hash != PayloadHash ||
                Regex.Matches(text, "GEURTS-GITATTRIBUTES-BEGIN").Count != 1 || Regex.Matches(text, "GEURTS-GITATTRIBUTES-END").Count != 1)
                throw new InvalidOperationException("The installed FMOD .gitattributes template is invalid or unsupported. Update Documentation; existing attributes were preserved.");
            return payload;
        }
    }
}
