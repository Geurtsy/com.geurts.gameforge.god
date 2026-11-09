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
    /// <summary>Verifies offline Commandments views, their reachable controls and truthful transfer presentation.</summary>
    public sealed class CommandmentsViewTests
    {
        /// <summary>Asserts embedded View Retains Versions And Actions At Normal And Narrow Widths And Opens Offline using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator EmbeddedViewRetainsVersionsAndActionsAtNormalAndNarrowWidthsAndOpensOffline()
        {
            var original = DocumentationUpdaterController.Service;
            var transport = new NoNetwork();
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            DocumentationUpdaterController.Service = new DocumentationUpdateService(Path.GetDirectoryName(Application.dataPath), transport);
            try
            {
                window.Show();
                foreach (int width in new[] { 1000, 560 })
                {
                    window.position = new Rect(40, 40, width, 760);
                    window.OpenCommandmentsPanel();
                    for (int frame = 0; frame < 20; frame++) { window.Repaint(); yield return null; }
                    var root = window.rootVisualElement;
                    var versions = root.Q<Label>("commandments_versions");
                    Assert.That(versions.text, Does.Contain("Installed content:"));
                    Assert.That(versions.text, Does.Contain("Available content:"));
                    string toolsVersion = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(BrickHost).Assembly).version;
                    Assert.That(versions.text, Does.Contain("God " + toolsVersion), "The view must report its actual installed package version.");
                    foreach (string name in new[] { "commandments_check", "commandments_update" })
                    {
                        var button = root.Q<Button>(name);
                        Assert.That(button.worldBound.height, Is.GreaterThanOrEqualTo(30));
                        Assert.That(button.worldBound.xMin, Is.GreaterThanOrEqualTo(0));
                        Assert.That(button.worldBound.xMax, Is.LessThanOrEqualTo(window.position.width));
                    }
                    Assert.That(window.EmbeddedWindowForTests.GetType().Assembly, Is.EqualTo(typeof(CommandmentsIntegration).Assembly));
                    Assert.That(window.EmbeddedDrawFailureForTests, Is.Null);
                    var updates = root.Q<Foldout>("commandments_update_card"); Assert.That(updates, Is.Not.Null);
                    updates.SetValueWithoutNotify(false);
                    Assert.That(updates.text, Does.Contain("integrity not checked")); Assert.That(updates.Q<Image>().image, Is.Not.Null);
                    Assert.That(updates.Contains(root.Q<Label>("commandments_status")), Is.False, "Operation outcomes remain reachable when content controls are closed.");
                    Assert.That(updates.Contains(root.Q<Label>("commandments_unavailable")), Is.False);
                    updates.SetValueWithoutNotify(true);
                    var progress = root.Q<ForgeProgressBar>("commandments_pinned_progress");
                    var scroll = root.Q<ScrollView>("commandments_scroll");
                    Assert.That(progress, Is.Not.Null);
                    Assert.That(scroll.Contains(progress), Is.False, "Progress must stay outside the scrolling content.");
                    var pinnedBounds = progress.worldBound;
                    scroll.scrollOffset = new Vector2(0, 1000);
                    for (int frame = 0; frame < 5; frame++) { window.Repaint(); yield return null; }
                    Assert.That(progress.worldBound, Is.EqualTo(pinnedBounds));
                    scroll.scrollOffset = Vector2.zero;
                    for (int frame = 0; frame < 5; frame++) { window.Repaint(); yield return null; }
                    Capture(window, width);
                    window.BackToGod();
                }
                Assert.That(transport.Calls, Is.Zero, "Viewing, resizing and restoring must remain offline.");
                LogAssert.NoUnexpectedReceived();
            }
            finally { window.Close(); DocumentationUpdaterController.Service = original; }
        }

        /// <summary>Standalone and embedded views keep sizes visible and remove percentages for validation at both widths.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator TransferSizeAndStageRemainVisibleInStandaloneAndEmbeddedViews()
        {
            var status = DocumentationUpdaterController.Status;
            var previousDownload = status.Download;
            string previousMessage = status.Message; var previousProgress = status.Progress; bool previousFailed = status.Failed;
            BrickManagerWindow host = null; CommandmentsWindow standalone = null;
            try
            {
                host = ScriptableObject.CreateInstance<BrickManagerWindow>(); host.minSize = new Vector2(560, 440); host.Show();
                foreach (bool embedded in new[] { false, true })
                foreach (int width in new[] { 1000, 560 })
                {
                    EditorWindow view;
                    if (embedded) { host.position = new Rect(40, 40, width, 760); host.OpenCommandmentsPanel(); view = host.EmbeddedWindowForTests; }
                    else { standalone = ScriptableObject.CreateInstance<CommandmentsWindow>(); standalone.minSize = new Vector2(540, 560); standalone.Show(); standalone.position = new Rect(40, 40, width, 760); view = standalone; }
                    for (int frame = 0; frame < 12; frame++) { view.Repaint(); yield return null; }
                    Assert.That((embedded ? host : view).position.width, Is.EqualTo(width), "Verify the actual capture width after native window restoration.");
                    status.BeginCheck();
                    foreach (string mode in new[] { "known", "unknown", "validation", "failure" })
                    {
                        status.Report(mode == "unknown" ? UpdateProgress.ForDownload(409600, null) :
                            UpdateProgress.ForDownload(409600, 819200));
                        if (mode == "validation" || mode == "failure")
                        {
                            status.Report(UpdateProgress.ForDownload(819200, 819200, true));
                            status.Report(new UpdateProgress("Validating the documentation contract and required files..."));
                        }
                        if (mode == "failure") status.FailCheck("Validation failed before replacement.");
                        typeof(CommandmentsWindow).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
                        for (int frame = 0; frame < 6; frame++) { view.Repaint(); if (embedded) host.Repaint(); yield return null; }
                        var root = view.rootVisualElement;
                        var bar = root.Q<ForgeProgressBar>("commandments_pinned_progress");
                        var size = root.Q<Label>("commandments_download_size");
                        Assert.That(size.text, Is.EqualTo(CommandmentsIntegration.DownloadProgress.SizeLabel));
                        Assert.That(size.worldBound.height, Is.GreaterThan(0));
                        Assert.That(size.worldBound.xMin, Is.GreaterThanOrEqualTo(bar.worldBound.xMin + 12));
                        Assert.That(size.worldBound.xMax, Is.LessThanOrEqualTo(bar.worldBound.xMax - 12));
                        Assert.That(root.Q<ScrollView>("commandments_scroll").worldBound.yMin, Is.GreaterThanOrEqualTo(bar.worldBound.yMax));
                        Assert.That(bar.Q<Label>("progress_percentage").text, Is.EqualTo(mode == "known" ? "50%" : mode == "failure" ? "100%" : "Working"));
                        if (mode == "failure")
                            Assert.That(root.Q<Label>("commandments_status").text, Does.StartWith("Error ·"), "A completed archive never hides a failed content update.");
                        if (mode == "validation")
                            Assert.That(bar.Q<Label>("progress_stage").text, Does.Contain("Validating"));
                        var help = root.Q<Foldout>("commandments_help"); Assert.That(help, Is.Not.Null);
                        Capture(embedded ? host : standalone, width, (embedded ? "embedded" : "standalone") + "_" + mode);
                    }
                    if (embedded) host.BackToGod(); else { standalone.Close(); standalone = null; }
                }
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (standalone) standalone.Close(); if (host) host.Close();
                status.CompleteCheck(status.AvailableVersion, status.RemoteCommit, false);
                status.ClearDownload();
                if (previousDownload != null) status.Report(UpdateProgress.ForDownload(previousDownload.ReceivedBytes, previousDownload.TotalBytes, previousDownload.Complete));
                status.Message = previousMessage; status.Progress = previousProgress; status.Failed = previousFailed;
            }
        }

        /// <summary>Captures the isolated native window's own render target for optional appearance review.</summary>
        internal static void Capture(EditorWindow window, int width, string suffix = null)
        {
            string output = Environment.GetEnvironmentVariable("GGF_COMMANDMENTS_RENDER");
            if (string.IsNullOrEmpty(output)) return;
            Directory.CreateDirectory(output);
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var parent = typeof(EditorWindow).GetField("m_Parent", flags).GetValue(window);
            var render = new RenderTexture((int)window.position.width, (int)window.position.height, 0);
            var previous = RenderTexture.active;
            Texture2D pixels = null;
            try
            {
                render.Create();
                parent.GetType().GetMethod("GrabPixels", flags).Invoke(parent, new object[] { render, new Rect(0, 0, render.width, render.height) });
                RenderTexture.active = render;
                pixels = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0); pixels.Apply();
                if (SystemInfo.graphicsUVStartsAtTop)
                {
                    var source = pixels.GetPixels(); var flipped = new Color[source.Length];
                    for (int y = 0; y < render.height; y++)
                        Array.Copy(source, y * render.width, flipped, (render.height - 1 - y) * render.width, render.width);
                    pixels.SetPixels(flipped); pixels.Apply();
                }
                File.WriteAllBytes(Path.Combine(output, "commandments_" + width + (suffix == null ? "" : "_" + suffix) + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                if (pixels) UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }

        private sealed class NoNetwork : IDocumentationTransport
        {
            internal int Calls;
            public Task<string> ResolveHeadCommitAsync(CancellationToken token) { Calls++; throw new InvalidOperationException("Unexpected network request."); }
            public Task<string> ReadVersionAsync(string commit, CancellationToken token) { Calls++; throw new InvalidOperationException("Unexpected network request."); }
            public Task<DocumentationDownload> DownloadCommitAsync(string commit, string directory, CancellationToken token, Action<UpdateProgress> progress)
            { Calls++; throw new InvalidOperationException("Unexpected download."); }
        }
    }
}
