// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Verifies project-scoped module preferences, inactive actions and independently visible blocked outcomes.</summary>
    public sealed class DocumentationModuleTests
    {
        private bool _hadPreference, _original;
        /// <summary>Retains this disposable project's previous preference and enables the fixture module.</summary>
        [SetUp]
        public void SetUp()
        {
            _hadPreference = EditorPrefs.HasKey(DocumentationModule.PreferenceKey);
            _original = DocumentationIntegration.ModuleEnabled;
            DocumentationModule.SetEnabled(true);
        }
        /// <summary>Restores only the fixture project's previous module preference.</summary>
        [TearDown]
        public void TearDown()
        {
            if (_hadPreference) DocumentationModule.SetEnabled(_original);
            else EditorPrefs.DeleteKey(DocumentationModule.PreferenceKey);
        }
        /// <summary>Checks project-specific keys and passive enablement without dispatching content work.</summary>
        [Test]
        public void PreferenceIsProjectSpecificAndEnablingStartsNoWork()
        {
            Assert.That(DocumentationModule.KeyForProject("C:/Forge/One"), Is.Not.EqualTo(DocumentationModule.KeyForProject("C:/Forge/Two")));
            DocumentationIntegration.SetModuleEnabled(false);
            Assert.That(DocumentationIntegration.ModuleEnabled, Is.False);
            Assert.That(EditorPrefs.GetBool(DocumentationModule.PreferenceKey, true), Is.False);
            Assert.That(DocumentationIntegration.StatusMessage, Does.Contain("off"));
            DocumentationIntegration.SetModuleEnabled(true);
            Assert.That(DocumentationIntegration.IsBusy, Is.False);
        }
        /// <summary>Verifies a disabled module performs no check, confirmation, download or project write, and emits no Unity fallback.</summary>
        /// <returns>The task completing the inactive-action checks.</returns>
        [Test]
        public void DisabledModuleDoesNotCheckOrConfirmAnUpdate()
        {
            var original = DocumentationUpdaterController.Service;
            var transport = new CountingTransport();
            int confirmations = 0;
            string root = Path.Combine(Path.GetTempPath(), "GeurtsDocumentationModule-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            DocumentationUpdaterController.Service = new DocumentationUpdateService(root, transport);
            DocumentationUpdaterController.ConfirmForTests = () => { confirmations++; return true; };
            try
            {
                DocumentationIntegration.SetModuleEnabled(false);
                Assert.Throws<InvalidOperationException>(() => DocumentationIntegration.CheckForUpdatesAsync());
                Assert.Throws<InvalidOperationException>(() => DocumentationIntegration.UpdateCommandmentsAutomaticallyAsync(() => true));
                DocumentationIntegration.UpdateDocumentation();
                Assert.That(DocumentationUpdaterController.StatusMessage, Does.Contain("Enable the Commandments module"));
                LogAssert.NoUnexpectedReceived();
                Assert.That(confirmations + transport.Calls, Is.Zero);
                Assert.Throws<InvalidOperationException>(() => BuildForgeIntegration.InstallGitIgnore(root));
                Assert.That(Directory.GetFileSystemEntries(root), Is.Empty);
            }
            finally
            {
                DocumentationUpdaterController.Service = original; DocumentationUpdaterController.ConfirmForTests = null;
                Assert.That(Path.GetFullPath(root).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase), Is.True);
                Directory.Delete(root, true);
            }
        }
        /// <summary>Preserves the module preference while another owner holds an operation guard.</summary>
        [Test]
        public void ConflictingWorkBlocksPreferenceChange()
        {
            using (DocumentationIntegration.RegisterOperationGuard(() => "work in progress"))
                Assert.Throws<InvalidOperationException>(() => DocumentationIntegration.SetModuleEnabled(false));
            Assert.That(DocumentationIntegration.ModuleEnabled, Is.True);
        }
        /// <summary>Counts transport calls for module availability and offline behavior tests.</summary>
        private sealed class CountingTransport : IDocumentationTransport
        {
            internal int Calls;
            /// <summary>Counts an unexpected remote-head request without reading managed targets.</summary>
            /// <param name="token">The caller's cancellation token.</param>
            /// <returns>The injected valid fixture head.</returns>
            public Task<string> ResolveHeadCommitAsync(CancellationToken token) { Calls++; return Task.FromResult(new string('a', 40)); }
            /// <summary>Counts an unexpected source-version request.</summary>
            /// <param name="commit">The resolved source commit.</param>
            /// <param name="token">The caller's cancellation token.</param>
            /// <returns>The injected source display version.</returns>
            public Task<string> ReadVersionAsync(string commit, CancellationToken token) { Calls++; return Task.FromResult("0.35.0"); }
            /// <summary>Rejects any acquisition attempted by the inactive-module fixture.</summary>
            /// <param name="commit">The selected source commit.</param>
            /// <param name="directory">The proposed owned acquisition directory.</param>
            /// <param name="token">The caller's cancellation token.</param>
            /// <param name="progress">The optional acquisition-phase observer.</param>
            /// <returns>No archive; this path must remain unreachable while disabled.</returns>
            public Task<DocumentationDownload> DownloadCommitAsync(string commit, string directory, CancellationToken token, Action<UpdateProgress> progress)
            { Calls++; throw new InvalidOperationException("Disabled module must not download."); }
        }
    }
}
