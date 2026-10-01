// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;

namespace Geurts.GameForge.God.Tests
{
    public sealed class BuildForgeGameDesignTests
    {
        private const string TemplatePath = "GeurtsGameForgeCommandments/Tools/AIAgentInstructionTemplates/GameDesign/GameDesignManifest.md";
        private const string PrimaryBegin = "<!-- GEURTS-GDD-PRIMARY-BEGIN version=\"1.0.0\" -->";
        private const string PrimaryEnd = "<!-- GEURTS-GDD-PRIMARY-END -->";
        private const string IndexBegin = "<!-- GEURTS-GDD-MANIFEST-BEGIN version=\"0.7.0\" -->";
        private const string IndexEnd = "<!-- GEURTS-GDD-MANIFEST-END -->";
        private const string Template = "# Project Game Design Manifest\n\n" + IndexBegin + "\n| ID | Path | Purpose | Status | Version | Authority | Tags | SHA256 |\n|---|---|---|---|---|---|---|---|\n" + IndexEnd + "\n\n## Project Notes\nKeep this manual note.\n";
        private string _fixture;
        private string _root;
        private string _source;

        /// <summary>Creates a complete isolated project and an external input; no real project content is used.</summary>
        [SetUp]
        public void SetUp()
        {
            _fixture = Path.Combine(Path.GetTempPath(), "ForgeGameDesignTests-" + Guid.NewGuid().ToString("N"));
            _root = Path.Combine(_fixture, "Project");
            foreach (string folder in new[] { "Assets", "Packages", "ProjectSettings" }) Directory.CreateDirectory(Path.Combine(_root, folder));
            WriteProject(TemplatePath, Encoding.UTF8.GetBytes(Template));
            _source = Path.Combine(_fixture, "The Game.md");
            File.WriteAllText(_source, "# The game\n\nPlayer-authored design: café, 世界, 🌲.\n", new UTF8Encoding(false));
        }

