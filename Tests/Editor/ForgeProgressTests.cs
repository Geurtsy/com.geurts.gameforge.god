// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Forge Progress behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeProgressTests
    {
        /// <summary>Asserts measured Fill And Percentage Use The Same Fraction using isolated fixture state.</summary>
        /// <param name="fraction">Caller-supplied float input selecting the fraction for this operation.</param>
        /// <param name="percentage">Caller-supplied string input selecting the percentage for this operation.</param>
        [TestCase(0, "0%")]
        [TestCase(.25f, "25%")]
        [TestCase(.5f, "50%")]
        [TestCase(.999f, "99%")]
        [TestCase(1, "100%")]
        [TestCase(2, "100%")]
        public void MeasuredFillAndPercentageUseTheSameFraction(float fraction, string percentage)
        {
            var track = new Rect(10, 20, 200, 10);
            var fill = ForgeProgressBar.FillRect(track, fraction, true, 0);
            Assert.That(fill.width, Is.EqualTo(200 * Mathf.Clamp01(fraction)).Within(.001));
            Assert.That(fill.x, Is.EqualTo(track.x));
            Assert.That(ForgeProgressBar.Percentage(fraction, true), Is.EqualTo(percentage));
        }

        /// <summary>Asserts unknown Progress Moves Without Inventing A Percentage And Idle Has No Fill using isolated fixture state.</summary>
        [Test] public void UnknownProgressMovesWithoutInventingAPercentageAndIdleHasNoFill()
        {
            foreach (float? fraction in new float?[] { null, -1, float.NaN, float.PositiveInfinity })
            {
                Assert.That(ForgeProgressBar.Percentage(fraction, true), Is.EqualTo("Working"));
                var track = new Rect(0, 0, 200, 10);
                Assert.That(ForgeProgressBar.FillRect(track, fraction, true, 1).x, Is.GreaterThan(0));
                Assert.That(ForgeProgressBar.FillRect(track, fraction, false, 1).width, Is.Zero);
            }
        }

        /// <summary>Asserts queue Only Advances For Verified Packages And Failure Retains Partial Progress using isolated fixture state.</summary>
        [Test] public void QueueOnlyAdvancesForVerifiedPackagesAndFailureRetainsPartialProgress()
        {
            var record = new OperationRecord { state = OPERATION_STATE.RUNNING, jobs = new List<PackageJob> { new PackageJob(), new PackageJob(), new PackageJob(), new PackageJob() } };
            var state = new ForgeActivitySnapshot { Operation = record };
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.Zero);
            record.index = 1;
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.EqualTo(.25f));
            record.state = OPERATION_STATE.FAILED;
            var failed = ForgeActivityStatus.Read(state);
            Assert.That(failed.Progress, Is.EqualTo(.25f)); Assert.That(failed.Tone, Is.EqualTo(CARD_TONE.RED));
            record.state = OPERATION_STATE.SUCCEEDED; record.index = 4;
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.EqualTo(1));
            state.Compiling = true;
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.Null, "Compilation must not inherit a completed package percentage.");
        }

        /// <summary>Asserts download And Check Stages Expose Their Own Measured Total using isolated fixture state.</summary>
        [Test] public void DownloadAndCheckStagesExposeTheirOwnMeasuredTotal()
        {
            var state = new ForgeActivitySnapshot { DocumentationBusy = true, DocumentationProgress = .375f };
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.EqualTo(.375f));
            Assert.That(ForgeActivityStatus.Read(state).ProgressLabel, Does.Contain("download"));
            state.DocumentationBusy = false; state.CatalogueBusy = true; state.CatalogueProgress = .6f;
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.EqualTo(.6f));
            state.CatalogueProgress = null;
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.Null);
            state.CatalogueBusy = false; state.Checking = true; state.CheckCompletedCount = 2; state.CheckTotalCount = 4;
            Assert.That(ForgeActivityStatus.Read(state).Progress, Is.EqualTo(.5f));
        }

        /// <summary>Asserts catalogue Download Measures Received Bytes Only With A Known Length using isolated fixture state.</summary>
        [Test] public void CatalogueDownloadMeasuresReceivedBytesOnlyWithAKnownLength()
        {
            float? observed = null;
            using (var download = new CatalogueService.LimitedDownload(value => observed = value))
            {
                var type = download.GetType(); const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var receive = type.GetMethod("ReceiveData", flags); var length = type.GetMethod("ReceiveContentLengthHeader", flags);
                receive.Invoke(download, new object[] { new byte[25], 25 });
                Assert.That(observed, Is.Null);
                length.Invoke(download, new object[] { (ulong)100 }); Assert.That(observed, Is.EqualTo(.25f));
                receive.Invoke(download, new object[] { new byte[25], 25 }); Assert.That(observed, Is.EqualTo(.5f));
                length.Invoke(download, new object[] { (ulong)0 }); Assert.That(observed, Is.Null);
            }
        }

        /// <summary>Decodes only written bytes across chunks and retains the UTF-8 replacement behavior.</summary>
        [Test]
        public void CatalogueDownloadDecodesOnlyWrittenBytes()
        {
            using var download = new CatalogueService.LimitedDownload();
            var receive = typeof(CatalogueService.LimitedDownload).GetMethod("ReceiveData", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(download.Text, Is.Empty);
            var first = new byte[] { (byte)'A', 0xC3, 0xBB };
            var second = new byte[] { 0xA9, 0xFF, (byte)'Z' };
            Assert.That(receive.Invoke(download, new object[] { first, 2 }), Is.EqualTo(true));
            Assert.That(receive.Invoke(download, new object[] { second, 2 }), Is.EqualTo(true));

            Assert.That(download.Text, Is.EqualTo("Aé\uFFFD"));
        }

        /// <summary>Rejects bytes beyond the metadata limit and retains previously accepted content.</summary>
        [Test]
        public void CatalogueDownloadRetainsDataAtTheResponseLimit()
        {
            using var download = new CatalogueService.LimitedDownload();
            var receive = typeof(CatalogueService.LimitedDownload).GetMethod("ReceiveData", BindingFlags.Instance | BindingFlags.NonPublic);
            string expected = new string('X', 256 * 1024);
            byte[] limit = Encoding.UTF8.GetBytes(expected);
            Assert.That(receive.Invoke(download, new object[] { limit, limit.Length }), Is.EqualTo(true));
            Assert.That(receive.Invoke(download, new object[] { new byte[] { 0xFF }, 1 }), Is.EqualTo(false));

            Assert.That(download.Text, Is.EqualTo(expected));
        }

        /// <summary>Asserts checks Advance After Each Result And Reset For Another Request using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task ChecksAdvanceAfterEachResultAndResetForAnotherRequest()
        {
            string path = Path.Combine(Path.GetTempPath(), "forge_progress_" + Guid.NewGuid().ToString("N"));
            using (var controller = new BrickManagerController(new CatalogueService(path, path), () => Array.Empty<UnityEditor.PackageManager.PackageInfo>()))
            {
                controller.ExternalBusyReasonForTests = () => null;
                controller.Entries.Clear();
                for (int i = 0; i < 4; i++) controller.Entries.Add(new BrickEntry { Catalogue = new CatalogueEntry { id = "com.geurts.gameforge.test" + i, name = "Test " + i, released = true } });
                int checkedCount = 0;
                controller.CheckForTests = (entry, stage, token) =>
                {
                    Assert.That(controller.CheckCompletedCount, Is.EqualTo(checkedCount));
                    Assert.That(controller.CheckTotalCount, Is.EqualTo(4));
                    checkedCount++; entry.UpdateState = UPDATE_STATE.UP_TO_DATE;
                    return Task.CompletedTask;
                };
                await controller.Check(controller.Entries);
                Assert.That(controller.CheckCompletedCount, Is.EqualTo(4));
                checkedCount = 0;
                await controller.Check(controller.Entries);
                Assert.That(controller.CheckCompletedCount, Is.EqualTo(4));
            }
        }

        /// <summary>Asserts pinned Measured Bar Stays Visible When Dashboard Scrolls At Both Sizes using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator PinnedMeasuredBarStaysVisibleWhenDashboardScrollsAtBothSizes()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            Rect bar = default, row = default, icon = default; float? fraction = null; string value = null; int paints = 0;
            window.ActivityStatusForTests = () => new ForgeActivityStatus("Checking for Updates", "Checking package sources.", true, CARD_TONE.BLUE, .5f, "Packages checked · 2 of 4");
            window.PinnedProgressDrawnForTests = (rect, current, label) => { bar = rect; fraction = current; value = label; paints++; };
            window.PinnedActivityDrawnForTests = (rect, text, image, message, frame, working) => { row = rect; icon = image; };
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var scroll = typeof(BrickManagerWindow).GetField("_scroll", flags);
            try
            {
                window.Show();
                foreach (var size in new[] { new Vector2(720, 900), new Vector2(560, 440) })
                {
                    window.position = new Rect(30, 30, size.x, size.y); scroll.SetValue(window, Vector2.zero);
                    for (int i = 0; i < 20; i++) { window.Repaint(); yield return null; }
                    Assert.That(paints, Is.GreaterThan(0)); Assert.That(value, Is.EqualTo("50%")); Assert.That(fraction, Is.EqualTo(.5f));
                    Assert.That(bar.yMin, Is.GreaterThanOrEqualTo(row.yMin)); Assert.That(bar.yMax, Is.LessThan(row.yMax));
                    Assert.That(bar.xMax, Is.LessThan(icon.xMin));
                    var pinned = bar; scroll.SetValue(window, new Vector2(0, 1800));
                    for (int i = 0; i < 10; i++) { window.Repaint(); yield return null; }
                    Assert.That(bar, Is.EqualTo(pinned));
                    Capture(window, (int)size.x);
                }
                LogAssert.NoUnexpectedReceived();
            }
            finally { if (window) window.Close(); }
        }

        /// <summary>Asserts toolkit Bar Shows Measured Fill And Stops Showing Percentage For Unknown Stages using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator ToolkitBarShowsMeasuredFillAndStopsShowingPercentageForUnknownStages()
        {
            var window = ScriptableObject.CreateInstance<ProgressTestWindow>();
            var bar = new ForgeProgressBar(); window.rootVisualElement.Add(bar); window.Show();
            try
            {
                bar.SetProgress(.25f, "Commandments download", true, ForgeEditorTheme.Green);
                for (int i = 0; i < 10; i++) yield return null;
                var track = bar.Q<VisualElement>("progress_track"); var fill = bar.Q<VisualElement>("progress_fill");
                Assert.That(bar.Q<Label>("progress_percentage").text, Is.EqualTo("25%"));
                Assert.That(fill.resolvedStyle.width, Is.EqualTo(track.resolvedStyle.width * .25f).Within(1));
                bar.SetProgress(null, "Validating Commandments", true, ForgeEditorTheme.Green);
                Assert.That(bar.Q<Label>("progress_percentage").text, Is.EqualTo("Working"));
                bar.SetProgress(null, "Ready", false, ForgeEditorTheme.Green);
                for (int i = 0; i < 5; i++) yield return null;
                Assert.That(fill.resolvedStyle.width, Is.Zero);
            }
            finally { window.Close(); }
        }

        /// <summary>Writes the legacy opt-in progress fixture image and restores the previous render target.</summary>
        /// <param name="window">Editor window owned by the legacy fixture.</param>
        /// <param name="width">Window width used in the output filename.</param>
        private static void Capture(EditorWindow window, int width)
        {
            string output = Environment.GetEnvironmentVariable("GGF_PROGRESS_RENDER"); if (string.IsNullOrEmpty(output)) return;
            Directory.CreateDirectory(output);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            object parent = typeof(EditorWindow).GetField("m_Parent", flags).GetValue(window);
            var render = new RenderTexture((int)window.position.width, (int)window.position.height, 0);
            var previous = RenderTexture.active; Texture2D pixels = null;
            try
            {
                render.Create(); parent.GetType().GetMethod("GrabPixels", flags).Invoke(parent, new object[] { render, new Rect(0, 0, render.width, render.height) });
                RenderTexture.active = render; pixels = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0); pixels.Apply();
                if (SystemInfo.graphicsUVStartsAtTop)
                {
                    var source = pixels.GetPixels(); var flipped = new Color[source.Length];
                    for (int y = 0; y < render.height; y++) Array.Copy(source, y * render.width, flipped, (render.height - 1 - y) * render.width, render.width);
                    pixels.SetPixels(flipped); pixels.Apply();
                }
                File.WriteAllBytes(Path.Combine(output, "pinned_progress_" + width + ".png"), pixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; if (pixels) UnityEngine.Object.DestroyImmediate(pixels); UnityEngine.Object.DestroyImmediate(render); }
        }

        /// <summary>Hosts a progress control independently of the God dashboard.</summary>
        private sealed class ProgressTestWindow : EditorWindow { }
    }
}
