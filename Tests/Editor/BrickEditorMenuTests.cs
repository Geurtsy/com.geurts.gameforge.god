// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Brick Editor Menu behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class BrickEditorMenuTests
    {
        private const string Id = "com.geurts.gameforge.menutest";
        private const string UniqueId = "com.geurts.gameforge.menudiscoverytest";
        private static int _opened;
        private static int _uniqueOpened;
        private static bool _valid;
        private PackageInfo[] _installed;
        private string _fallback;
        private BrickEntry _shown;

        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp] public void SetUp() { _opened = _uniqueOpened = 0; _valid = false; _fallback = null; _shown = null; _installed = new[] { Package(Id) }; }

        /// <summary>Asserts only Installed Bricks Appear Including Uncatalogued And Unreleased Packages using isolated fixture state.</summary>
        [Test] public void OnlyInstalledBricksAppearIncludingUncataloguedAndUnreleasedPackages()
        {
            var catalogue = new BrickCatalogue { schemaVersion = 1, bricks = new[]
            {
                new CatalogueEntry { id = Id, name = "Installed planned brick", released = false },
                new CatalogueEntry { id = "com.geurts.gameforge.uninstalled", name = "Published but absent", released = true },
                new CatalogueEntry { id = "com.geurts.gameforge.planned", name = "Planned and absent", released = false }
            } };
            var entries = BrickInventory.Merge(catalogue, new[] { Package(Id), Package(UniqueId), Package("com.other.vendor") });
            var visible = BrickEditorMenus.Installed(entries);
            Assert.That(visible.Select(entry => entry.Installed.name), Is.EquivalentTo(new[] { Id, UniqueId }));
            Assert.That(visible.Single(entry => entry.Installed.name == UniqueId).Catalogue, Is.Null);
            Assert.That(BrickHost.Current?.Find(Id), Is.Null, "Menu availability must not require runtime registration or an enabled lifecycle.");
        }

        /// <summary>Asserts duplicate Inventory Rows Produce One Installed Menu using isolated fixture state.</summary>
        [Test] public void DuplicateInventoryRowsProduceOneInstalledMenu()
        {
            var entry = Entry();
            Assert.That(BrickEditorMenus.Installed(new[] { entry, entry }), Has.Length.EqualTo(1));
        }

        /// <summary>Asserts registered Opener Runs Only On Selection And Discovery Is Cached using isolated fixture state.</summary>
        [Test] public void RegisteredOpenerRunsOnlyOnSelectionAndDiscoveryIsCached()
        {
            int scans = 0;
            var menus = Service(() => { scans++; return new[] { Method(nameof(OpenFixture)) }; });
            Assert.That(menus.ActionLabel(Entry()), Is.EqualTo("Open panel"));
            Assert.That(_opened, Is.Zero);
            Assert.That(menus.Open(Entry()), Is.True);
            Assert.That(menus.Open(Entry()), Is.True);
            Assert.That(_opened, Is.EqualTo(2));
            Assert.That(scans, Is.EqualTo(1));
            Assert.That(_fallback, Is.Null);
        }

        /// <summary>Asserts production Type Cache Discovers An Editor Only Opener Without Runtime Registration using isolated fixture state.</summary>
        [Test] public void ProductionTypeCacheDiscoversAnEditorOnlyOpenerWithoutRuntimeRegistration()
        {
            _installed = new[] { Package(UniqueId) };
            var menus = new BrickEditorMenus(() => _installed, information: Capture);
            Assert.That(menus.Open(new BrickEntry { Installed = _installed[0] }), Is.True);
            Assert.That(_uniqueOpened, Is.EqualTo(1));
            Assert.That(_fallback, Is.Null);
        }

        /// <summary>Asserts god Uses The Existing Build Forge Menu using isolated fixture state.</summary>
        [Test] public void GodUsesTheExistingBuildForgeMenu()
        {
            var method = typeof(BuildForgeSetup).GetMethod(nameof(BuildForgeSetup.ShowBuildForge), BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.GetCustomAttributes<MenuItem>().Any(item => item.menuItem == "Tools/Geurts Game Forge/Build Forge" && !item.validate), Is.True);
            var menus = Service(() => new[] { method });
            Assert.That(menus.ActionLabel(new BrickEntry { Installed = Package(BrickHost.GodId) }), Is.EqualTo("Build Forge"));
            Assert.That(_opened, Is.Zero, "Reading a route must not open tools or run setup.");
        }

        /// <summary>Asserts unknown Or Missing Known Menu Keeps Information Available using isolated fixture state.</summary>
        [Test] public void UnknownOrMissingKnownMenuKeepsInformationAvailable()
        {
            var menus = Service(() => Array.Empty<MethodInfo>());
            Assert.That(menus.ActionLabel(Entry()), Is.EqualTo("Information"));
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("no registered Editor menu"));
            _installed = new[] { Package(BrickHost.DocumentationId) };
            Assert.That(menus.Open(new BrickEntry { Installed = _installed[0] }), Is.False);
            Assert.That(_fallback, Does.Contain("expected Editor menu"));
        }

        /// <summary>Both companion menu routes recheck their validator before each deliberate opening.</summary>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
        [TestCase("Tools/Geurts Game Forge/Commandments Companion")]
        [TestCase("Tools/Geurts Game Forge/Documentation")]
        public void KnownMenuValidationIsRecheckedOnEverySelection(string path)
        {
            _installed = new[] { Package(BrickHost.DocumentationId) };
            var menus = new BrickEditorMenus(() => _installed,
                () => new[] { Method(nameof(OpenFixture)), Method(nameof(ValidateFixture)) }, Capture,
                method => new[] { new MenuItem(path, method.Name == nameof(ValidateFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("currently unavailable"));
            Assert.That(_opened, Is.Zero);
            _valid = true;
            Assert.That(menus.Open(Entry()), Is.True);
            Assert.That(_opened, Is.EqualTo(1));
        }

        /// <summary>A failing validator on either companion route reports the underlying error without opening tools.</summary>
        /// <param name="path">Explicit destination or lookup path interpreted by this owner&apos;s documented asset or filesystem contract.</param>
        [TestCase("Tools/Geurts Game Forge/Commandments Companion")]
        [TestCase("Tools/Geurts Game Forge/Documentation")]
        public void ThrowingKnownMenuValidatorProvidesInformation(string path)
        {
            _installed = new[] { Package(BrickHost.DocumentationId) };
            var menus = new BrickEditorMenus(() => _installed,
                () => new[] { Method(nameof(OpenFixture)), Method(nameof(ThrowingValidatorFixture)) }, Capture,
                method => new[] { new MenuItem(path, method.Name == nameof(ThrowingValidatorFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("validator failure"));
            Assert.That(_opened, Is.Zero);
        }

        /// <summary>The current companion route resolves an embedded view without opening it and takes precedence over a legacy alias.</summary>
        /// <param name="includeLegacy">Caller-supplied bool input selecting the include legacy for this operation.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void CompanionMenuSupportsStandaloneAndEmbeddedToolsWithOrWithoutTheLegacyRoute(bool includeLegacy)
        {
            _installed = new[] { Package(BrickHost.DocumentationId) };
            var current = typeof(CompanionWindowFixture).GetMethod(nameof(CompanionWindowFixture.Open));
            var legacy = Method(nameof(UniqueFixture));
            var menus = new BrickEditorMenus(() => _installed,
                () => includeLegacy ? new[] { current, legacy } : new[] { current }, Capture,
                method => new[] { new MenuItem(method == current
                    ? "Tools/Geurts Game Forge/Commandments Companion" : "Tools/Geurts Game Forge/Documentation") });
            Assert.That(menus.PanelType(Entry(), out string reason), Is.EqualTo(typeof(CompanionWindowFixture)));
            Assert.That(reason, Is.Null);
            Assert.That(_opened, Is.Zero, "Embedding resolves a window without opening a standalone tool.");
            Assert.That(menus.Open(Entry()), Is.True);
            Assert.That(_opened, Is.EqualTo(1));
            Assert.That(_uniqueOpened, Is.Zero, "The current route takes precedence over an older menu alias.");
            Assert.That(_fallback, Is.Null);
        }

        /// <summary>An invalid current companion registration cannot bypass its failure through an older menu route.</summary>
        [Test] public void InvalidCurrentCompanionRouteCannotFallBackToAConflictingLegacyOpener()
        {
            _installed = new[] { Package(BrickHost.DocumentationId) };
            var invalid = Method(nameof(ParameterFixture));
            var legacy = Method(nameof(UniqueFixture));
            var menus = new BrickEditorMenus(() => _installed, () => new[] { invalid, legacy }, Capture,
                method => new[] { new MenuItem(method == invalid
                    ? "Tools/Geurts Game Forge/Commandments Companion" : "Tools/Geurts Game Forge/Documentation") });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(menus.PanelType(Entry(), out string reason), Is.Null);
            Assert.That(reason, Does.Contain("invalid Editor menu registration"));
            Assert.That(_fallback, Does.Contain("invalid Editor menu registration"));
            Assert.That(_opened, Is.Zero);
            Assert.That(_uniqueOpened, Is.Zero);
        }

        /// <summary>Conflicting current companion registrations retain their explanation and invoke no current or legacy opener.</summary>
        [Test] public void DuplicateCurrentCompanionRoutesKeepInformationAvailableInsteadOfUsingTheLegacyRoute()
        {
            _installed = new[] { Package(BrickHost.DocumentationId) };
            var legacy = Method(nameof(UniqueFixture));
            var menus = new BrickEditorMenus(() => _installed,
                () => new[] { Method(nameof(OpenFixture)), Method(nameof(DuplicateFixture)), legacy }, Capture,
                method => new[] { new MenuItem(method == legacy
                    ? "Tools/Geurts Game Forge/Documentation" : "Tools/Geurts Game Forge/Commandments Companion") });
            Assert.That(menus.ActionLabel(Entry()), Is.EqualTo("Information"));
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("Multiple Editor menus"));
            Assert.That(_opened, Is.Zero);
            Assert.That(_uniqueOpened, Is.Zero);
        }

        /// <summary>Ignores differently cased paths and keeps all validators attached to a known path.</summary>
        /// <param name="duplicateValidator">Whether the fixture declares the same validator twice.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void KnownPathIndexPreservesOrdinalMatchingAndDuplicateValidators(bool duplicateValidator)
        {
            const string path = "Tools/Geurts Game Forge/Commandments Companion";
            var opener = typeof(CompanionWindowFixture).GetMethod(nameof(CompanionWindowFixture.Open));
            var validator = Method(nameof(ValidateFixture));
            _installed = new[] { Package(BrickHost.DocumentationId) };
            _valid = true;
            var validation = new MenuItem(path, true);
            var validators = duplicateValidator ? new[] { validation, validation } : new[] { validation };
            var menus = new BrickEditorMenus(() => _installed, () => new[] { opener, validator }, Capture,
                method => method == opener
                    ? new[] { new MenuItem(path), new MenuItem(path.ToLowerInvariant()) }
                    : validators);

            Assert.That(menus.Open(Entry()), Is.EqualTo(!duplicateValidator));
            Assert.That(_opened, Is.EqualTo(duplicateValidator ? 0 : 1));
            if (duplicateValidator)
                Assert.That(_fallback, Does.Contain("Multiple Editor menus"));
        }

        /// <summary>Asserts duplicate Registrations Do Not Select An Arbitrary Opener using isolated fixture state.</summary>
        [Test] public void DuplicateRegistrationsDoNotSelectAnArbitraryOpener()
        {
            var menus = Service(() => new[] { Method(nameof(OpenFixture)), Method(nameof(DuplicateFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("Multiple Editor menus"));
            Assert.That(_opened, Is.Zero);
        }

        /// <summary>Asserts invalid Registration Explains The Contract Without Invoking It using isolated fixture state.</summary>
        /// <param name="method">Caller-supplied string input selecting the method for this operation.</param>
        [TestCase(nameof(InstanceFixture))]
        [TestCase(nameof(ParameterFixture))]
        [TestCase(nameof(ReturnFixture))]
        [TestCase(nameof(GenericFixture))]
        public void InvalidRegistrationExplainsTheContractWithoutInvokingIt(string method)
        {
            var menus = Service(() => new[] { Method(method) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("invalid Editor menu registration"));
            Assert.That(_opened, Is.Zero);
        }

        /// <summary>Asserts throwing Opener Shows Its Underlying Failure using isolated fixture state.</summary>
        [Test] public void ThrowingOpenerShowsItsUnderlyingFailure()
        {
            var menus = Service(() => new[] { Method(nameof(ThrowFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("fixture failure"));
            Assert.That(_shown.Installed.name, Is.EqualTo(Id));
        }

        /// <summary>Asserts removed Package Cannot Invoke A Cached Opener using isolated fixture state.</summary>
        [Test] public void RemovedPackageCannotInvokeACachedOpener()
        {
            var stale = Entry();
            var menus = Service(() => new[] { Method(nameof(OpenFixture)) });
            Assert.That(menus.ActionLabel(stale), Is.EqualTo("Open panel"));
            _installed = Array.Empty<PackageInfo>();
            Assert.That(menus.Open(stale), Is.False);
            Assert.That(_fallback, Does.Contain("no longer installed"));
            Assert.That(_opened, Is.Zero);
        }

        /// <summary>Asserts catalogue Identity Cannot Redirect Installed Package To Another Opener using isolated fixture state.</summary>
        [Test] public void CatalogueIdentityCannotRedirectInstalledPackageToAnotherOpener()
        {
            var entry = Entry();
            entry.Catalogue = new CatalogueEntry { id = UniqueId, name = "Remote name", source = "Tools/Arbitrary/Command" };
            var menus = Service(() => new[] { Method(nameof(OpenFixture)), Method(nameof(UniqueFixture)) });
            Assert.That(menus.Open(entry), Is.True);
            Assert.That(_opened, Is.EqualTo(1), "The installed identity chooses the route, not catalogue fields.");
            Assert.That(_uniqueOpened, Is.Zero);
        }

        /// <summary>Asserts discovery Failure Provides Information Instead Of Hiding The Brick using isolated fixture state.</summary>
        [Test] public void DiscoveryFailureProvidesInformationInsteadOfHidingTheBrick()
        {
            var menus = Service(() => throw new InvalidOperationException("discovery fixture"));
            Assert.That(menus.ActionLabel(Entry()), Is.EqualTo("Information"));
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("discovery fixture"));
        }

        /// <summary>Asserts information Window Uses The Theme And Refreshes Removal State using isolated fixture state.</summary>
        [Test] public void InformationWindowUsesTheThemeAndRefreshesRemovalState()
        {
            var window = ScriptableObject.CreateInstance<BrickInformationWindow>();
            try
            {
                window.PackagesForTests = () => _installed;
                window.SetInformation(Entry(), "Fixture menu unavailable.");
                window.CreateGUI();
                Assert.That(window.rootVisualElement.ClassListContains(ForgeEditorTheme.RootClass), Is.True);
                Assert.That(window.rootVisualElement.Q<TextField>("brick-identity").value, Is.EqualTo(Id));
                Assert.That(window.rootVisualElement.Q<TextField>("brick-version").value, Is.EqualTo("1.0.0"));
                Assert.That(window.rootVisualElement.Q<TextField>("brick-description").isReadOnly, Is.True);
                Assert.That(window.rootVisualElement.Q<HelpBox>("brick-menu-reason").text, Is.EqualTo("Information · Fixture menu unavailable."));
                var metadata = window.rootVisualElement.Q<Foldout>("brick-metadata"); Assert.That(metadata, Is.Not.Null);
                metadata.SetValueWithoutNotify(false); Assert.That(metadata.text, Does.Contain("authoring not checked"));
                _installed = Array.Empty<PackageInfo>();
                window.RefreshInformation();
                Assert.That(window.rootVisualElement.Q<Label>("brick-status").text, Is.EqualTo("Not installed"));
                Assert.That(window.rootVisualElement.Q<TextField>("brick-version").value, Is.EqualTo("Not installed"));
                Assert.That(window.rootVisualElement.Q<HelpBox>("brick-menu-reason").text, Does.Contain("no longer installed"));
                Assert.That(metadata.value, Is.False); Assert.That(metadata.text, Does.Contain("Warning")); Assert.That(metadata.Q<Image>().image, Is.Not.Null);
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        /// <summary>Creates a router with isolated installed-package and menu-discovery inputs.</summary>
        /// <param name="discover">Fixture source of locally visible methods.</param>
        /// <returns>The router under test.</returns>
        private BrickEditorMenus Service(Func<IEnumerable<MethodInfo>> discover) => new BrickEditorMenus(() => _installed, discover, Capture);
        /// <summary>Records which package and explanation were sent to the information fallback.</summary>
        /// <param name="entry">Package shown by the fallback.</param>
        /// <param name="reason">Unavailable-route explanation.</param>
        private void Capture(BrickEntry entry, string reason) { _shown = entry; _fallback = reason; }
        /// <summary>Produces an inventory row for the first fixture package.</summary>
        /// <returns>An installed package entry.</returns>
        private BrickEntry Entry() => new BrickEntry { Installed = _installed[0] };
        /// <summary>Finds a fixture method with its real reflection metadata.</summary>
        /// <param name="name">Declared fixture method name.</param>
        /// <returns>The matching method.</returns>
        private static MethodInfo Method(string name) => typeof(BrickEditorMenuTests).GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);

        /// <summary>Creates package metadata for an installed fixture brick.</summary>
        /// <param name="id">Exact Unity package name for the fixture.</param>
        /// <returns>The synthetic installed package record.</returns>
        private static PackageInfo Package(string id)
        {
            var package = UpdateStatusTests.Package("1.0.0", null);
            typeof(PackageInfo).GetField("m_Name", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(package, id);
            typeof(PackageInfo).GetField("m_DisplayName", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(package, "Geurts Game Forge " + id);
            return package;
        }

        /// <summary>Provides a locally discovered companion window without registering a production Unity menu.</summary>
        public sealed class CompanionWindowFixture : EditorWindow
        {
            /// <summary>Records deliberate standalone opening separately from resolving an embedded view.</summary>
            public static void Open() { _opened++; }
        }

        /// <summary>Counts a successful menu invocation for the original fixture package.</summary>
        [BrickEditorMenu(Id)] private static void OpenFixture() { _opened++; }
        /// <summary>Provides a second opener for the same package to exercise ambiguity.</summary>
        [BrickEditorMenu(Id)] private static void DuplicateFixture() { _opened++; }
        /// <summary>Counts calls to the independently registered fixture opener.</summary>
        [BrickEditorMenu(UniqueId)] private static void UniqueFixture() { _uniqueOpened++; }
        /// <summary>Provides an instance method that the router must refuse.</summary>
        [BrickEditorMenu(Id)] private void InstanceFixture() { _opened++; }
        /// <summary>Provides a method with an invalid menu parameter.</summary>
        /// <param name="ignored">Unused parameter for the invalid-signature fixture.</param>
        [BrickEditorMenu(Id)] private static void ParameterFixture(string ignored) { _opened++; }
        /// <summary>Provides a non-void opener that the router must refuse.</summary>
        /// <returns>An intentionally invalid opener result.</returns>
        [BrickEditorMenu(Id)] private static int ReturnFixture() { _opened++; return 0; }
        /// <summary>Provides an open generic method that the router must refuse.</summary>
        /// <typeparam name="T">Unused argument on the invalid generic opener.</typeparam>
        [BrickEditorMenu(Id)] private static void GenericFixture<T>() { _opened++; }
        /// <summary>Throws a controlled error from a deliberate opener invocation.</summary>
        [BrickEditorMenu(Id)] private static void ThrowFixture() => throw new InvalidOperationException("fixture failure");
        /// <summary>Returns the fixture's current availability for a known route.</summary>
        /// <returns>True when the fixture route is currently available.</returns>
        private static bool ValidateFixture() => _valid;
        /// <summary>Throws a controlled error to exercise the validation fallback.</summary>
        private static bool ThrowingValidatorFixture() => throw new InvalidOperationException("validator failure");
    }
}