        /// <summary>Removes only this test's explicitly constructed temporary fixture.</summary>
        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_fixture)) Directory.Delete(_fixture, true);
        }

        /// <summary>Existing primary sections remain supported without rewriting user-owned design content.</summary>
        [Test]
        public void LegacyDocumentationPrimarySectionRemainsReadableWithoutMutation()
        {
            string relative = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, _source)[0];
            string manifest = ProjectPath(BuildForgeGameDesign.ManifestPath);
            File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("GeurtsGameForgeCommandments/", "GeurtsGameForgeDocumentation/"), new UTF8Encoding(false));
            byte[] original = File.ReadAllBytes(manifest);
            DateTime stamp = File.GetLastWriteTimeUtc(manifest);
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string primary, out _), Is.True);
            Assert.That(primary, Is.EqualTo(relative));
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(original));
            Assert.That(File.GetLastWriteTimeUtc(manifest), Is.EqualTo(stamp));
        }

        /// <summary>Cancellation preserves the entire batch, including new files and manifest routing.</summary>
        [Test]
        public void CancellingOverwriteLeavesEntireBatchUnchanged()
        {
            string relative = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, _source)[0];
            byte[] original = File.ReadAllBytes(ProjectPath(relative));
            byte[] manifest = File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath));
            File.WriteAllText(_source, "# New version");
            string extra = Path.Combine(_fixture, "Extra.md");
            File.WriteAllText(extra, "# Extra");
            int prompts = 0;
            Assert.That(BuildForgeGameDesign.ImportDocuments(_root, new[] { extra, _source }, null, paths =>
            {
                prompts++;
                Assert.That(paths, Is.EqualTo(new[] { relative }));
                return false;
            }), Is.Null);
            Assert.That(prompts, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(ProjectPath(relative)), Is.EqualTo(original));
            Assert.That(File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.EqualTo(manifest));
            Assert.That(File.Exists(ProjectPath("Docs/GameDesign/Extra.md")), Is.False);
            Assert.That(Directory.GetFiles(_root, ".geurts-gdd-import-*"), Is.Empty);
        }

        /// <summary>One approval replaces only differing destinations and retains the primary, source bytes and manifest notes.</summary>
        [Test]
        public void ConfirmedOverwriteReplacesExactBytesAndSkipsIdenticalFiles()
        {
            string relative = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, _source)[0];
            byte[] manifest = File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath));
            byte[] updated = Encode(new UnicodeEncoding(false, true), "# Updated design 世界\r\n");
            File.WriteAllBytes(_source, updated);
            int prompts = 0;
            BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, _source }, null, paths => { prompts++; Assert.That(paths, Is.EqualTo(new[] { relative })); return true; });
            Assert.That(prompts, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(ProjectPath(relative)), Is.EqualTo(updated));
            Assert.That(File.ReadAllBytes(_source), Is.EqualTo(updated));
            Assert.That(File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.EqualTo(manifest));
            BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, null, paths => { Assert.Fail("Identical bytes must not prompt."); return false; });
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string primary, out _), Is.True);
            Assert.That(primary, Is.EqualTo(relative));
        }

        /// <summary>Approval never authorizes overwriting an edit that arrived while the dialog was open.</summary>
        [TestCase("source")]
        [TestCase("destination")]
        [TestCase("manifest")]
        [TestCase("new-destination")]
        public void ChangesDuringWarningAbortBeforeAnyBatchWrite(string changed)
        {
            string relative = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, _source)[0];
            byte[] original = File.ReadAllBytes(ProjectPath(relative));
            File.WriteAllText(_source, "# Selected update");
            string extra = Path.Combine(_fixture, "Extra.md");
            File.WriteAllText(extra, "# Extra");
            string changedPath = changed == "source" ? _source : changed == "destination" ? ProjectPath(relative) :
                changed == "manifest" ? ProjectPath(BuildForgeGameDesign.ManifestPath) : ProjectPath("Docs/GameDesign/Extra.md");
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { extra, _source }, null, paths =>
            {
                File.WriteAllText(changedPath, "# Concurrent edit");
                return true;
            }));
            Assert.That(File.ReadAllText(changedPath), Is.EqualTo("# Concurrent edit"));
            if (changed != "destination") Assert.That(File.ReadAllBytes(ProjectPath(relative)), Is.EqualTo(original));
            if (changed != "new-destination") Assert.That(File.Exists(ProjectPath("Docs/GameDesign/Extra.md")), Is.False);
        }

        /// <summary>Read-only changes during the warning abort before any document is replaced or added.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ReadOnlyChangeDuringWarningPreventsBatchWrites(bool manifest)
        {
            string relative = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, _source)[0];
            byte[] original = File.ReadAllBytes(ProjectPath(relative));
            File.WriteAllText(_source, "# Update");
            string extra = Path.Combine(_fixture, "Extra.md");
            File.WriteAllText(extra, "# New document requiring manifest update");
            string changedPath = ProjectPath(manifest ? BuildForgeGameDesign.ManifestPath : relative);
            try
            {
                Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, extra }, null, paths =>
                { File.SetAttributes(changedPath, FileAttributes.ReadOnly); return true; }));
                Assert.That(File.ReadAllBytes(ProjectPath(relative)), Is.EqualTo(original));
                Assert.That(File.Exists(ProjectPath("Docs/GameDesign/Extra.md")), Is.False);
            }
            finally { File.SetAttributes(changedPath, FileAttributes.Normal); }
        }

        /// <summary>Invalid selected content and ambiguous filenames fail before offering destructive confirmation.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void InvalidBatchNeverAsksForOverwrite(bool collision)
        {
            BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, _source);
            File.WriteAllText(_source, "# Update");
            string other = Path.Combine(_fixture, "Other", collision ? Path.GetFileName(_source) : "Invalid.md");
            Directory.CreateDirectory(Path.GetDirectoryName(other));
            File.WriteAllBytes(other, collision ? Encoding.UTF8.GetBytes("# Different selection") : new byte[] { 0, 255 });
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, other }, null, paths =>
            { Assert.Fail("An invalid batch cannot reach confirmation."); return true; }));
        }

        /// <summary>A late write failure reports the exact earlier overwrites retained without falsely promising rollback.</summary>
        [Test]
        public void PartialOverwriteReportsFilesAlreadyChanged()
        {
            string other = Path.Combine(_fixture, "Supporting.md");
            File.WriteAllText(other, "# Original supporting");
            string[] paths = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, other }, _source);
            byte[] manifest = File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath));
            File.WriteAllText(_source, "# Updated primary");
            File.WriteAllText(other, "# Updated supporting");
            using (var locked = new FileStream(ProjectPath(paths[1]), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var error = Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, other }, null, targets => true));
                Assert.That(error.Message, Does.Contain(paths[0] + " (overwritten)"));
                Assert.That(error.Message, Does.Contain("without rollback"));
                Assert.That(File.ReadAllText(ProjectPath(paths[0])), Is.EqualTo("# Updated primary"));
                Assert.That(File.ReadAllText(ProjectPath(paths[1])), Is.EqualTo("# Original supporting"));
                Assert.That(File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.EqualTo(manifest));
            }
        }

        /// <summary>Registers a batch and retains all earlier selections across additions, explicit primary changes and reload-style reads.</summary>
        [Test]
        public void MultipleImportsKeepPrimaryAndRemainDiscoverable()
        {
            string other = Path.Combine(_fixture, "Supporting.md");
            File.WriteAllText(other, "# Supporting design");
            var batch = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, other }, _source);
            Assert.That(batch.Length, Is.EqualTo(2));
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string first, out _), Is.True);
            Assert.That(first, Is.EqualTo(batch[0]));
            string third = Path.Combine(_fixture, "Third.md");
            File.WriteAllText(third, "# More design");
            BuildForgeGameDesign.ImportDocuments(_root, new[] { third });
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string retained, out _), Is.True);
            Assert.That(retained, Is.EqualTo(first));
            BuildForgeGameDesign.ImportDocuments(_root, new[] { ProjectPath(batch[1]) }, ProjectPath(batch[1]));
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string switched, out _), Is.True);
            Assert.That(switched, Is.EqualTo(batch[1]));
            Assert.That(BuildForgeGameDesign.GetDocumentPaths(_root), Is.EquivalentTo(new[] { batch[0], batch[1], "Docs/GameDesign/Third.md" }));
            Assert.That(File.ReadAllBytes(ProjectPath(batch[0])), Is.EqualTo(File.ReadAllBytes(_source)));
        }

        /// <summary>Requires an explicit initial primary and rejects any collision before copying any selected file.</summary>
        [Test]
        public void BatchPreflightRejectsAmbiguityWithoutPartialImports()
        {
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }));
            Assert.That(Directory.Exists(ProjectPath("Docs")), Is.False);
            string conflict = Path.Combine(_fixture, "Other", Path.GetFileName(_source));
            Directory.CreateDirectory(Path.GetDirectoryName(conflict));
            File.WriteAllText(conflict, "# Different document");
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, conflict }, _source));
            Assert.That(Directory.Exists(ProjectPath("Docs")), Is.False);
            string invalid = Path.Combine(_fixture, "Invalid.md");
            File.WriteAllBytes(invalid, new byte[] { 0, 255, 0 });
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, invalid }, _source));
            Assert.That(Directory.Exists(ProjectPath("Docs")), Is.False);
        }

        /// <summary>Preserves previous primary-only registrations, encodings, user notes and the existing managed table.</summary>
        [TestCase("utf8")]
        [TestCase("utf8bom")]
        [TestCase("utf16le")]
        [TestCase("utf16be")]
        public void BatchRegistrationPreservesLegacyManifestAndIsIdempotent(string format)
        {
            Encoding encoding = GetEncoding(format);
            WriteProject(BuildForgeGameDesign.ManifestPath, Encode(encoding, Template));
            string first = BuildForgeGameDesign.Import(_root, _source);
            byte[] original = File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath));
            string second = Path.Combine(_fixture, "Extra.md");
            File.WriteAllText(second, "# More");
            BuildForgeGameDesign.ImportDocuments(_root, new[] { second, second });
            string manifest = ProjectPath(BuildForgeGameDesign.ManifestPath);
            byte[] updated = File.ReadAllBytes(manifest);
            Assert.That(updated.Take(original.Length).ToArray(), Is.EqualTo(original));
            Assert.That(BuildForgeGameDesign.GetDocumentPaths(_root), Is.EquivalentTo(new[] { first, "Docs/GameDesign/Extra.md" }));
            var timestamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(manifest, timestamp);
            BuildForgeGameDesign.ImportDocuments(_root, new[] { second });
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(updated));
            Assert.That(File.GetLastWriteTimeUtc(manifest), Is.EqualTo(timestamp));
        }

        /// <summary>Missing supporting files remain visible and cannot be opened; repairing one does not change the primary.</summary>
        [Test]
        public void MissingSupportingDocumentCanBeRestoredWithoutRetargetingPrimary()
        {
            string other = Path.Combine(_fixture, "Supporting.md");
            File.WriteAllText(other, "# Supporting");
            string[] paths = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, other }, _source);
            File.Delete(ProjectPath(paths[1]));
            Assert.That(BuildForgeGameDesign.GetDocumentPaths(_root), Does.Contain(paths[1]));
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ResolveDocument(_root, paths[1]));
            BuildForgeGameDesign.ImportDocuments(_root, new[] { other });
            Assert.That(BuildForgeGameDesign.ResolveDocument(_root, paths[1]), Is.EqualTo(ProjectPath(paths[1])));
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string primary, out _), Is.True);
            Assert.That(primary, Is.EqualTo(paths[0]));
        }

        /// <summary>A missing or hidden previous primary remains listed but does not prevent an explicit choice of a valid replacement.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ExplicitPrimarySelectionRepairsUnavailablePrimary(bool hidden)
        {
            string other = Path.Combine(_fixture, "Supporting.md");
            File.WriteAllText(other, "# Supporting");
            string[] paths = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source, other }, _source);
            if (hidden) File.SetAttributes(ProjectPath(paths[0]), FileAttributes.Hidden);
            else File.Delete(ProjectPath(paths[0]));
            try
            {
                BuildForgeGameDesign.ImportDocuments(_root, new[] { ProjectPath(paths[1]) }, ProjectPath(paths[1]));
                Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string primary, out _), Is.True);
                Assert.That(primary, Is.EqualTo(paths[1]));
                Assert.That(BuildForgeGameDesign.GetDocumentPaths(_root), Does.Contain(paths[0]));
            }
            finally { if (hidden) File.SetAttributes(ProjectPath(paths[0]), FileAttributes.Normal); }
        }

        /// <summary>Malformed, nested, future and duplicated import sections fail closed without touching any existing bytes.</summary>
        [TestCase("duplicate")]
        [TestCase("future")]
        [TestCase("notes")]
        [TestCase("nested")]
        [TestCase("traversal")]
        public void AmbiguousImportedRoutingIsPreserved(string corruption)
        {
            string relative = BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }, _source)[0];
            string path = ProjectPath(BuildForgeGameDesign.ManifestPath);
            string text = File.ReadAllText(path);
            int start = text.IndexOf("<!-- GEURTS-GDD-IMPORTS-BEGIN", StringComparison.Ordinal);
            string imports = text.Substring(start);
            if (corruption == "duplicate") text += imports;
            if (corruption == "future") text = text.Replace("GEURTS-GDD-IMPORTS-BEGIN version=\"1.0.0\"", "GEURTS-GDD-IMPORTS-BEGIN version=\"9.0.0\"");
            if (corruption == "notes") text = text.Replace("## Imported Game Design Documents", "## Imported Game Design Documents\nPreserve my note");
            if (corruption == "nested") text = text.Substring(0, start).Replace(IndexEnd, imports + IndexEnd);
            if (corruption == "traversal") text = text.Replace("- `" + relative + "`", "- `Docs/GameDesign/../../outside.md`");
            File.WriteAllText(path, text);
            byte[] original = File.ReadAllBytes(path);
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.ImportDocuments(_root, new[] { _source }));
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.GetDocumentPaths(_root));
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out _, out _), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
        }

        /// <summary>Copies exact bytes, creates only the needed scaffold and retains technical documentation untouched.</summary>
        [Test]
        public void ImportCopiesBytesAndRegistersPrimaryWithoutChangingDocumentation()
        {
            byte[] original = File.ReadAllBytes(_source);
            byte[] template = File.ReadAllBytes(ProjectPath(TemplatePath));
            string result = BuildForgeGameDesign.Import(_root, _source);
            Assert.That(result, Is.EqualTo("Docs/GameDesign/The Game.md"));
            Assert.That(File.ReadAllBytes(ProjectPath(result)), Is.EqualTo(original));
            Assert.That(File.ReadAllBytes(_source), Is.EqualTo(original));
            Assert.That(File.ReadAllBytes(ProjectPath(TemplatePath)), Is.EqualTo(template));
            string manifest = File.ReadAllText(ProjectPath(BuildForgeGameDesign.ManifestPath));
            Assert.That(manifest, Does.StartWith(Template));
            Assert.That(manifest, Does.Contain("**Primary document:** `" + result + "`"));
            Assert.That(manifest, Does.Contain("primary source of context about the game"));
            Assert.That(manifest, Does.Contain("Technical design and implementation guidance remains authoritative in `GeurtsGameForgeCommandments/`"));
            Assert.That(manifest.IndexOf(PrimaryBegin, StringComparison.Ordinal), Is.GreaterThan(manifest.IndexOf(IndexEnd, StringComparison.Ordinal)));
            Assert.That(File.Exists(ProjectPath("Docs/GameDesign/README.md")), Is.False);
            Assert.That(Directory.GetFiles(_root, ".geurts-gdd-import-*"), Is.Empty);
        }

        /// <summary>Repeated import and selection of the imported copy have no write or timestamp churn.</summary>
        [Test]
        public void ReimportAndExistingCopyAreIdempotent()
        {
            string relative = BuildForgeGameDesign.Import(_root, _source);
            string manifest = ProjectPath(BuildForgeGameDesign.ManifestPath);
            byte[] before = File.ReadAllBytes(manifest);
            var timestamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(manifest, timestamp);
            File.SetLastWriteTimeUtc(ProjectPath(relative), timestamp);
            Assert.That(BuildForgeGameDesign.Import(_root, _source), Is.EqualTo(relative));
            Assert.That(BuildForgeGameDesign.Import(_root, ProjectPath(relative)), Is.EqualTo(relative));
            Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(before));
            Assert.That(File.GetLastWriteTimeUtc(manifest), Is.EqualTo(timestamp));
            Assert.That(File.GetLastWriteTimeUtc(ProjectPath(relative)), Is.EqualTo(timestamp));
        }

        /// <summary>Registers an existing nested design document in place rather than flattening or copying it.</summary>
        [Test]
        public void ExistingNestedDocumentIsReusedInPlace()
        {
            const string nested = "Docs/GameDesign/Narrative/世界.md";
            WriteProject(nested, File.ReadAllBytes(_source));
            Assert.That(BuildForgeGameDesign.Import(_root, ProjectPath(nested)), Is.EqualTo(nested));
            Assert.That(File.Exists(ProjectPath("Docs/GameDesign/世界.md")), Is.False);
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string path, out _), Is.True);
            Assert.That(path, Is.EqualTo(nested));
        }

        /// <summary>Preserves manifest encoding, raw surrounding content and newline conventions when switching primary.</summary>
        [TestCase("utf8", "\n")]
        [TestCase("utf8bom", "\r\n")]
        [TestCase("utf16le", "\r\n")]
        [TestCase("utf16be", "\n")]
        [TestCase("utf8", "\r")]
        public void SwitchingPreservesEncodingNewlinesAndAllUnownedBytes(string format, string newline)
        {
            Encoding encoding = GetEncoding(format);
            string original = ("# Résumé 世界 🌲\n\n" + Template).Replace("\n", newline);
            WriteProject(BuildForgeGameDesign.ManifestPath, Encode(encoding, original));
            string first = BuildForgeGameDesign.Import(_root, _source);
            string manifestPath = ProjectPath(BuildForgeGameDesign.ManifestPath);
            string firstText = File.ReadAllText(manifestPath) + "\r\nManual suffix — preserve these mixed newlines.\n";
            File.WriteAllBytes(manifestPath, Encode(encoding, firstText));
            string secondSource = Path.Combine(_fixture, "新しい設計.md");
            File.WriteAllBytes(secondSource, Encode(encoding, "# 新しい設計 🌲" + newline));
            string second = BuildForgeGameDesign.Import(_root, secondSource);
            Assert.That(File.ReadAllBytes(manifestPath), Is.EqualTo(Encode(encoding, firstText.Replace("`" + first + "`", "`" + second + "`"))));
            Assert.That(File.ReadAllBytes(ProjectPath(second)), Is.EqualTo(File.ReadAllBytes(secondSource)));
            Assert.That(File.Exists(ProjectPath(first)), Is.True, "Switching primary must retain the earlier document.");
            Assert.That(File.ReadAllText(manifestPath), Does.StartWith(original));
        }

        /// <summary>Checks missing, configured, removed and restored state without writing or scanning unrelated documents.</summary>
        [Test]
        public void StatusTracksMissingAndRestoredDocumentWithoutMutation()
        {
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string initial, out string missing), Is.False);
            Assert.That(initial, Is.Null);
            Assert.That(missing, Does.Contain("Import a Markdown"));
            Assert.That(Directory.Exists(ProjectPath("Docs")), Is.False);
            string relative = BuildForgeGameDesign.Import(_root, _source);
            byte[] manifest = File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath));
            WriteProject("Docs/GameDesign/Unrelated.md", new byte[] { 0, 255, 0 });
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string imported, out _), Is.True);
            Assert.That(imported, Is.EqualTo(relative));
            File.Delete(ProjectPath(relative));
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out string removed, out string detail), Is.False);
            Assert.That(removed, Is.EqualTo(relative));
            Assert.That(detail, Does.Contain("missing"));
            File.WriteAllBytes(ProjectPath(relative), File.ReadAllBytes(_source));
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out _, out _), Is.True);
            Assert.That(File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.EqualTo(manifest));
        }

        /// <summary>A filename collision preserves the existing content and all manifest bytes.</summary>
        [Test]
        public void DifferentExistingDocumentIsNeverOverwritten()
        {
            WriteProject("Docs/GameDesign/The Game.md", Encoding.UTF8.GetBytes("# Earlier design\n"));
            WriteProject(BuildForgeGameDesign.ManifestPath, Encoding.UTF8.GetBytes(Template));
            var error = Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, _source));
            Assert.That(error.Message, Does.Contain("Rename"));
            Assert.That(File.ReadAllText(ProjectPath("Docs/GameDesign/The Game.md")), Is.EqualTo("# Earlier design\n"));
            Assert.That(File.ReadAllText(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.EqualTo(Template));
        }

        /// <summary>Rejects unsupported files, missing sources, unusable text and missing scaffold dependencies before creating Docs.</summary>
        [TestCase("extension")]
        [TestCase("missing")]
        [TestCase("manifest")]
        [TestCase("empty")]
        [TestCase("whitespace")]
        [TestCase("binary")]
        [TestCase("invalidUtf8")]
        [TestCase("invalidUtf16")]
        [TestCase("utf32")]
        [TestCase("missingTemplate")]
        [TestCase("documentationSource")]
        [TestCase("backtick")]
        [TestCase("dotFile")]
        public void InvalidImportFailsBeforeProjectMutation(string reason)
        {
            switch (reason)
            {
                case "extension": _source = NewSource("Design.txt", Encoding.UTF8.GetBytes("Design")); break;
                case "missing": File.Delete(_source); break;
                case "manifest": _source = NewSource("GameDesignManifest.md", Encoding.UTF8.GetBytes("# Index")); break;
                case "empty": File.WriteAllBytes(_source, Array.Empty<byte>()); break;
                case "whitespace": File.WriteAllText(_source, " \t\r\n"); break;
                case "binary": File.WriteAllBytes(_source, new byte[] { 65, 0, 66 }); break;
                case "invalidUtf8": File.WriteAllBytes(_source, new byte[] { 0xc3, 0x28 }); break;
                case "invalidUtf16": File.WriteAllBytes(_source, new byte[] { 0xff, 0xfe, 0x00, 0xd8 }); break;
                case "utf32": File.WriteAllBytes(_source, Encode(new UTF32Encoding(false, true, true), "# Design")); break;
                case "missingTemplate": File.Delete(ProjectPath(TemplatePath)); break;
                case "documentationSource": _source = ProjectPath(TemplatePath); break;
                case "backtick": _source = NewSource("Game`Design.md", Encoding.UTF8.GetBytes("# Design")); break;
                case "dotFile": _source = NewSource(".GameDesign.md", Encoding.UTF8.GetBytes("# Design")); break;
            }
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, _source));
            Assert.That(Directory.Exists(ProjectPath("Docs")), Is.False);
        }

        /// <summary>Existing manifests are sufficient without a scaffold template.</summary>
        [Test]
        public void ExistingManifestDoesNotRequireTemplate()
        {
            WriteProject(BuildForgeGameDesign.ManifestPath, Encoding.UTF8.GetBytes(Template));
            File.Delete(ProjectPath(TemplatePath));
            Assert.That(BuildForgeGameDesign.Import(_root, _source), Is.EqualTo("Docs/GameDesign/The Game.md"));
        }

        /// <summary>Hidden documents and hidden project directories cannot become primary context.</summary>
        [Test]
        public void HiddenFilesAndNestedDirectoriesAreRejected()
        {
            const string nested = "Docs/GameDesign/.Hidden/Design.md";
            WriteProject(nested, Encoding.UTF8.GetBytes("# Hidden design"));
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, ProjectPath(nested)));
            Assert.That(File.Exists(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.False);
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            File.SetAttributes(_source, File.GetAttributes(_source) | FileAttributes.Hidden);
            try
            {
                Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, _source));
                Assert.That(File.Exists(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.False);
            }
            finally { File.SetAttributes(_source, FileAttributes.Normal); }
        }

        /// <summary>Refuses structurally invalid, unknown, ambiguous or embedded primary sections without altering existing content.</summary>
        [TestCase("future")]
        [TestCase("duplicate")]
        [TestCase("unclosed")]
        [TestCase("modified")]
        [TestCase("unmanaged")]
        [TestCase("insideIndex")]
        [TestCase("fenced")]
        [TestCase("traversal")]
        [TestCase("technicalPath")]
        [TestCase("inlineIndexEnd")]
        [TestCase("futureIndex")]
        [TestCase("unclosedFence")]
        public void AmbiguousManifestIsPreservedAndRejectsNewImport(string reason)
        {
            string first = BuildForgeGameDesign.Import(_root, _source);
            string manifestPath = ProjectPath(BuildForgeGameDesign.ManifestPath);
            string original = File.ReadAllText(manifestPath);
            int begin = original.IndexOf(PrimaryBegin, StringComparison.Ordinal);
            int length = original.IndexOf(PrimaryEnd, StringComparison.Ordinal) + PrimaryEnd.Length - begin;
            string block = original.Substring(begin, length);
            string malformed = original;
            switch (reason)
            {
                case "future": malformed = original.Replace(PrimaryBegin, PrimaryBegin.Replace("1.0.0", "2.0.0")); break;
                case "duplicate": malformed = original + "\n" + block; break;
                case "unclosed": malformed = original.Replace(PrimaryEnd, ""); break;
                case "modified": malformed = original.Replace("This document is", "This altered document is"); break;
                case "unmanaged": malformed = original + "\n**Primary document:** `Docs/GameDesign/Other.md`\n"; break;
                case "insideIndex": malformed = Template.Replace(IndexEnd, block + "\n" + IndexEnd); break;
                case "fenced": malformed = Template + "\n```markdown\n" + block + "\n```\n"; break;
                case "traversal": malformed = original.Replace(first, "Docs/GameDesign/../../Outside.md"); break;
                case "technicalPath": malformed = original.Replace(first, "GeurtsGameForgeCommandments/README.md"); break;
                case "inlineIndexEnd": malformed = original.Replace(IndexEnd, "Invalid inline close " + IndexEnd); break;
                case "futureIndex": malformed = original.Replace(IndexBegin, IndexBegin.Replace("0.7.0", "9.0.0")); break;
                case "unclosedFence": malformed = Template + "\n```markdown\nUnclosed code\n"; break;
            }
            File.WriteAllText(manifestPath, malformed, new UTF8Encoding(true));
            byte[] before = File.ReadAllBytes(manifestPath);
            string next = NewSource("Second.md", Encoding.UTF8.GetBytes("# Second\n"));
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, next));
            Assert.That(File.ReadAllBytes(manifestPath), Is.EqualTo(before));
            Assert.That(File.Exists(ProjectPath("Docs/GameDesign/Second.md")), Is.False);
            Assert.That(BuildForgeGameDesign.TryGetPrimary(_root, out _, out string detail), Is.False);
            Assert.That(detail, Does.Contain("attention"));
        }

        /// <summary>Unsupported manifest encodings fail safely even though the source document itself is valid.</summary>
        [TestCase("invalid")]
        [TestCase("utf32")]
        public void UnreadableManifestIsNeverRewritten(string reason)
        {
            byte[] bytes = reason == "invalid" ? new byte[] { 0xc3, 0x28 } : Encode(new UTF32Encoding(true, true), Template);
            WriteProject(BuildForgeGameDesign.ManifestPath, bytes);
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, _source));
            Assert.That(File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.EqualTo(bytes));
            Assert.That(File.Exists(ProjectPath("Docs/GameDesign/The Game.md")), Is.False);
        }

        /// <summary>Files occupying required directories or the manifest path are preserved.</summary>
        [TestCase("Docs")]
        [TestCase("Docs/GameDesign")]
        [TestCase("Docs/GameDesign/The Game.md")]
        [TestCase("Docs/GameDesign/GameDesignManifest.md")]
        public void BlockingPathsArePreserved(string relative)
        {
            bool directory = relative.EndsWith(".md", StringComparison.Ordinal);
            if (directory) Directory.CreateDirectory(ProjectPath(relative));
            else WriteProject(relative, Encoding.UTF8.GetBytes("keep"));
            Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, _source));
            if (directory) Assert.That(Directory.Exists(ProjectPath(relative)), Is.True);
            else Assert.That(File.ReadAllText(ProjectPath(relative)), Is.EqualTo("keep"));
        }

        /// <summary>Checks the expected raw bytes immediately before promotion and preserves a concurrently edited manifest.</summary>
        [Test]
        public void AtomicPromotionRejectsConcurrentManifestEdits()
        {
            byte[] expected = Encoding.UTF8.GetBytes(Template);
            byte[] current = Encoding.UTF8.GetBytes(Template + "\nConcurrent user edit\n");
            WriteProject(BuildForgeGameDesign.ManifestPath, current);
            var method = typeof(BuildForgeGameDesign).GetMethod("AtomicWrite", BindingFlags.Static | BindingFlags.NonPublic);
            var exception = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, new object[]
                { _root, BuildForgeGameDesign.ManifestPath, Encoding.UTF8.GetBytes("replacement"), expected }));
            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(File.ReadAllBytes(ProjectPath(BuildForgeGameDesign.ManifestPath)), Is.EqualTo(current));
            Assert.That(Directory.GetFiles(_root, ".geurts-gdd-import-*"), Is.Empty);
        }

        /// <summary>Rejects linked source files and design folders before following them.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ReparsePointsCannotRedirectImport(bool directory)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) Assert.Ignore("Windows reparse-point coverage requires Windows.");
            string link = directory ? ProjectPath("Docs/GameDesign") : Path.Combine(_fixture, "Linked.md");
            string target = directory ? Path.Combine(_fixture, "LinkedDesignTarget") : _source;
            if (directory)
            {
                Directory.CreateDirectory(ProjectPath("Docs"));
                Directory.CreateDirectory(target);
            }
            if (!CreateSymbolicLink(link, target, (directory ? 1 : 0) | 2)) Assert.Ignore("This Windows host does not permit symbolic-link creation (error " + Marshal.GetLastWin32Error() + ").");
            try
            {
                var error = Assert.Throws<InvalidOperationException>(() => BuildForgeGameDesign.Import(_root, directory ? _source : link));
                Assert.That(error.Message, Does.Contain("linked"));
                if (directory) Assert.That(Directory.GetFileSystemEntries(target), Is.Empty);
            }
            finally
            {
                if (directory) Directory.Delete(link);
                else File.Delete(link);
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateSymbolicLinkW")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool CreateSymbolicLink(string link, string target, int flags);

        private string ProjectPath(string relative) => Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar));

        private void WriteProject(string relative, byte[] bytes)
        {
            string path = ProjectPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
        }

        private string NewSource(string name, byte[] bytes)
        {
            string path = Path.Combine(_fixture, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private static Encoding GetEncoding(string format)
        {
            switch (format)
            {
                case "utf8bom": return new UTF8Encoding(true, true);
                case "utf16le": return new UnicodeEncoding(false, true, true);
                case "utf16be": return new UnicodeEncoding(true, true, true);
                default: return new UTF8Encoding(false, true);
            }
        }

        private static byte[] Encode(Encoding encoding, string text) => encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();
    }
}
