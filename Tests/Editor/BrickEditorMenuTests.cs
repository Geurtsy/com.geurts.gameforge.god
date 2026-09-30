// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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

        [SetUp] public void SetUp() { _opened = _uniqueOpened = 0; _valid = false; _fallback = null; _shown = null; _installed = new[] { Package(Id) }; }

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

        [Test] public void DuplicateInventoryRowsProduceOneInstalledMenu()
        {
            var entry = Entry();
            Assert.That(BrickEditorMenus.Installed(new[] { entry, entry }), Has.Length.EqualTo(1));
        }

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

        [Test] public void ProductionTypeCacheDiscoversAnEditorOnlyOpenerWithoutRuntimeRegistration()
        {
            _installed = new[] { Package(UniqueId) };
            var menus = new BrickEditorMenus(() => _installed, information: Capture);
            Assert.That(menus.Open(new BrickEntry { Installed = _installed[0] }), Is.True);
            Assert.That(_uniqueOpened, Is.EqualTo(1));
            Assert.That(_fallback, Is.Null);
        }

        [Test] public void GodUsesTheExistingBuildForgeMenu()
        {
            var method = typeof(BuildForgeSetup).GetMethod(nameof(BuildForgeSetup.ShowBuildForge), BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.GetCustomAttributes<MenuItem>().Any(item => item.menuItem == "Tools/Geurts Game Forge/Build Forge" && !item.validate), Is.True);
            var menus = Service(() => new[] { method });
            Assert.That(menus.ActionLabel(new BrickEntry { Installed = Package(BrickHost.GodId) }), Is.EqualTo("Build Forge"));
            Assert.That(_opened, Is.Zero, "Reading a route must not open tools or run setup.");
        }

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

        [Test] public void KnownMenuValidationIsRecheckedOnEverySelection()
        {
            _installed = new[] { Package(BrickHost.DocumentationId) };
            var menus = new BrickEditorMenus(() => _installed,
                () => new[] { Method(nameof(OpenFixture)), Method(nameof(ValidateFixture)) }, Capture,
                method => new[] { new MenuItem("Tools/Geurts Game Forge/Documentation", method.Name == nameof(ValidateFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("currently unavailable"));
            Assert.That(_opened, Is.Zero);
            _valid = true;
            Assert.That(menus.Open(Entry()), Is.True);
            Assert.That(_opened, Is.EqualTo(1));
        }

        [Test] public void ThrowingKnownMenuValidatorProvidesInformation()
        {
            _installed = new[] { Package(BrickHost.DocumentationId) };
            var menus = new BrickEditorMenus(() => _installed,
                () => new[] { Method(nameof(OpenFixture)), Method(nameof(ThrowingValidatorFixture)) }, Capture,
                method => new[] { new MenuItem("Tools/Geurts Game Forge/Documentation", method.Name == nameof(ThrowingValidatorFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("validator failure"));
            Assert.That(_opened, Is.Zero);
        }

        [Test] public void DuplicateRegistrationsDoNotSelectAnArbitraryOpener()
        {
            var menus = Service(() => new[] { Method(nameof(OpenFixture)), Method(nameof(DuplicateFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("Multiple Editor menus"));
            Assert.That(_opened, Is.Zero);
        }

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

        [Test] public void ThrowingOpenerShowsItsUnderlyingFailure()
        {
            var menus = Service(() => new[] { Method(nameof(ThrowFixture)) });
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("fixture failure"));
            Assert.That(_shown.Installed.name, Is.EqualTo(Id));
        }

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

        [Test] public void CatalogueIdentityCannotRedirectInstalledPackageToAnotherOpener()
        {
            var entry = Entry();
            entry.Catalogue = new CatalogueEntry { id = UniqueId, name = "Remote name", source = "Tools/Arbitrary/Command" };
            var menus = Service(() => new[] { Method(nameof(OpenFixture)), Method(nameof(UniqueFixture)) });
            Assert.That(menus.Open(entry), Is.True);
            Assert.That(_opened, Is.EqualTo(1), "The installed identity chooses the route, not catalogue fields.");
            Assert.That(_uniqueOpened, Is.Zero);
        }

        [Test] public void DiscoveryFailureProvidesInformationInsteadOfHidingTheBrick()
        {
            var menus = Service(() => throw new InvalidOperationException("discovery fixture"));
            Assert.That(menus.ActionLabel(Entry()), Is.EqualTo("Information"));
            Assert.That(menus.Open(Entry()), Is.False);
            Assert.That(_fallback, Does.Contain("discovery fixture"));
        }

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
                Assert.That(window.rootVisualElement.Q<HelpBox>("brick-menu-reason").text, Is.EqualTo("Fixture menu unavailable."));
                _installed = Array.Empty<PackageInfo>();
                window.RefreshInformation();
                Assert.That(window.rootVisualElement.Q<Label>("brick-status").text, Is.EqualTo("Not installed"));
                Assert.That(window.rootVisualElement.Q<TextField>("brick-version").value, Is.EqualTo("Not installed"));
                Assert.That(window.rootVisualElement.Q<HelpBox>("brick-menu-reason").text, Does.Contain("no longer installed"));
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }

        private BrickEditorMenus Service(Func<IEnumerable<MethodInfo>> discover) => new BrickEditorMenus(() => _installed, discover, Capture);
        private void Capture(BrickEntry entry, string reason) { _shown = entry; _fallback = reason; }
        private BrickEntry Entry() => new BrickEntry { Installed = _installed[0] };
        private static MethodInfo Method(string name) => typeof(BrickEditorMenuTests).GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);

        private static PackageInfo Package(string id)
        {
            var package = UpdateStatusTests.Package("1.0.0", null);
            typeof(PackageInfo).GetField("m_Name", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(package, id);
            typeof(PackageInfo).GetField("m_DisplayName", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(package, "Geurts Game Forge " + id);
            return package;
        }

        [BrickEditorMenu(Id)] private static void OpenFixture() { _opened++; }
        [BrickEditorMenu(Id)] private static void DuplicateFixture() { _opened++; }
        [BrickEditorMenu(UniqueId)] private static void UniqueFixture() { _uniqueOpened++; }
        [BrickEditorMenu(Id)] private void InstanceFixture() { _opened++; }
        [BrickEditorMenu(Id)] private static void ParameterFixture(string ignored) { _opened++; }
        [BrickEditorMenu(Id)] private static int ReturnFixture() { _opened++; return 0; }
        [BrickEditorMenu(Id)] private static void GenericFixture<T>() { _opened++; }
        [BrickEditorMenu(Id)] private static void ThrowFixture() => throw new InvalidOperationException("fixture failure");
        private static bool ValidateFixture() => _valid;
        private static bool ThrowingValidatorFixture() => throw new InvalidOperationException("validator failure");
    }
}
