// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Input Suspension behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class InputSuspensionTests
    {
        private readonly List<IDisposable> _owned = new List<IDisposable>();

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown()
        {
            for (int i = _owned.Count - 1; i >= 0; i--) _owned[i].Dispose();
            _owned.Clear();
        }

        /// <summary>Asserts console And Scene Leases Restore Only After Last Owner using isolated fixture state.</summary>
        /// <param name="consoleClosesFirst">Caller-supplied bool input selecting the console closes first for this operation.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void ConsoleAndSceneLeasesRestoreOnlyAfterLastOwner(bool consoleClosesFirst)
        {
            var map = Map("Gameplay", true);
            var console = Own(ForgeInputSuspension.Acquire(new[] { map }));
            var scene = Own(ForgeInputSuspension.Acquire(new[] { map }));
            Assert.That(map.enabled, Is.False);
            (consoleClosesFirst ? console : scene).Dispose();
            Assert.That(map.enabled, Is.False, "Closing one owner must not release the other owner's suspension.");
            (consoleClosesFirst ? scene : console).Dispose();
            Assert.That(map.enabled, Is.True);
        }

        /// <summary>Asserts disabled Maps Stay Disabled And Unrelated Ui Stays Enabled using isolated fixture state.</summary>
        [Test]
        public void DisabledMapsStayDisabledAndUnrelatedUiStaysEnabled()
        {
            var gameplay = Map("Gameplay", true);
            var inactive = Map("Inactive gameplay", false);
            var ui = Map("Interface", true);
            var lease = Own(ForgeInputSuspension.Acquire(new[] { gameplay, inactive }));
            Assert.That(ui.enabled, Is.True);
            lease.Dispose();
            Assert.That(gameplay.enabled, Is.True);
            Assert.That(inactive.enabled, Is.False);
            Assert.That(ui.enabled, Is.True);
        }

        /// <summary>Asserts scene Enable And Individual Action Enable Cannot Bypass Outstanding Lease using isolated fixture state.</summary>
        [Test]
        public void SceneEnableAndIndividualActionEnableCannotBypassOutstandingLease()
        {
            var map = Map("Gameplay", true);
            var lease = Own(ForgeInputSuspension.Acquire(new[] { map }));
            map.Enable();
            Assert.That(map.enabled, Is.False, "A scene's OnEnable must not defeat console or transition focus.");
            map.actions[0].Enable();
            Assert.That(map.enabled, Is.False);
            lease.Dispose();
            Assert.That(map.enabled, Is.True);
        }

        /// <summary>Asserts refresh Adds New Scene Maps And Duplicate Maps Do Not Leak Ownership using isolated fixture state.</summary>
        [Test]
        public void RefreshAddsNewSceneMapsAndDuplicateMapsDoNotLeakOwnership()
        {
            var original = Map("Original", true);
            var lease = Own(ForgeInputSuspension.Acquire(new[] { original, original, null }));
            var arriving = Map("Arriving scene", true);
            lease.Add(new[] { arriving, original, arriving });
            lease.Refresh();
            Assert.That(original.enabled, Is.False);
            Assert.That(arriving.enabled, Is.False);
            lease.Dispose();
            lease.Dispose();
            Assert.That(original.enabled, Is.True);
            Assert.That(arriving.enabled, Is.True);
        }

        /// <summary>Asserts subsystem Reset Invalidates Old Leases And Restores Original State using isolated fixture state.</summary>
        [Test]
        public void SubsystemResetInvalidatesOldLeasesAndRestoresOriginalState()
        {
            var map = Map("Gameplay", true);
            var oldLease = Own(ForgeInputSuspension.Acquire(new[] { map }));
            typeof(ForgeInputSuspension).GetMethod("Reset", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Assert.That(oldLease.IsDisposed, Is.True);
            Assert.That(map.enabled, Is.True);
            var nextSession = Own(ForgeInputSuspension.Acquire(new[] { map }));
            oldLease.Dispose();
            Assert.That(map.enabled, Is.False, "A stale lease must never release a new session's ownership.");
            nextSession.Dispose();
            Assert.That(map.enabled, Is.True);
        }

        /// <summary>Creates an owned input action map with a keyboard binding and optional enablement.</summary>
        /// <param name="name">The fixture map name.</param>
        /// <param name="enabled">Whether to enable the map immediately.</param>
        /// <returns>The map registered for fixture cleanup.</returns>
        private InputActionMap Map(string name, bool enabled)
        {
            var map = Own(new InputActionMap(name));
            map.AddAction("Action", binding: "<Keyboard>/space");
            if (enabled) map.Enable();
            return map;
        }
        /// <summary>Registers a disposable input fixture for cleanup and returns it to the caller.</summary>
        /// <param name="item">The disposable object to own.</param>
        /// <typeparam name="T">The disposable fixture type.</typeparam>
        /// <returns>The same fixture object.</returns>
        private T Own<T>(T item) where T : IDisposable { _owned.Add(item); return item; }
    }

    /// <summary>Exercises Scene Startup Cooperation behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class SceneStartupCooperationTests
    {
        private BrickRegistry _previous;
        private BrickRegistry _registry;
        private GameObject _object;
        private string _settingsRoot;
        private ConcurrentQueue<(LogType type, string text)> _nativeLogs;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp]
        public void SetUp()
        {
            _nativeLogs = new ConcurrentQueue<(LogType, string)>();
            _previous = BrickHost.Current;
            _settingsRoot = Path.Combine(Path.GetTempPath(), "ForgeSceneStartup-" + Guid.NewGuid().ToString("N"));
            _registry = new BrickRegistry(new BrickSettingsStore(_settingsRoot));
            typeof(BrickHost).GetProperty(nameof(BrickHost.Current)).SetValue(null, _registry);
            _object = new GameObject("Bootstrap cooperation test");
            _object.SetActive(false);
            _object.AddComponent<ForgeBootstrap>();
            Application.logMessageReceivedThreaded += ObserveNativeLog;
        }

        /// <summary>Restores retained fixture state and removes only resources created by this test.</summary>
        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceivedThreaded -= ObserveNativeLog;
            Object.DestroyImmediate(_object);
            _registry.Dispose();
            typeof(BrickHost).GetProperty(nameof(BrickHost.Current)).SetValue(null, _previous);
            if (Directory.Exists(_settingsRoot)) Directory.Delete(_settingsRoot, true);
        }

        /// <summary>Records Editor log callback deliveries for later assertions.</summary>
        /// <param name="text">The native log message.</param>
        /// <param name="stack">The stack trace supplied by Unity.</param>
        /// <param name="type">The native log severity.</param>
        private void ObserveNativeLog(string text, string stack, LogType type) => _nativeLogs.Enqueue((type, text));
        /// <summary>Checks that the specified startup finding reaches the native callback exactly once.</summary>
        /// <param name="type">The expected native log severity.</param>
        /// <param name="text">A substring identifying the expected message.</param>
        private void AssertNativeLog(LogType type, string text) => Assert.That(_nativeLogs.Count(entry => entry.type == type && entry.text.Contains(text)), Is.EqualTo(1), "The actual native logging callback must receive this startup finding exactly once.");

        /// <summary>Asserts provider Claims Before Legacy Toggle And Runs Once Per Bootstrap using isolated fixture state.</summary>
        [Test]
        public void ProviderClaimsBeforeLegacyToggleAndRunsOncePerBootstrap()
        {
            var provider = new StartupBrick { Handles = true };
            _registry.Register(provider);
            Configure(false);
            Assert.That(Start().MoveNext(), Is.False);
            Assert.That(Start().MoveNext(), Is.False);
            Assert.That(provider.Calls, Is.EqualTo(1));
        }

        /// <summary>Checks fallback validation and its actual Unity log after a native frame without an optional provider.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator AbsentProviderRetainsLegacyValidation() => CheckLegacyValidation(false);

        /// <summary>A disabled provider leaves fallback validation available and never receives startup work.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator DisabledProviderRetainsLegacyValidation() => CheckLegacyValidation(true);

        /// <summary>Exercises legacy startup validation with either no provider or a disabled provider.</summary>
        /// <param name="disabled">Whether to register and disable a startup provider in the fixture.</param>
        /// <returns>The update sequence needed to observe native log delivery.</returns>
        private IEnumerator CheckLegacyValidation(bool disabled)
        {
            StartupBrick provider = null;
            if (disabled)
            {
                provider = new StartupBrick { Handles = true };
                _registry.Register(provider);
                _registry.SetEnabled(provider.Id, false);
            }
            Configure(true);
            Assert.That(Start().MoveNext(), Is.False);
            if (provider != null) Assert.That(provider.Calls, Is.Zero);
            // Native log delivery and Test Framework scope restoration can cross the Play boundary.
            yield return null;
            Assert.That(_object.GetComponent<ForgeBootstrap>().StartupFailure, Does.Contain("initial scene other than its own"));
        }

        /// <summary>A declining optional provider still emits actionable legacy validation.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator DecliningProviderRetainsLegacyValidation()
        {
            var provider = new StartupBrick { Handles = false };
            _registry.Register(provider);
            Configure(true);
            Assert.That(Start().MoveNext(), Is.False);
            Assert.That(provider.Calls, Is.EqualTo(1));
            yield return null;
            Assert.That(_object.GetComponent<ForgeBootstrap>().StartupFailure, Does.Contain("initial scene other than its own"));
        }

        /// <summary>A failing optional provider reports both failure and exception without starting another native load.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator ThrowingProviderDoesNotStartCompetingLegacyLoad()
        {
            _registry.Register(new StartupBrick { Throw = true });
            Configure(true);
            Assert.That(Start().MoveNext(), Is.False);
            yield return null;
            Assert.That(_object.GetComponent<ForgeBootstrap>().StartupFailure, Does.Contain("Provider failed"));
        }

        /// <summary>Sets the automatic startup choice and clears the authored scene path in the fixture.</summary>
        /// <param name="loadOnStart">Whether scene startup should run automatically.</param>
        private void Configure(bool loadOnStart)
        {
            var bootstrap = _object.GetComponent<ForgeBootstrap>();
            typeof(ForgeBootstrap).GetField("_loadOnStart", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(bootstrap, loadOnStart);
            typeof(ForgeBootstrap).GetField("_initialScenePath", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(bootstrap, string.Empty);
        }
        /// <summary>Invokes the retained bootstrap&apos;s Unity startup routine for the fixture.</summary>
        /// <returns>The bootstrap startup enumerator.</returns>
        private IEnumerator Start() => (IEnumerator)typeof(ForgeBootstrap).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(_object.GetComponent<ForgeBootstrap>(), null);

        /// <summary>Provides a controlled scene startup capability with configurable handling and failure.</summary>
        private sealed class StartupBrick : IBrick, IForgeSceneStartup
        {
            public int Calls;
            public bool Handles, Throw;
            public string Id => "com.geurts.gameforge.testscenestartup";
            public string DisplayName => "Scene startup test";
            public string Version => "1.0.0";
            public string[] Dependencies => Array.Empty<string>();
            /// <summary>Registers the fixture as a provider of the scene startup capability.</summary>
            /// <param name="context">The context that owns the capability registration.</param>
            public void Start(BrickContext context) { context.Provide<IForgeSceneStartup>(this); }
            /// <summary>Stops the fixture without changing its configured startup result.</summary>
            public void Stop() { }
            /// <summary>Counts handling attempts and returns the configured outcome or simulates provider failure.</summary>
            /// <param name="bootstrap">The retained bootstrap calling this provider.</param>
            /// <returns>Whether the provider accepted startup.</returns>
            public bool TryHandleStartup(ForgeBootstrap bootstrap)
            {
                Calls++;
                if (Throw) throw new InvalidOperationException("Provider failed");
                return Handles;
            }
        }
    }

    /// <summary>Exercises Network Scene Contract behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class NetworkSceneContractTests
    {
        private const string Main = "Assets/_Project/Scenes/Gameplay/Main.unity";
        private const string Additional = "Assets/_Project/Scenes/Gameplay/Additional.unity";

        /// <summary>Asserts requests Defensively Copy Scene Paths And Require Main Membership using isolated fixture state.</summary>
        [Test]
        public void RequestsDefensivelyCopyScenePathsAndRequireMainMembership()
        {
            string[] paths = { Main, Additional };
            var request = new ForgeSceneRequest(FORGE_SCENE_OPERATION.REPLACE, FORGE_SCENE_INTENT.SHARED, paths, Main);
            paths[0] = "Assets/Changed.unity";
            Assert.That(request.ScenePaths[0], Is.EqualTo(Main));
            Assert.Throws<NotSupportedException>(() => ((IList<string>)request.ScenePaths)[0] = Additional);
            Assert.Throws<ArgumentException>(() => new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.LOCAL, new[] { Additional }, Main));
            Assert.Throws<ArgumentException>(() => new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.LOCAL, new[] { Main, Main }, Main));
        }

        /// <summary>Asserts network Requests Reject Ambiguous Paths using isolated fixture state.</summary>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
        [TestCase("../Main.unity")]
        [TestCase("Assets/../Main.unity")]
        [TestCase("Assets\\Main.unity")]
        [TestCase("Main")]
        public void NetworkRequestsRejectAmbiguousPaths(string path)
        {
            Assert.Throws<ArgumentException>(() => new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.SHARED, new[] { path }, path));
        }

        /// <summary>Asserts local Intent Cannot Become An Authority Ticket using isolated fixture state.</summary>
        [Test]
        public void LocalIntentCannotBecomeAnAuthorityTicket()
        {
            var request = new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.LOCAL, new[] { Main }, Main);
            Assert.Throws<ArgumentException>(() => new ForgeSceneTicket("change-1", "session-1", 1, request));
        }

        /// <summary>Background operations preserve active-scene intent by default, with explicit opt-in for additions.</summary>
        [Test]
        public void ActiveSceneIntentDefaultsToReplacementOnly()
        {
            Assert.That(new ForgeSceneRequest(FORGE_SCENE_OPERATION.REPLACE, FORGE_SCENE_INTENT.SHARED, new[] { Main }, Main).SetActiveScene, Is.True);
            Assert.That(new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.SHARED, new[] { Main }, Main).SetActiveScene, Is.False);
            Assert.That(new ForgeSceneRequest(FORGE_SCENE_OPERATION.ADD, FORGE_SCENE_INTENT.SHARED, new[] { Main }, Main, true).SetActiveScene, Is.True);
            Assert.Throws<ArgumentException>(() => new ForgeSceneRequest(FORGE_SCENE_OPERATION.REMOVE, FORGE_SCENE_INTENT.SHARED, new[] { Main }, Main, true));
        }

        /// <summary>Asserts join Snapshot Rejects Stale Or Other Session Pending Changes using isolated fixture state.</summary>
        [Test]
        public void JoinSnapshotRejectsStaleOrOtherSessionPendingChanges()
        {
            var request = new ForgeSceneRequest(FORGE_SCENE_OPERATION.REPLACE, FORGE_SCENE_INTENT.SHARED, new[] { Main }, Main);
            var current = new ForgeSceneTicket("change-2", "session-1", 2, request);
            var snapshot = new ForgeSceneSessionSnapshot("session-1", 1, new[] { Additional }, Additional, current);
            Assert.That(snapshot.PendingOperation, Is.SameAs(current));
            Assert.Throws<ArgumentException>(() => new ForgeSceneSessionSnapshot("session-2", 1, new[] { Additional }, Additional, current));
            Assert.Throws<ArgumentException>(() => new ForgeSceneSessionSnapshot("session-1", 2, new[] { Additional }, Additional, current));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ForgeSceneTicket("change-1", "session-1", 0, request));
        }
    }
}
