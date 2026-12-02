// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Editor.Commandments.Tests
{
    /// <summary>Exercises confirmation and exactly-once installation through the public Commandments actions.</summary>
    internal sealed class DocumentationConfirmationTests
    {
        private const BindingFlags _static = BindingFlags.Static | BindingFlags.NonPublic;
        private const BindingFlags _instance = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Exercises the standalone update control, one cancel-default confirmation and one verified replacement.</summary>
        /// <returns>The Editor coroutine advancing the isolated native-control check.</returns>
        [UnityTest]
        public IEnumerator DashboardClickAcceptInstallsOnceAndThenReportsCurrent() => ConfirmDashboardUpdate(false);

        /// <summary>Exercises the embedded update control using the same confirmed replacement lifecycle.</summary>
        /// <returns>The Editor coroutine advancing the isolated native-control check.</returns>
        [UnityTest]
        public IEnumerator EmbeddedDashboardClickAcceptInstallsOnceAndThenReportsCurrent() => ConfirmDashboardUpdate(true);

        /// <summary>Clicks the dashboard update action in a disposable project and tests its confirmation outcome.</summary>
        /// <param name="embedded">Whether to use the embedded dashboard route.</param>
        /// <returns>The sequence of Editor updates needed to observe the confirmation and installation.</returns>
        private IEnumerator ConfirmDashboardUpdate(bool embedded)
        {
            string root = Path.Combine(Path.GetTempPath(), "GeurtsConfirmation-" + Guid.NewGuid().ToString("N"));
            string project = Path.Combine(root, "Project");
            string candidate = Path.Combine(root, "Candidate");
            Directory.CreateDirectory(candidate);
            Directory.CreateDirectory(Path.Combine(project, "Assets"));
            DocumentationUpdateServiceTests.CandidateFixture.Write(candidate, "confirmed documentation", "confirmed route");
            var transport = new ConfirmationTransport(candidate);
            var service = new DocumentationUpdateService(project, transport);
            DocumentationUpdateService originalService = DocumentationUpdaterController.Service;
            Type windowType = typeof(CommandmentsWindow);
            EditorWindow window = null;
            int confirmations = 0;
            bool focusedCancel = false;
            bool confirmedOutsideGui = false;
            try
            {
                DocumentationUpdaterController.Service = service;
                // The controller survives between tests; establish this fixture's status before drawing its action.
                Task initialCheck = DocumentationUpdaterController.CheckForUpdatesAsync(false);
                while (!initialCheck.IsCompleted) yield return null;
                Assert.That(initialCheck.IsFaulted, Is.False);
                DocumentationUpdateConfirmation.OpenedForTests = confirmation =>
                {
                    confirmations++;
                    var rootElement = confirmation.rootVisualElement;
                    Button cancel = rootElement.Q<Button>("cancel-update");
                    Button accept = rootElement.Q<Button>("confirm-update");
                    Assert.That(rootElement.ClassListContains(ForgeEditorTheme.RootClass), Is.True);
                    // Modal creation can invoke the hook before the panel finishes its layout/picking update.
                    // Wait for the actual button to occupy a visible, pickable rectangle before injecting input.
                    double clickDeadline = EditorApplication.timeSinceStartup + 2;
                    IVisualElementScheduledItem pending = null;
                    pending = rootElement.schedule.Execute(() =>
                    {
                        if (confirmation == null) { pending.Pause(); return; }
                        bool ready = accept.worldBound.width > 0 && accept.worldBound.height >= 31 &&
                            rootElement.worldBound.Contains(accept.worldBound.center) && rootElement.panel?.Pick(accept.worldBound.center) == accept;
                        if (!ready && EditorApplication.timeSinceStartup < clickDeadline) return;
                        pending.Pause();
                        Assert.That(ready, Is.True, "The actual confirmation action must be visible and pickable before its input test.");
                        focusedCancel = rootElement.focusController.focusedElement == cancel;
                        Click(accept);
                        Assert.That((bool)typeof(DocumentationUpdateConfirmation).GetField("_confirmed", _instance).GetValue(confirmation), Is.True,
                            "The real button must record acceptance before its modal closes.");
                    }).Every(16);
                    if (confirmation != null) rootElement.schedule.Execute(() =>
                    {
                        if (confirmation != null) confirmation.Close();
                    }).StartingIn(2500); // Fail the assertions rather than leave a modal open if the click is broken.
                };
                window = embedded ? DocumentationIntegration.CreateEmbeddedWindow(_ => {})
                    : (EditorWindow)ScriptableObject.CreateInstance(windowType);
                window.ShowUtility();
                window.position = new Rect(100, 100, 650, 900);
                double deadline = EditorApplication.timeSinceStartup + 5;
                Button button = null;
                while ((button == null || button.worldBound.width == 0) && EditorApplication.timeSinceStartup < deadline)
                {
                    window.Repaint();
                    yield return null;
                    button = window.rootVisualElement.Q<Button>("commandments_update");
                }
                Assert.That(button.worldBound.width, Is.GreaterThan(0), "The documentation update button must be drawn.");

                Click(button);
                Assert.That(confirmations, Is.Zero, "Opening a modal inside the dashboard draw corrupts Odin's layout stack.");
                deadline = EditorApplication.timeSinceStartup + 8;
                while ((transport.Downloads == 0 || DocumentationUpdaterController.IsBusy) && EditorApplication.timeSinceStartup < deadline)
                    yield return null;
                confirmedOutsideGui = transport.OutsideGui;
                Assert.That(confirmations, Is.EqualTo(1));
                Assert.That(focusedCancel, Is.True);
                Assert.That(transport.Downloads, Is.EqualTo(1), DocumentationUpdaterController.StatusMessage);
                Assert.That(confirmedOutsideGui, Is.True, "The accepted update must run after the modal event loop and GUI callback.");
                Assert.That(DocumentationUpdaterController.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
                Assert.That(File.ReadAllText(Path.Combine(project, "GeurtsGameForgeCommandments", "Guide.md")), Is.EqualTo("confirmed documentation"));
                foreach (ManagedAiRoute route in DocumentationPackageConstants.ExpectedManagedAiRoutes)
                    Assert.That(File.ReadAllText(Path.Combine(project, route.Destination)),
                        Is.EqualTo(File.ReadAllText(Path.Combine(candidate, route.Source))));
                Assert.That(new ProjectInstallCommitStore(project).Read(), Is.EqualTo(ConfirmationTransport.Commit));
                Task refresh = DocumentationUpdaterController.CheckForUpdatesAsync(false);
                while (!refresh.IsCompleted) yield return null;
                Assert.That(DocumentationUpdaterController.Availability, Is.EqualTo(DOCUMENTATION_AVAILABILITY.CURRENT));
                Assert.That(DocumentationUpdaterController.Status.InstalledVersion, Is.EqualTo("0.11.0"));
                Assert.That(DocumentationUpdaterController.Status.AvailableVersion, Is.EqualTo("0.11.0"));
                Assert.That(transport.Downloads, Is.EqualTo(1));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                DocumentationUpdateConfirmation.OpenedForTests = null;
                if (window != null) window.Close();
                DocumentationUpdaterController.Service = originalService;
                new ProjectInstallCommitStore(project).ClearForTests();
                DocumentationFileOperations.DeleteDirectoryBestEffort(root);
            }
        }

        /// <summary>Verifies cancel, close and dismissal keys never authorize replacement.</summary>
        /// <param name="action">The explicit dismissal input exercised against the real confirmation.</param>
        [TestCase("cancel")]
        [TestCase("close")]
        [TestCase("Return")]
        [TestCase("KeypadEnter")]
        [TestCase("Escape")]
        public void DecliningTheRealConfirmationDoesNotApproveAnUpdate(string action)
        {
            try
            {
                DocumentationUpdateConfirmation.OpenedForTests = window =>
                {
                    if (action == "cancel") Click(window.rootVisualElement.Q<Button>("cancel-update"));
                    else if (action != "close")
                    {
                        using (KeyDownEvent key = KeyDownEvent.GetPooled('\0', (KeyCode)Enum.Parse(typeof(KeyCode), action), EventModifiers.None))
                        {
                            key.target = window.rootVisualElement;
                            window.rootVisualElement.SendEvent(key);
                        }
                    }
                    window.rootVisualElement.schedule.Execute(window.Close);
                };
                Assert.That(DocumentationUpdateConfirmation.Confirm(), Is.False);
            }
            finally { DocumentationUpdateConfirmation.OpenedForTests = null; }
        }

        /// <summary>Dispatches the pointer events used by a toolkit button&apos;s click handler.</summary>
        /// <param name="button">The button receiving the pointer interaction.</param>
        private static void Click(Button button)
        {
            // Send the same pointer events handled by the Button's Clickable manipulator.
            using (PointerDownEvent down = PointerDownEvent.GetPooled(new Event
                   { type = EventType.MouseDown, button = 0, mousePosition = button.worldBound.center }))
            {
                down.target = button;
                button.SendEvent(down);
            }
            using (PointerUpEvent up = PointerUpEvent.GetPooled(new Event
                   { type = EventType.MouseUp, button = 0, mousePosition = button.worldBound.center }))
            {
                up.target = button;
                button.SendEvent(up);
            }
        }

        /// <summary>Provides the exact staged candidate and records whether acquisition ran outside the GUI event.</summary>
        private sealed class ConfirmationTransport : IDocumentationTransport
        {
            internal const string Commit = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
            private readonly string _candidate;
            internal int Downloads { get; private set; }
            internal bool OutsideGui { get; private set; }
            /// <summary>Binds content acquisition to the fixture&apos;s staged candidate directory.</summary>
            /// <param name="candidate">The local candidate used for the test installation.</param>
            internal ConfirmationTransport(string candidate) { _candidate = candidate; }
            /// <summary>Returns the injected remote head or its configured failure without inspecting project targets.</summary>
            /// <param name="token">The caller cancellation token for the isolated transport request.</param>
            /// <returns>The task completing this isolated asynchronous operation.</returns>
            public Task<string> ResolveHeadCommitAsync(CancellationToken token) => Task.FromResult(Commit);
            /// <summary>Reads display metadata only from the fixture source archive at the requested commit.</summary>
            /// <param name="commit">The exact source commit selected for this operation.</param>
            /// <param name="token">The caller cancellation token for the isolated transport request.</param>
            /// <returns>The task completing this isolated asynchronous operation.</returns>
            public Task<string> ReadVersionAsync(string commit, CancellationToken token) => Task.FromResult("0.11.0");
            /// <summary>Copies the valid fixture archive into its owned staging directory and invokes the download boundary hook.</summary>
            /// <param name="commit">The exact source commit selected for this operation.</param>
            /// <param name="workingDirectory">The owned temporary acquisition directory, outside the managed project targets.</param>
            /// <param name="token">The caller cancellation token for the isolated transport request.</param>
            /// <param name="progress">The optional observer for actual acquisition phases.</param>
            /// <returns>The task completing this isolated asynchronous operation.</returns>
            public Task<DocumentationDownload> DownloadCommitAsync(string commit, string workingDirectory, CancellationToken token,
                Action<UpdateProgress> progress = null)
            {
                Downloads++;
                OutsideGui = Event.current == null;
                string candidate = Path.Combine(workingDirectory, "extracted");
                DocumentationFileOperations.CopyDirectory(_candidate, candidate);
                return Task.FromResult(new DocumentationDownload(workingDirectory, candidate));
            }
        }
    }
}
