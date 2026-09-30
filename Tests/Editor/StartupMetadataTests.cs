// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    public sealed class StartupMetadataTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string SessionKey = "GeurtsGameForge.God.OpenSession";

        /// <summary>Restored windows and package registration stay offline, even with saved automatic consent.</summary>
        [UnityTest]
        public IEnumerator RestoredWindowAndDefaultOpeningDoNotCheckRemotely()
        {
            string previousSession = SessionState.GetString(SessionKey, "");
            string root = Path.Combine(Path.GetTempPath(), "GeurtsStartup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            BrickManagerWindow window = null;
            int reads = 0, checks = 0, content = 0;
            try
            {
                SessionState.EraseString(SessionKey);
                window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                ((BrickManagerController)Get(window, "_controller")).Dispose();
                var catalogue = new CatalogueService(Path.Combine(root, "cache.json"), Path.Combine(root, "missing.json"),
                    (url, token) => { reads++; return Task.FromResult("{\"schemaVersion\":1,\"bricks\":[]}"); });
                var controller = new BrickManagerController(catalogue, () => new[] { UpdateStatusTests.Package("0.17.0", new string('a', 40)) });
                controller.ExternalBusyReasonForTests = () => null;
                controller.CheckForTests = (entry, changed, token) => { checks++; entry.UpdateState = UPDATE_STATE.UP_TO_DATE; return Task.CompletedTask; };
                Set(window, "_controller", controller);
                window.AutomaticDocumentationForTests = () => { content++; return Task.CompletedTask; };
                window.Show();
                foreach (bool enabled in new[] { false, true })
                {
                    Set(window, "_autoUpdateEnabled", enabled);
                    Set(window, "_openingSession", "a-previous-editor-session");
                    Set(window, "_automaticUpdateStage", Enum.Parse(Get(window, "_automaticUpdateStage").GetType(), "CHECK_PACKAGES"));
                    Invoke(window, "PrepareOpeningResume");
                    Invoke(window, "PackagesChanged", new object[] { null });
                    for (int frame = 0; frame < 5; frame++) yield return null;
                    Assert.That(Get(window, "_automaticUpdateStage").ToString(), Is.EqualTo("NONE"));
                    Assert.That(reads + checks + content, Is.Zero);
                    Assert.That(SessionState.GetString(SessionKey, ""), Is.Empty);
                }
                // A default explicit opening also stays cached; the manual control remains functional.
                Set(window, "_autoUpdateEnabled", false);
                BrickManagerWindow.Open();
                for (int frame = 0; frame < 3; frame++) yield return null;
                Assert.That(reads + checks + content, Is.Zero);
                Task refresh = controller.RefreshAndCheck();
                while (!refresh.IsCompleted) yield return null;
                Assert.That(refresh.IsFaulted, Is.False);
                Assert.That(reads, Is.EqualTo(1));
                Assert.That(checks, Is.EqualTo(1));
                Assert.That(content, Is.Zero);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window != null) window.Close();
                SessionState.SetString(SessionKey, previousSession);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>A same-session reload retains its already authorized stage; it does not invent a fresh opening.</summary>
        [Test]
        public void SameSessionReloadRetainsOpeningStage()
        {
            string previous = SessionState.GetString(SessionKey, "");
            BrickManagerWindow window = null;
            try
            {
                window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                window.Show();
                SessionState.SetString(SessionKey, "current-session");
                Set(window, "_openingSession", "current-session");
                Set(window, "_automaticUpdateStage", Enum.Parse(Get(window, "_automaticUpdateStage").GetType(), "WAIT_FOR_PACKAGES"));
                Set(window, "_automaticOperationId", "owned-group");
                Invoke(window, "PrepareOpeningResume");
                Assert.That(Get(window, "_automaticUpdateStage").ToString(), Is.EqualTo("WAIT_FOR_PACKAGES"));
                Assert.That(Get(window, "_automaticOperationId"), Is.EqualTo("owned-group"));
            }
            finally { if (window != null) window.Close(); SessionState.SetString(SessionKey, previous); }
        }

        private static object Get(object target, string name) => typeof(BrickManagerWindow).GetField(name, Private).GetValue(target);
        private static void Set(object target, string name, object value) => typeof(BrickManagerWindow).GetField(name, Private).SetValue(target, value);
        private static void Invoke(object target, string name, object[] arguments = null) => typeof(BrickManagerWindow).GetMethod(name, Private).Invoke(target, arguments);
    }
}
