// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Checks compatible local documentation readiness independently of Codex routes and project-authored game design.</summary>
    public sealed class LocalFoundationTests
    {
        private string _root, _content;
        /// <summary>Prepares a disposable fixture so these checks preserve the active project.</summary>
        [SetUp] public void Setup()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "..", CommandmentsIntegration.ManagedContentDirectory));
            if (!Directory.Exists(source)) Assert.Ignore("Run against the isolated compatible local Commandments fixture.");
            _root = Path.Combine(Path.GetTempPath(), "ForgeFoundation-" + Guid.NewGuid().ToString("N"));
            _content = Path.Combine(_root, CommandmentsIntegration.ManagedContentDirectory); Directory.CreateDirectory(_content);
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(_content, file.Substring(source.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(target)); File.Copy(file, target);
            }
        }
        /// <summary>Removes the test-owned copy of Commandments after each case.</summary>
        [TearDown] public void Cleanup() { if (_root != null && Directory.Exists(_root)) Directory.Delete(_root, true); }
        /// <summary>Asserts compatible Local Foundation Does Not Require Copilot Routes Guide Or Game Design using isolated fixture state.</summary>
        [Test] public void CompatibleLocalFoundationDoesNotRequireCopilotRoutesGuideOrGameDesign()
        {
            var result = CommandmentsIntegration.InspectLocalFoundationAt(_root);
            Assert.That(result.Ready, Is.True, result.Reason); Assert.That(result.Version, Is.EqualTo(DocumentationContractReader.LoadAndValidate(_content).PackageVersion));
            Assert.That(Directory.Exists(Path.Combine(_root, ".github")), Is.False);
            Assert.That(File.Exists(Path.Combine(_root, "AGENTS.md")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(_root, "Docs")), Is.False);
        }
        /// <summary>Observes a changed directory spelling on each readiness check and recovers after correction.</summary>
        [Test] public void ConsecutiveInspectionsObserveCurrentDirectoryCase()
        {
            string assets = Path.Combine(_root, "Assets");
            string expected = Path.Combine(assets, "_Project");
            string intermediate = Path.Combine(assets, "FoundationRename");
            string mismatched = Path.Combine(assets, "_project");
            Directory.CreateDirectory(expected);
            var initial = CommandmentsIntegration.InspectLocalFoundationAt(_root);
            Assert.That(initial.Ready, Is.True, initial.Reason);

            Directory.Move(expected, intermediate);
            Directory.Move(intermediate, mismatched);
            var changed = CommandmentsIntegration.InspectLocalFoundationAt(_root);
            Assert.That(changed.Ready, Is.False);
            Assert.That(changed.Reason, Does.Contain("Existing path differs only in case"));

            Directory.Move(mismatched, intermediate);
            Directory.Move(intermediate, expected);
            var restored = CommandmentsIntegration.InspectLocalFoundationAt(_root);
            Assert.That(restored.Ready, Is.True, restored.Reason);
        }
        /// <summary>Verifies missing Setup Contract Is Actionable And Inspection Writes Nothing.</summary>
        [Test] public void MissingSetupContractIsActionableAndInspectionWritesNothing()
        {
            File.Delete(Path.Combine(_content, "GeurtsTechniques/GeurtsForgeSetupContract.json"));
            string[] before = Directory.GetFiles(_root, "*", SearchOption.AllDirectories);
            var result = CommandmentsIntegration.InspectLocalFoundationAt(_root);
            Assert.That(result.Ready, Is.False); Assert.That(result.Reason, Does.Contain("Commandments"));
            Assert.That(Directory.GetFiles(_root, "*", SearchOption.AllDirectories), Is.EquivalentTo(before));
        }
        /// <summary>Verifies incompatible Api And Malformed Bootstrap Delegation Are Rejected.</summary>
        [Test] public void IncompatibleApiAndMalformedBootstrapDelegationAreRejected()
        {
            string contract = Path.Combine(_content, "GeurtsTechniques/GeurtsForgeSetupContract.json"); string original = File.ReadAllText(contract);
            File.WriteAllText(contract, System.Text.RegularExpressions.Regex.Replace(original, @"(""minimumEditorApiVersion""\s*:\s*"")[^""]+", match => match.Groups[1].Value + "2.0.0")); Assert.That(CommandmentsIntegration.InspectLocalFoundationAt(_root).Ready, Is.False);
            File.WriteAllText(contract, original);
            string folder = Path.Combine(_content, "GeurtsTechniques/GeurtsFolderStructureDefinition.json");
            File.WriteAllText(folder, File.ReadAllText(folder).Replace("god-bootstrap", "untrusted-owner"));
            Assert.That(CommandmentsIntegration.InspectLocalFoundationAt(_root).Ready, Is.False);
        }
        /// <summary>Rejects a new-cohort contract that names another compatibility owner without changing the fixture.</summary>
        [Test] public void WrongCompatibilityOwnerRejectsTheNewSetupContract()
        {
            string contract = Path.Combine(_content, "GeurtsTechniques/GeurtsForgeSetupContract.json");
            string original = File.ReadAllText(contract);
            if (!original.Contains("compatibilityOwner")) Assert.Ignore("This regression requires the new0.68 setup contract.");
            File.WriteAllText(contract, original.Replace("com.geurts.gameforge.compatibility", "com.other.compatibility"));
            string before = File.ReadAllText(contract);
            Assert.That(CommandmentsIntegration.InspectLocalFoundationAt(_root).Ready, Is.False);
            Assert.That(File.ReadAllText(contract), Is.EqualTo(before));
        }
        /// <summary>Checks empty and exact-limit files, fresh caller ownership and full-byte equality at the supported bound.</summary>
        [Test] public void ExactByteReadPreservesEmptyAndMaximumLengthSnapshots()
        {
            const string relative = "snapshot.bin";
            string path = Path.Combine(_content, relative);
            File.WriteAllBytes(path, Array.Empty<byte>());
            Assert.That(CommandmentsIntegration.ReadLocalBytes(_root, relative), Is.Empty);

            var expected = new byte[4 * 1024 * 1024];
            new System.Random(701).NextBytes(expected);
            File.WriteAllBytes(path, expected);
            byte[] read = CommandmentsIntegration.ReadLocalBytes(_root, relative);
            Assert.That(read.Length, Is.EqualTo(expected.Length));
            Assert.That(read.SequenceEqual(expected), Is.True);
            read[read.Length - 1] ^= 1;
            Assert.That(CommandmentsIntegration.ReadLocalBytes(_root, relative).SequenceEqual(expected), Is.True);
        }

        /// <summary>Rejects directory, traversal and oversized inputs while preserving BOM and line breaks for regular files.</summary>
        [Test] public void ExactByteReadPreservesBomAndRejectsTraversalAndOversize()
        {
            string relative = "bounded-read.txt"; byte[] expected = { 0xef, 0xbb, 0xbf, 65, 13, 10 };
            File.WriteAllBytes(Path.Combine(_content, relative), expected);
            Assert.That(CommandmentsIntegration.ReadLocalBytes(_root, relative), Is.EqualTo(expected));
            Assert.Throws<InvalidDataException>(() => CommandmentsIntegration.ReadLocalBytes(_root, "../outside.txt"));
            Assert.Throws<FileNotFoundException>(() => CommandmentsIntegration.ReadLocalBytes(_root, "missing.txt"));
            Assert.Throws<IOException>(() => CommandmentsIntegration.ReadLocalBytes(_root, "GeurtsTechniques"));
            using (var file = File.Create(Path.Combine(_content, relative))) file.SetLength(4 * 1024 * 1024 + 1);
            Assert.Throws<InvalidDataException>(() => CommandmentsIntegration.ReadLocalBytes(_root, relative));
        }
    }
}
