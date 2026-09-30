// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    public sealed class BuildForgeGitAttributesTests
    {
        private const string Rules = "Assets/Plugins/FMOD/**/*.bundle text eol=lf\nAssets/Plugins/FMOD/**/Info.plist text eol=lf\n";
        private string _root;
        private string Target => Path.Combine(_root, ".gitattributes");
        private string Template => Path.Combine(_root, BuildForgeGitAttributes.DocumentationPath);

        /// <summary>Copies the installed documentation into a uniquely owned temporary project.</summary>
        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "GeurtsAttributesTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.GetDirectoryName(Template));
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            File.Copy(Path.Combine(project, BuildForgeGitAttributes.DocumentationPath), Template);
            File.Copy(Path.Combine(project, "GeurtsGameForgeDocumentation/GeurtsTechniqueManifest.md"),
                Path.Combine(_root, "GeurtsGameForgeDocumentation/GeurtsTechniqueManifest.md"));
        }

        /// <summary>Removes only this fixture and clears its temporary read-only flag.</summary>
        [TearDown]
        public void TearDown()
        {
            if (File.Exists(Target)) File.SetAttributes(Target, FileAttributes.Normal);
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        /// <summary>Checks first installation and a no-write repeat with a stable timestamp.</summary>
        [Test]
        public void CreatesOnlyTheApprovedRulesAndRerunsWithoutWriting()
        {
            Assert.That(BuildForgeGitAttributes.Complete(_root, out _), Is.False);
            Assert.That(File.Exists(Target), Is.False, "Verification is read-only.");
            BuildForgeGitAttributes.Install(_root);
            Assert.That(File.ReadAllBytes(Target), Is.EqualTo(new UTF8Encoding(false).GetBytes(Rules.Replace("\n", "\r\n"))));
            Assert.That(BuildForgeGitAttributes.Complete(_root, out _), Is.True);
            DateTime stamp = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(Target, stamp);
            BuildForgeGitAttributes.Install(_root);
            Assert.That(File.GetLastWriteTimeUtc(Target), Is.EqualTo(stamp));
        }

        /// <summary>Checks byte preservation for existing attributes, BOMs, comments and newline styles.</summary>
        [TestCase("", false)]
        [TestCase("* text=auto eol=crlf\r\n# Keep this comment\r\n", false)]
        [TestCase("*.png filter=lfs diff=lfs merge=lfs -text\n", true)]
        [TestCase("# User rule without final newline", false)]
        public void AppendingPreservesTheExactOriginalBytePrefix(string contents, bool bom)
        {
            byte[] original = (bom ? Encoding.UTF8.GetPreamble() : Array.Empty<byte>()).Concat(Encoding.UTF8.GetBytes(contents)).ToArray();
            File.WriteAllBytes(Target, original);
            string untouched = Path.Combine(_root, "User.asset");
            File.WriteAllBytes(untouched, new byte[] { 0, 1, 2, 255 });
            BuildForgeGitAttributes.Install(_root);
            byte[] after = File.ReadAllBytes(Target);
            Assert.That(after.Take(original.Length), Is.EqualTo(original));
            Assert.That(BuildForgeGitAttributes.Complete(_root, out _), Is.True);
            BuildForgeGitAttributes.Install(_root);
            Assert.That(File.ReadAllBytes(Target), Is.EqualTo(after), "Repeat install cannot duplicate the rules.");
            Assert.That(File.ReadAllBytes(untouched), Is.EqualTo(new byte[] { 0, 1, 2, 255 }));
        }

        /// <summary>Checks that the appended FMOD pair supersedes a later blanket CRLF rule.</summary>
        [Test]
        public void LaterBroadOverrideRequiresAFinalPair()
        {
            string earlier = Rules + "* text=auto eol=crlf\n";
            File.WriteAllText(Target, earlier, new UTF8Encoding(false));
            Assert.That(BuildForgeGitAttributes.Complete(_root, out _), Is.False);
            BuildForgeGitAttributes.Install(_root);
            Assert.That(File.ReadAllText(Target), Is.EqualTo(earlier + Rules));
            Assert.That(BuildForgeGitAttributes.Complete(_root, out _), Is.True);
        }

        /// <summary>Checks that trailing comments do not cause duplicate installation.</summary>
        [Test]
        public void CommentsAfterApprovedRulesAreCompleteAndPreserved()
        {
            string contents = Rules + "\n# User note\n";
            File.WriteAllText(Target, contents, new UTF8Encoding(false));
            BuildForgeGitAttributes.Install(_root);
            Assert.That(File.ReadAllText(Target), Is.EqualTo(contents));
        }

        /// <summary>Checks that invalid source metadata or payload never changes the target.</summary>
        [TestCase("missing")]
        [TestCase("payload")]
        [TestCase("marker")]
        [TestCase("manifest")]
        [TestCase("duplicate")]
        public void InvalidDocumentationCannotModifyOrCreateTheTarget(string failure)
        {
            if (failure == "missing") File.Delete(Template);
            else if (failure == "manifest") File.WriteAllText(Path.Combine(_root, "GeurtsGameForgeDocumentation/GeurtsTechniqueManifest.md"), "Invalid manifest");
            else
            {
                string text = File.ReadAllText(Template);
                if (failure == "payload") text = text.Replace("text eol=lf", "text eol=crlf");
                if (failure == "marker") text = text.Replace("target=\".gitattributes\"", "target=\"Xgitattributes\"");
                if (failure == "duplicate") text = "<!-- GEURTS-GITATTRIBUTES-BEGIN -->\n" + text;
                File.WriteAllText(Template, text, new UTF8Encoding(false));
            }
            Assert.That(() => BuildForgeGitAttributes.Install(_root), Throws.InvalidOperationException);
            Assert.That(File.Exists(Target), Is.False);
            File.WriteAllText(Target, "User content", new UTF8Encoding(false));
            byte[] before = File.ReadAllBytes(Target);
            Assert.That(() => BuildForgeGitAttributes.Install(_root), Throws.InvalidOperationException);
            Assert.That(File.ReadAllBytes(Target), Is.EqualTo(before));
        }

        /// <summary>Checks that binary and UTF-16 input remain untouched.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void UnsupportedTargetEncodingIsPreserved(bool utf16)
        {
            byte[] bytes = utf16 ? Encoding.Unicode.GetBytes("User attributes") : new byte[] { 0xff, 0xfe, 0x80 };
            File.WriteAllBytes(Target, bytes);
            Assert.That(() => BuildForgeGitAttributes.Install(_root), Throws.InvalidOperationException);
            Assert.That(File.ReadAllBytes(Target), Is.EqualTo(bytes));
        }

        /// <summary>Checks actionable failure for occupied or read-only targets.</summary>
        [Test]
        public void BlockingDirectoryAndReadOnlyFileArePreserved()
        {
            Directory.CreateDirectory(Target);
            Assert.That(() => BuildForgeGitAttributes.Install(_root), Throws.TypeOf<IOException>());
            Directory.Delete(Target);
            File.WriteAllText(Target, "User attributes");
            File.SetAttributes(Target, FileAttributes.ReadOnly);
            Assert.That(() => BuildForgeGitAttributes.Install(_root), Throws.TypeOf<UnauthorizedAccessException>());
            Assert.That(File.ReadAllText(Target), Is.EqualTo("User attributes"));
        }

        /// <summary>Checks shared completion invalidation and repair through real file polling.</summary>
        [UnityTest]
        public IEnumerator RemovingAttributesWithdrawsSharedCompletionAndRestoringRepairsIt()
        {
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero);
            var previousEvaluator = BuildForgeStatus.EvaluateForTests;
            var previousWaiting = BuildForgeStatus.WaitingReasonForTests;
            string previousRoot = BuildForgeStatus.ProjectRootForTests;
            IDisposable observer = null;
            try
            {
                BuildForgeGitAttributes.Install(_root);
                BuildForgeStatus.ProjectRootForTests = _root;
                BuildForgeStatus.WaitingReasonForTests = () => null;
                BuildForgeStatus.EvaluateForTests = () => Enumerable.Range(0, BuildForgeStatus.StepCount)
                    .Select(index => index == BuildForgeStatus.GitAttributesStep
                        ? new BuildForgeStepStatus("FMOD .gitattributes", BuildForgeGitAttributes.Complete(_root, out string detail), detail)
                        : new BuildForgeStepStatus("Fixture", true, "Verified")).ToArray();
                observer = BuildForgeStatus.Subscribe(() => { });
                BuildForgeStatus.Tick();
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
                File.Delete(Target);
                double deadline = UnityEditor.EditorApplication.timeSinceStartup + 8;
                while (BuildForgeStatus.IsComplete && UnityEditor.EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(BuildForgeStatus.IsComplete, Is.False);
                Assert.That(BuildForgeStatus.NextStep, Is.EqualTo(BuildForgeStatus.GitAttributesStep));
                BuildForgeGitAttributes.Install(_root);
                deadline = UnityEditor.EditorApplication.timeSinceStartup + 8;
                while (!BuildForgeStatus.IsComplete && UnityEditor.EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(BuildForgeStatus.IsComplete, Is.True);
            }
            finally
            {
                observer?.Dispose();
                BuildForgeStatus.ProjectRootForTests = previousRoot;
                BuildForgeStatus.EvaluateForTests = previousEvaluator;
                BuildForgeStatus.WaitingReasonForTests = previousWaiting;
            }
        }
    }
}
