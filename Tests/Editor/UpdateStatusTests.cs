// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.TestTools;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Update Status behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class UpdateStatusTests
    {
        private const string Id = "com.geurts.gameforge.documentation";
        private const string Url = "https://github.com/Geurtsy/com.geurts.gameforge.commandments.git";
        private static readonly string _old = new string('a', 40), _new = new string('b', 40), _tree = new string('c', 40), _otherTree = new string('d', 40);

        /// <summary>Creates synthetic installed Commandments package metadata and its Git revision.</summary>
        internal static PackageInfo Package(string version, string hash, string source = Url, PackageSource kind = PackageSource.Git)
        {
            var package = (PackageInfo)Activator.CreateInstance(typeof(PackageInfo), true);
            Set(package, "m_Name", Id); Set(package, "m_DisplayName", "Geurts Game Forge Commandments");
            Set(package, "m_Version", version); Set(package, "m_Source", kind); Set(package, "m_PackageId", Id + "@" + source);
            var git = Activator.CreateInstance(typeof(GitInfo), true);
            Set(git, "m_Hash", hash); Set(package, "m_Git", git);
            return package;
        }
        /// <summary>Sets a private Unity package metadata field on the test fixture object.</summary>
        private static void Set(object target, string field, object value)
            => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        /// <summary>Combines synthetic Commandments installation and catalogue metadata for a card test.</summary>
        private static BrickEntry Entry(string version = "0.5.2", string hash = null, string source = Url)
            => new BrickEntry
            {
                Installed = Package(version, hash ?? _new, source),
                Catalogue = new CatalogueEntry { id = Id, name = "Geurts Game Forge Commandments", description = "Test documentation", website = Url,
                    released = true, sourceKind = "git", version = "0.5.1", source = Url + "#" + _old }
            };
        /// <summary>Returns deterministic GitHub metadata responses and optionally records the requested URLs.</summary>
        private static Func<string, CancellationToken, string, Task<string>> Remote(string version = "0.5.2", string commit = null,
            bool identicalTrees = true, string comparison = "ahead", List<string> requests = null)
            => (url, token, accept) =>
            {
                token.ThrowIfCancellationRequested();
                requests?.Add(url);
                if (url.Contains("/git/commits/"))
                    return Task.FromResult("{\"tree\":{\"sha\":\"" + (identicalTrees || url.EndsWith(_old) ? _tree : _otherTree) + "\"}}");
                if (url.Contains("/compare/")) return Task.FromResult("{\"status\":\"" + comparison + "\"}");
                if (url.Contains("/commits/"))
                {
                    Assert.That(accept, Is.EqualTo("application/vnd.github.sha"));
                    return Task.FromResult(commit ?? _new);
                }
                if (url.EndsWith("/package.json"))
                    return Task.FromResult("{\"name\":\"" + Id + "\",\"version\":\"" + version + "\"}");
                throw new IOException("Unexpected URL " + url);
            };

        /// <summary>Asserts installed Branch Ignores Older Catalogue And Stays Configured After Update using isolated fixture state.</summary>
        /// <param name="suffix">Caller-supplied string input selecting the suffix for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase("")]
        [TestCase("#main")]
        [TestCase("#release/preview")]
        public async Task InstalledBranchIgnoresOlderCatalogueAndStaysConfiguredAfterUpdate(string suffix)
        {
            var entry = Entry(source: Url + suffix);
            var requests = new List<string>();
            await UpdateChecker.Check(entry, Remote(requests: requests));
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.UP_TO_DATE));
            Assert.That(entry.AvailableVersion, Is.EqualTo("0.5.2"));
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(entry.TargetSource, Is.EqualTo(Url + "#" + _new));
            Assert.That(requests.Any(url => url.Contains(_old)), Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("No update is needed"));
        }

        /// <summary>Asserts older Pinned Catalogue Is Never An Update Or Downgrade Action using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task OlderPinnedCatalogueIsNeverAnUpdateOrDowngradeAction()
        {
            var entry = Entry(source: Url + "#" + _new);
            await UpdateChecker.Check(entry, Remote("0.5.1", _old));
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.INSTALLED_NEWER));
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickCardStatus.Read(entry, new OperationRecord()).Tone, Is.EqualTo(CARD_TONE.GREEN));
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("newer"));
        }

        /// <summary>Asserts newer Release Is Orange And Pins Verified Commit using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task NewerReleaseIsOrangeAndPinsVerifiedCommit()
        {
            var entry = Entry("0.5.1", _old, Url + "#main");
            await UpdateChecker.Check(entry, Remote());
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.AVAILABLE));
            Assert.That(entry.TargetSource, Is.EqualTo(Url + "#" + _new));
            Assert.That(entry.TargetCommit, Is.EqualTo(_new));
            Assert.That(entry.CanUpdate, Is.True);
            Assert.That(BrickCardStatus.Read(entry, new OperationRecord()).Tone, Is.EqualTo(CARD_TONE.ORANGE));
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Is.Null);
        }

        /// <summary>Keeps update decisions and downgrade explanations current when an existing entry's inputs change.</summary>
        [Test]
        public void ReusedUpdateComparisonsFollowBothVersionsAndCurrentGuards()
        {
            var entry = Entry("1.0.0-beta.2");
            entry.TargetSource = Url + "#" + _new;
            entry.UpdateState = UPDATE_STATE.AVAILABLE;
            entry.AvailableVersion = "1.0.0-beta.10";
            Assert.That(entry.CanUpdate, Is.True);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Is.Null);

            entry.Installed = Package("1.0.0", _old);
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("Downgrades are blocked"));

            entry.AvailableVersion = "not-a-version";
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("No verified update source"));
            entry.AvailableVersion = "1.0.0+rebuilt";
            Assert.That(entry.CanUpdate, Is.True);

            entry.UpdateState = UPDATE_STATE.UP_TO_DATE;
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("already matches"));
            entry.UpdateState = UPDATE_STATE.VERSION_WARNING;
            entry.TargetSource = null;
            Assert.That(entry.CanUpdate, Is.False);
            entry.TargetSource = Url + "#" + _new;
            entry.Installed = Package("1.0.0", _old, kind: PackageSource.Local);
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("Only Git"));
        }

        /// <summary>Asserts same Version And Same Package Tree Is Current Despite Different Commits using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task SameVersionAndSamePackageTreeIsCurrentDespiteDifferentCommits()
        {
            var entry = Entry(hash: _old);
            await UpdateChecker.Check(entry, Remote());
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.UP_TO_DATE));
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(entry.CheckMessage, Does.Contain("contents and version match"));
        }

        /// <summary>Asserts same Version Changed Contents Uses Git History using isolated fixture state.</summary>
        /// <param name="history">Caller-supplied string input selecting the history for this operation.</param>
        /// <param name="expected">Caller-supplied UPDATE_STATE input selecting the expected for this operation.</param>
        /// <param name="actionable">Caller-supplied bool input selecting the actionable for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase("ahead", UPDATE_STATE.AVAILABLE, true)]
        [TestCase("behind", UPDATE_STATE.INSTALLED_NEWER, false)]
        [TestCase("diverged", UPDATE_STATE.VERSION_WARNING, true)]
        public async Task SameVersionChangedContentsUsesGitHistory(string history, UPDATE_STATE expected, bool actionable)
        {
            var entry = Entry(hash: _old);
            await UpdateChecker.Check(entry, Remote(identicalTrees: false, comparison: history));
            Assert.That(entry.UpdateState, Is.EqualTo(expected));
            Assert.That(entry.CanUpdate, Is.EqualTo(actionable));
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry) == null, Is.EqualTo(actionable));
        }

        /// <summary>Asserts failed Recheck Clears Previous Available Version And Action using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task FailedRecheckClearsPreviousAvailableVersionAndAction()
        {
            var entry = Entry("0.5.1", _old);
            await UpdateChecker.Check(entry, Remote());
            await UpdateChecker.Check(entry, (url, token, accept) => Task.FromException<string>(new IOException("Offline")));
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.FAILED));
            Assert.That(entry.AvailableVersion, Is.Null); Assert.That(entry.TargetCommit, Is.Null); Assert.That(entry.TargetSource, Is.Null);
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickCardStatus.Read(entry, new OperationRecord()).Tone, Is.EqualTo(CARD_TONE.RED));
            string reason = BrickManagerController.PackageUpdateDisabledReason(entry);
            Assert.That(reason, Does.Contain(entry.CheckMessage).And.Contain("Offline").And.Contain("Retry update check"));
        }

        /// <summary>Asserts cancelled Check Cannot Retain An Update Target using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task CancelledCheckCannotRetainAnUpdateTarget()
        {
            var entry = Entry("0.5.1", _old);
            await UpdateChecker.Check(entry, Remote(), cancellation: new CancellationToken(true));
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.UNKNOWN));
            Assert.That(entry.TargetSource, Is.Null); Assert.That(entry.AvailableVersion, Is.Null);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry),
                Does.Contain(entry.CheckMessage).And.Contain("Check for Updates"));
        }

        /// <summary>Asserts catalogue Source Must Match Its Declared Version Before Install using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task CatalogueSourceMustMatchItsDeclaredVersionBeforeInstall()
        {
            var entry = Entry(); entry.Installed = null;
            await UpdateChecker.Check(entry, Remote());
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.FAILED));
            Assert.That(entry.TargetSource, Is.Null);
            Assert.That(entry.IsInstallable, Is.False);
        }

        /// <summary>Asserts non Hex Commit Cannot Produce An Actionable Result using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task NonHexCommitCannotProduceAnActionableResult()
        {
            var entry = Entry();
            await UpdateChecker.Check(entry, Remote(commit: new string('z', 40)));
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.FAILED));
            Assert.That(entry.TargetSource, Is.Null);
        }

        /// <summary>Asserts monorepo Check Compares The Package Folder Instead Of Unrelated Repository Changes using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task MonorepoCheckComparesThePackageFolderInsteadOfUnrelatedRepositoryChanges()
        {
            string source = "https://github.com/Geurtsy/GeurtsGameForge.git?path=/Packages/com.geurts.gameforge.documentation#main";
            var entry = Entry(hash: _old, source: source);
            var metadata = Remote(identicalTrees: false);
            var requests = new List<string>();
            await UpdateChecker.Check(entry, (url, token, accept) =>
            {
                requests.Add(url);
                if (url.Contains("/git/trees/"))
                {
                    string child = url.EndsWith(_tree) || url.EndsWith(_otherTree) ? "Packages" : Id;
                    string tree = child == "Packages" ? new string('e', 40) : new string('f', 40);
                    return Task.FromResult("{\"tree\":[{\"path\":\"" + child + "\",\"type\":\"tree\",\"sha\":\"" + tree + "\"}]}");
                }
                return metadata(url, token, accept);
            });
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.UP_TO_DATE));
            Assert.That(requests.Any(url => url.EndsWith("/Packages/" + Id + "/package.json")), Is.True);
            Assert.That(entry.TargetSource, Is.EqualTo(source.Replace("#main", "#" + _new)));
        }

        /// <summary>Asserts missing Installed Revision Is Explicitly Unverified using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task MissingInstalledRevisionIsExplicitlyUnverified()
        {
            var entry = Entry(); entry.Installed = Package("0.5.2", null);
            await UpdateChecker.Check(entry, Remote());
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.VERSION_WARNING));
            Assert.That(entry.CheckMessage, Does.Contain("did not report"));
        }

        /// <summary>Asserts rebuilding Unchanged Inventory Keeps An Active Check Attached To Its Card using isolated fixture state.</summary>
        [Test] public void RebuildingUnchangedInventoryKeepsAnActiveCheckAttachedToItsCard()
        {
            using (var fixture = new MetadataFixture())
            {
                var controller = fixture.Controller;
                var entry = controller.Entries.Single();
                entry.UpdateState = UPDATE_STATE.CHECKING;
                controller.Rebuild();
                Assert.That(controller.Entries.Single(), Is.SameAs(entry));
                entry.AvailableVersion = "0.5.2"; entry.UpdateState = UPDATE_STATE.UP_TO_DATE;
                Assert.That(controller.Entries.Single().AvailableVersion, Is.EqualTo("0.5.2"));
                Assert.That(fixture.Reads, Is.Zero); Assert.That(fixture.Checks, Is.Zero);
            }
        }

        /// <summary>Dependency notices reuse the card snapshot and refresh when registered dependents change.</summary>
        [Test] public void DependencyNoticesRefreshWithRegisteredPackages()
        {
            using (var fixture = new MetadataFixture())
            {
                var controller = fixture.Controller;
                var brick = controller.Entries.Single().Installed;
                var first = Package("1.0.0", _old);
                var second = Package("1.0.0", _old);
                Set(first, "m_Name", "com.example.first"); Set(first, "m_DisplayName", "First");
                Set(second, "m_Name", "com.example.second"); Set(second, "m_DisplayName", "Second");
                object dependency = new DependencyInfo();
                Set(dependency, "m_Name", Id);
                var dependencies = new[] { (DependencyInfo)dependency, (DependencyInfo)dependency };
                foreach (var package in new[] { brick, first, second }) Set(package, "m_Dependencies", dependencies);

                var registered = new[] { second, brick, first };
                int reads = 0;
                controller.InstalledPackagesForTests = () => { reads++; return registered; };
                string published = null;
                controller.Changed += () => published = controller.GetDependentsNotice(Id);
                controller.Rebuild();

                Assert.That(published, Is.EqualTo("Required by: Second, First. Remove these first to remove this package."));
                Assert.That(controller.GetDependentsNotice(Id), Is.SameAs(published));
                Assert.That(reads, Is.EqualTo(1));

                registered = new[] { brick };
                controller.Rebuild();
                Assert.That(published, Is.Null);
                Assert.That(controller.GetDependentsNotice(Id), Is.Null);
                Assert.That(reads, Is.EqualTo(2));
            }
        }

        /// <summary>Search preserves the combined label and observes replacement catalogue text.</summary>
        [Test] public void CatalogueSearchUsesCurrentNameAndDescription()
        {
            var entry = Entry();
            entry.Catalogue.name = "Forge Tools";
            entry.Catalogue.description = "Build systems";
            Assert.That(entry.MatchesCatalogueSearch("tOoLs BuIlD"), Is.True);
            Assert.That(entry.MatchesCatalogueSearch("Tools  Build"), Is.False);
            Assert.That(entry.MatchesCatalogueSearch(string.Empty), Is.True);

            entry.Catalogue.description = "Check systems";
            Assert.That(entry.MatchesCatalogueSearch("Tools Build"), Is.False);
            Assert.That(entry.MatchesCatalogueSearch("Tools Check"), Is.True);
            entry.Catalogue.name = "Unity Editor";
            Assert.That(entry.MatchesCatalogueSearch("Tools Check"), Is.False);
            Assert.That(entry.MatchesCatalogueSearch("Editor Check"), Is.True);
        }

        /// <summary>Card warnings update when dependencies change even if the visible brick retains its identity.</summary>
        [Test] public void CompatibilityNoticesRefreshWithRegisteredPackages()
        {
            using (var fixture = new MetadataFixture())
            {
                var controller = fixture.Controller;
                var entry = controller.Entries.Single();
                const string dependencyId = "com.example.testdependency";
                entry.Catalogue.dependencies = new[] { new CatalogueDependency { id = dependencyId, minimumVersion = "1.0.0" } };
                var dependency = Package("0.9.0", _old);
                Set(dependency, "m_Name", dependencyId);
                int reads = 0;
                controller.InstalledPackagesForTests = () => { reads++; return new[] { entry.Installed, dependency }; };
                controller.Rebuild();
                string notice = controller.GetCompatibilityNotice(Id);

                Assert.That(notice, Does.Contain(dependencyId + " requires at least 1.0.0; installed 0.9.0."));
                Assert.That(controller.GetCompatibilityNotice(Id), Is.SameAs(notice));
                Assert.That(reads, Is.EqualTo(1));

                Set(dependency, "m_Version", "1.0.0");
                controller.Rebuild();
                Assert.That(controller.Entries.Single(), Is.SameAs(entry));
                Assert.That(controller.GetCompatibilityNotice(Id), Is.Empty);
                Assert.That(reads, Is.EqualTo(2));
            }
        }

        /// <summary>Read-only requests survive a busy Editor without multiplying remote catalogue or package checks.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task BusyRefreshAndDeferredCheckCoalesceAndResume()
        {
            using (var fixture = new MetadataFixture())
            {
                bool busy = true;
                var idle = new TaskCompletionSource<bool>();
                fixture.Controller.ExternalBusyReasonForTests = () => busy ? "Unity is importing assets." : null;
                fixture.Controller.IdleDelayForTests = token => idle.Task;
                Task refresh = fixture.Controller.RefreshAndCheck();
                Task duplicate = fixture.Controller.RefreshAndCheck();
                Task deferred = fixture.Controller.Check(fixture.Controller.Entries);
                Assert.That(fixture.Controller.PendingMetadata, Is.True);
                Assert.That(fixture.Controller.Checking, Is.False);
                Assert.That(fixture.Controller.MetadataWaitReason, Does.Contain("importing"));
                Assert.That(fixture.Reads, Is.Zero); Assert.That(fixture.Checks, Is.Zero);
                busy = false; idle.SetResult(true);
                await Task.WhenAll(refresh, duplicate, deferred);
                Assert.That(fixture.Reads, Is.EqualTo(1)); Assert.That(fixture.Checks, Is.EqualTo(1));
                Assert.That(fixture.Controller.PendingMetadata, Is.False);
                Assert.That(fixture.Controller.CheckResultMessage, Does.Contain("Checked 1 package"));
            }
        }

        /// <summary>Import starting during download must not drop the check or verify a replaced card object.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task PostRefreshWaitChecksTheCurrentCard()
        {
            using (var fixture = new MetadataFixture())
            {
                bool busy = false;
                var idle = new TaskCompletionSource<bool>();
                fixture.Controller.ExternalBusyReasonForTests = () => busy ? "Documentation is updating." : null;
                fixture.Controller.IdleDelayForTests = token => idle.Task;
                fixture.Read = token => { busy = true; return Task.FromResult(fixture.Json); };
                Task refresh = fixture.Controller.RefreshAndCheck();
                Assert.That(fixture.Reads, Is.EqualTo(1)); Assert.That(fixture.Checks, Is.Zero);
                var retired = fixture.Controller.Entries.Single();
                var current = Entry();
                fixture.Controller.Entries.Clear(); fixture.Controller.Entries.Add(current);
                busy = false; idle.SetResult(true); await refresh;
                Assert.That(fixture.CheckedEntry, Is.SameAs(current));
                Assert.That(retired.LastChecked, Is.Null);
                Assert.That(current.LastChecked, Is.Not.Null);
            }
        }

        /// <summary>Explicit card requests retain IDs, rather than old mutable card references, while waiting.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task WaitingSelectedCheckUsesCurrentInventoryAndMergesDuplicates()
        {
            using (var fixture = new MetadataFixture())
            {
                bool busy = true;
                var idle = new TaskCompletionSource<bool>();
                fixture.Controller.ExternalBusyReasonForTests = () => busy ? "Unity is compiling scripts." : null;
                fixture.Controller.IdleDelayForTests = token => idle.Task;
                var retired = fixture.Controller.Entries.Single();
                Task check = fixture.Controller.Check(new[] { retired });
                Task duplicate = fixture.Controller.Check(new[] { retired });
                var current = Entry();
                fixture.Controller.Entries.Clear(); fixture.Controller.Entries.Add(current);
                busy = false; idle.SetResult(true); await Task.WhenAll(check, duplicate);
                Assert.That(fixture.Reads, Is.Zero); Assert.That(fixture.Checks, Is.EqualTo(1));
                Assert.That(fixture.CheckedEntry, Is.SameAs(current));
                Assert.That(retired.LastChecked, Is.Null);
            }
        }

        /// <summary>A bounded wait ends as a warning, not an invented metadata failure or a successful catalogue-only result.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task MetadataWaitTimeoutRetainsExplicitWarningAndFreshCheckClearsIt()
        {
            using (var fixture = new MetadataFixture())
            {
                fixture.Controller.ExternalBusyReasonForTests = () => "Documentation requires its tools.";
                fixture.Controller.MetadataIdleTimeoutForTests = TimeSpan.Zero;
                await fixture.Controller.RefreshAndCheck();
                Assert.That(fixture.Reads, Is.Zero); Assert.That(fixture.Checks, Is.Zero);
                Assert.That(fixture.Controller.PendingMetadata, Is.False);
                Assert.That(fixture.Controller.ActionNoticeHeading, Is.EqualTo("Update Check Not Started"));
                Assert.That(fixture.Controller.ActionNoticeMessage, Does.Contain("timed out").And.Contain("requires its tools"));
                Assert.That(fixture.Controller.CheckFailed, Is.False);
                fixture.Controller.ExternalBusyReasonForTests = () => null;
                await fixture.Controller.Check(fixture.Controller.Entries);
                Assert.That(fixture.Controller.ActionNoticeUtcTicks, Is.Zero);
                Assert.That(fixture.Checks, Is.EqualTo(1));
            }
        }

        /// <summary>Closing a controller cancels queued reads and cannot publish progress into a reopened window.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task DisposeCancelsWaitingAndSuppressesLateInFlightProgress()
        {
            using (var fixture = new MetadataFixture())
            {
                int notifications = 0;
                fixture.Controller.Changed += () => notifications++;
                fixture.Controller.ExternalBusyReasonForTests = () => "Unity is importing assets.";
                fixture.Controller.IdleDelayForTests = token => Task.Delay(Timeout.Infinite, token);
                Task waiting = fixture.Controller.RefreshAndCheck();
                fixture.Controller.Dispose(); int before = notifications;
                await waiting;
                Assert.That(fixture.Reads, Is.Zero); Assert.That(fixture.Checks, Is.Zero);
                Assert.That(notifications, Is.EqualTo(before));
                Assert.That(fixture.Controller.Message, Does.Contain("cancelled"));
            }
            using (var fixture = new MetadataFixture())
            {
                Action progress = null;
                var transport = new TaskCompletionSource<bool>();
                fixture.Controller.CheckForTests = (entry, changed, token) => { progress = changed; return transport.Task; };
                int notifications = 0;
                fixture.Controller.Changed += () => notifications++;
                Task check = fixture.Controller.Check(fixture.Controller.Entries);
                fixture.Controller.Dispose(); int before = notifications;
                progress(); transport.SetResult(true); await check;
                Assert.That(notifications, Is.EqualTo(before));
                Assert.That(fixture.Controller.Checking, Is.False);
                await fixture.Controller.RefreshAndCheck();
                Assert.That(fixture.Reads, Is.Zero);
            }
        }

        /// <summary>A deferred mutation denied by a new busy state is never queued and leaves visible retry guidance.</summary>
        [Test] public void BlockedOrNoLongerEligibleUpdateDoesNotAskOrCreateAJob()
        {
            using (var fixture = new MetadataFixture())
            {
                int confirmations = 0, notifications = 0;
                fixture.Controller.Confirm = (title, message, yes, no) => { confirmations++; return false; };
                fixture.Controller.Changed += () => notifications++;
                string record = JsonUtility.ToJson(PackageOperations.instance.Record);
                fixture.Controller.ExternalBusyReasonForTests = () => "Unity is importing assets.";
                fixture.Controller.InstallOrUpdate(fixture.Controller.Entries, true);
                Assert.That(fixture.Controller.Message, Does.Contain("Update not started").And.Contain("importing"));
                Assert.That(fixture.Controller.ActionNoticeUtcTicks, Is.GreaterThan(0));
                fixture.Controller.ExternalBusyReasonForTests = () => null;
                fixture.Controller.InstallOrUpdate(fixture.Controller.Entries, true);
                Assert.That(fixture.Controller.Message, Does.Contain("not started").And.Contain("verified actionable source"));
                Assert.That(confirmations, Is.Zero); Assert.That(notifications, Is.EqualTo(2));
                Assert.That(JsonUtility.ToJson(PackageOperations.instance.Record), Is.EqualTo(record));
            }
        }

        /// <summary>Deferred actions use the current visible card, even when the captured card retained an older verified target.</summary>
        [Test] public void DeferredUpdateRejectsRetiredVerifiedCard()
        {
            using (var fixture = new MetadataFixture())
            {
                var retired = fixture.Controller.Entries.Single();
                retired.UpdateState = UPDATE_STATE.AVAILABLE; retired.TargetSource = Url + "#" + _new;
                retired.TargetCommit = _new; retired.AvailableVersion = "0.5.2";
                var current = Entry(); current.UpdateState = UPDATE_STATE.UP_TO_DATE;
                fixture.Controller.Entries.Clear(); fixture.Controller.Entries.Add(current);
                int confirmations = 0, dispatches = 0;
                fixture.Controller.Confirm = (title, message, yes, no) => { confirmations++; return true; };
                fixture.Controller.BeginForTests = (jobs, confirmed) => { dispatches++; return true; };
                fixture.Controller.InstallOrUpdate(new[] { retired }, true);
                Assert.That(confirmations, Is.Zero); Assert.That(dispatches, Is.Zero);
                Assert.That(fixture.Controller.Message, Does.Contain("not started").And.Contain("verified actionable source"));
            }
        }

        /// <summary>The accepted dialog cannot authorize a different target or an obsolete card after a reentrant refresh.</summary>
        /// <param name="change">Caller-supplied string input selecting the change for this operation.</param>
        [TestCase("unverified")]
        [TestCase("different target")]
        [TestCase("replaced card")]
        public void ConfirmationChangeRejectsDispatchInsteadOfUsingCatalogueFallback(string change)
        {
            using (var fixture = new MetadataFixture())
            {
                var entry = fixture.Controller.Entries.Single();
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.TargetSource = Url + "#" + _new;
                entry.TargetCommit = _new; entry.AvailableVersion = "0.5.2";
                int confirmations = 0, dispatches = 0;
                fixture.Controller.BeginForTests = (jobs, confirmed) => { dispatches++; return true; };
                fixture.Controller.Confirm = (title, message, yes, no) =>
                {
                    confirmations++;
                    Assert.That(message, Does.Contain("0.5.1 → 0.5.2"));
                    if (change == "unverified") { entry.TargetSource = null; entry.UpdateState = UPDATE_STATE.FAILED; }
                    else if (change == "different target") entry.TargetSource = Url + "#changed";
                    else { fixture.Controller.Entries.Clear(); fixture.Controller.Entries.Add(Entry()); }
                    return true;
                };
                fixture.Controller.InstallOrUpdate(new[] { entry }, true);
                Assert.That(confirmations, Is.EqualTo(1)); Assert.That(dispatches, Is.Zero);
                Assert.That(fixture.Controller.Message, Does.Contain("not started").And.Contain("changed while confirmation was open"));
            }
        }

        /// <summary>A refused operation start is explicit even after a valid confirmation, with no automatic retry.</summary>
        [Test] public void ConfirmedOperationRefusalProducesRetryNotice()
        {
            using (var fixture = new MetadataFixture())
            {
                var entry = fixture.Controller.Entries.Single();
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.TargetSource = Url + "#" + _new;
                entry.TargetCommit = _new; entry.AvailableVersion = "0.5.2";
                int attempts = 0;
                fixture.Controller.Confirm = (title, message, yes, no) => true;
                fixture.Controller.BeginForTests = (jobs, confirmed) =>
                {
                    attempts++; Assert.That(confirmed, Is.True);
                    Assert.That(jobs.Single().source, Is.EqualTo(Url + "#" + _new));
                    return false;
                };
                fixture.Controller.InstallOrUpdate(new[] { entry }, true);
                Assert.That(attempts, Is.EqualTo(1));
                Assert.That(fixture.Controller.Message, Does.Contain("not started").And.Contain("did not accept").And.Contain("again"));
            }
        }

        /// <summary>Closing from a preparation notification cancels before any package transport is invoked.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task DisposeDuringPreparingStageDoesNotStartMetadataTransport()
        {
            using (var fixture = new MetadataFixture())
            {
                fixture.Controller.Changed += () => { if (fixture.Controller.Checking) fixture.Controller.Dispose(); };
                await fixture.Controller.Check(fixture.Controller.Entries);
                Assert.That(fixture.Checks, Is.Zero);
                Assert.That(fixture.Controller.PendingMetadata, Is.False);
            }
        }

        /// <summary>A package-triggered recheck must not erase a rejected user action; an explicit retry clears it.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task AutomaticCheckRetainsRejectedUpdateUntilExplicitCheck()
        {
            using (var fixture = new MetadataFixture())
            {
                fixture.Controller.ExternalBusyReasonForTests = () => "A package operation is in progress.";
                fixture.Controller.InstallOrUpdate(fixture.Controller.Entries, true);
                string notice = fixture.Controller.ActionNoticeMessage;
                long timestamp = fixture.Controller.ActionNoticeUtcTicks;
                fixture.Controller.ExternalBusyReasonForTests = () => null;
                await fixture.Controller.CheckAfterPackageChange();
                Assert.That(fixture.Checks, Is.EqualTo(1));
                Assert.That(fixture.Controller.CheckResultMessage, Does.Contain("Checked 1 package"));
                Assert.That(fixture.Controller.ActionNoticeUtcTicks, Is.EqualTo(timestamp));
                Assert.That(fixture.Controller.ActionNoticeMessage, Is.EqualTo(notice));
                Assert.That(fixture.Controller.Message, Is.EqualTo(notice));
                await fixture.Controller.Check(fixture.Controller.Entries);
                Assert.That(fixture.Controller.ActionNoticeUtcTicks, Is.Zero);
                Assert.That(fixture.Checks, Is.EqualTo(2));
            }
        }

        /// <summary>Asserts automatic Updates Use Verified Jobs Without Opening Manual Dialog using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task AutomaticUpdatesRefuseEvenVerifiedJobsWithoutOpeningManualDialog()
        {
            using (var fixture = new MetadataFixture())
            {
                await fixture.Controller.Check(fixture.Controller.Entries);
                var entry = fixture.Controller.Entries.Single();
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "0.5.2";
                entry.TargetSource = Url + "#" + _new; entry.TargetCommit = _new;
                fixture.Controller.Confirm = (a, b, c, d) => throw new Exception("Automatic opt-in must not open the manual dialog.");
                PackageJob[] jobs = null;
                fixture.Controller.BeginForTests = (selected, confirmed) => { Assert.That(confirmed, Is.True); jobs = selected.ToArray(); return true; };
                Assert.That(fixture.Controller.UpdateAutomatically(() => throw new Exception("Consent callbacks are no longer consulted.")), Is.False);
                Assert.That(jobs, Is.Null);
                Assert.That(fixture.Controller.ActionNoticeMessage, Does.Contain("Automatic updates are unavailable"));
            }
        }

        /// <summary>Asserts revoked Automatic Consent Never Queues Work using isolated fixture state.</summary>
        /// <param name="revokeDuringPlanning">Caller-supplied bool input selecting the revoke during planning for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase(false)] [TestCase(true)]
        public async Task RevokedAutomaticConsentNeverQueuesWork(bool revokeDuringPlanning)
        {
            using (var fixture = new MetadataFixture())
            {
                await fixture.Controller.Check(fixture.Controller.Entries);
                var entry = fixture.Controller.Entries.Single();
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "0.5.2"; entry.TargetSource = Url + "#" + _new;
                int calls = 0, starts = 0;
                fixture.Controller.BeginForTests = (jobs, confirmed) => { starts++; return true; };
                Assert.That(fixture.Controller.UpdateAutomatically(() => revokeDuringPlanning && ++calls == 1), Is.False);
                Assert.That(starts, Is.Zero);
            }
        }

        /// <summary>Asserts automatic Updates Never Accept Unverified Or Warning Sources using isolated fixture state.</summary>
        /// <param name="state">Caller-supplied UPDATE_STATE input selecting the state for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase(UPDATE_STATE.VERSION_WARNING)] [TestCase(UPDATE_STATE.UNKNOWN)] [TestCase(UPDATE_STATE.FAILED)]
        public async Task AutomaticUpdatesNeverAcceptUnverifiedOrWarningSources(UPDATE_STATE state)
        {
            using (var fixture = new MetadataFixture())
            {
                await fixture.Controller.Check(fixture.Controller.Entries);
                var entry = fixture.Controller.Entries.Single();
                entry.UpdateState = state; entry.AvailableVersion = "0.5.2"; entry.TargetSource = Url + "#" + _new;
                fixture.Controller.BeginForTests = (jobs, confirmed) => throw new Exception("No request is allowed.");
                fixture.Controller.Confirm = (a,b,c,d) => throw new Exception("No automatic warning confirmation is allowed.");
                Assert.That(fixture.Controller.UpdateAutomatically(() => true), Is.False);
            }
        }

        /// <summary>Asserts automatic Updates Preserve Local Sources And Leave Uninstalled Bricks Alone using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task AutomaticUpdatesPreserveLocalSourcesAndLeaveUninstalledBricksAlone()
        {
            using (var fixture = new MetadataFixture())
            {
                await fixture.Controller.Check(fixture.Controller.Entries);
                var entry = fixture.Controller.Entries.Single();
                entry.Installed = Package("0.5.1", _old, "file:test", PackageSource.Local);
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "0.5.2"; entry.TargetSource = Url + "#" + _new;
                fixture.Controller.BeginForTests = (jobs, confirmed) => throw new Exception("Local sources must be preserved.");
                Assert.That(fixture.Controller.UpdateAutomatically(() => true), Is.False);
                entry.Installed = null;
                Assert.That(fixture.Controller.UpdateAutomatically(() => true), Is.False);
            }
        }

        /// <summary>Refreshing catalogue data alone must not imply that installed-package availability was checked.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task CatalogueOnlyRefreshDoesNotCheckPackagesOrClaimACheckResult()
        {
            using (var fixture = new MetadataFixture())
            {
                await fixture.Controller.RefreshCatalogue();
                Assert.That(fixture.Reads, Is.EqualTo(1));
                Assert.That(fixture.Checks, Is.Zero);
                Assert.That(fixture.Controller.CheckCompletedUtcTicks, Is.Zero);
                Assert.That(fixture.Controller.Message, Does.StartWith("Catalogue refreshed"));
            }
        }

        /// <summary>Retains schema-3 saved settings without treating them as current update authority.</summary>
        [Test] public void SavedSchemaThreeConsentIsRetainedButCannotAuthorizeUpdates()
        {
            string path = Path.Combine(Path.GetTempPath(), "GeurtsLegacyConsent-" + Guid.NewGuid().ToString("N"));
            var store = new BrickSettingsStore(path);
            try
            {
                store.Save(BrickHost.GodId, new GodDependencySettings { autoUpdateOnOpen = true, automaticUpdateTargetConsent = "commandments_schema_3", autoRefreshCatalogueOnOpen = true });
                var list = new DependencyList(store);
                Assert.That(list.AutoUpdateOnOpen, Is.False);
                Assert.That(list.AutoRefreshCatalogueOnOpen, Is.True);
                Assert.That(store.Load<GodDependencySettings>(BrickHost.GodId).autoUpdateOnOpen, Is.True);
                Assert.Throws<InvalidOperationException>(() => list.AutoUpdateOnOpen = true);
                Assert.That(new DependencyList(store).AutoUpdateOnOpen, Is.False);
            }
            finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
        }

        /// <summary>Asserts automatic Preference Defaults Off And Preserves Dependency Settings using isolated fixture state.</summary>
        [Test] public void AutomaticPreferenceDefaultsOffAndPreservesDependencySettings()
        {
            string path = Path.Combine(Path.GetTempPath(), "GeurtsAutoSettings-" + Guid.NewGuid().ToString("N"));
            var store = new BrickSettingsStore(path);
            var list = new DependencyList(store);
            try
            {
                Assert.That(list.AutoUpdateOnOpen, Is.False);
                Assert.That(list.AutoRefreshCatalogueOnOpen, Is.False);
                Assert.That(Directory.Exists(path), Is.False);
                list.Add(AssetDependency.Create("Example", "123456", "Example.Assembly"));
                Assert.Throws<InvalidOperationException>(() => list.AutoUpdateOnOpen = true);
                Assert.That(list.AutoRefreshCatalogueOnOpen, Is.False);
                list.AutoRefreshCatalogueOnOpen = true;
                list.Add(AssetDependency.Create("Second", "123457", "Second.Assembly"));
                var reopened = new DependencyList(new BrickSettingsStore(path));
                Assert.That(reopened.AutoUpdateOnOpen, Is.False);
                Assert.That(reopened.AutoRefreshCatalogueOnOpen, Is.True);
                Assert.That(reopened.Read().Length, Is.EqualTo(4));
                reopened.AutoUpdateOnOpen = false;
                Assert.That(reopened.AutoRefreshCatalogueOnOpen, Is.True);
                reopened.AutoRefreshCatalogueOnOpen = false;
                Assert.That(new DependencyList(store).AutoUpdateOnOpen, Is.False);
                Assert.That(new DependencyList(store).AutoRefreshCatalogueOnOpen, Is.False);
                Assert.That(reopened.Read().Length, Is.EqualTo(4));
            }
            finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
        }

        /// <summary>Allows the independent recovery owner to update explicitly while dependent source admission needs repair.</summary>
        [Test] public void CoreOnlyRepairRemainsAvailableWithIncompatibleVendorSources()
        {
            using (var fixture = new MetadataFixture())
            {
                const string core = "com.geurts.gameforge.compatibility";
                var entry = fixture.Controller.Entries.Single();
                entry.Catalogue.id = core; Set(entry.Installed, "m_Name", core);
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "0.5.2";
                entry.TargetSource = "https://github.com/Geurtsy/com.geurts.gameforge.compatibility.git#" + _new;
                entry.TargetCommit = _new;
                int checks = 0, confirmations = 0, dispatches = 0;
                fixture.Controller.RequiredToolProblemForTests = () => { checks++; return "Vendor source needs preparation."; };
                fixture.Controller.Confirm = (title, message, yes, no) => { confirmations++; return true; };
                fixture.Controller.BeginForTests = (jobs, confirmed) => { Assert.That(confirmed, Is.True); Assert.That(jobs.Single().id, Is.EqualTo(core)); dispatches++; return true; };
                fixture.Controller.InstallOrUpdate(new[] { entry }, true);
                Assert.That(checks, Is.Zero); Assert.That(confirmations, Is.EqualTo(1)); Assert.That(dispatches, Is.EqualTo(1));
            }
        }
        /// <summary>Requires fresh dependent admission after the review and refuses dispatch when the source context changes.</summary>
        [Test] public void CompatibilityLossDuringConfirmationPreventsDependentDispatch()
        {
            using (var fixture = new MetadataFixture())
            {
                var entry = fixture.Controller.Entries.Single();
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "0.5.2";
                entry.TargetSource = Url + "#" + _new; entry.TargetCommit = _new;
                bool admitted = true; int checks = 0, dispatches = 0;
                fixture.Controller.RequiredToolProblemForTests = () => { checks++; return admitted ? null : "Vendor source changed."; };
                fixture.Controller.Confirm = (title, message, yes, no) => { admitted = false; return true; };
                fixture.Controller.BeginForTests = (jobs, confirmed) => { dispatches++; return true; };
                fixture.Controller.InstallOrUpdate(new[] { entry }, true);
                Assert.That(checks, Is.EqualTo(2)); Assert.That(dispatches, Is.Zero);
                Assert.That(fixture.Controller.ActionNoticeMessage, Does.Contain("compatibility changed during review"));
            }
        }
        /// <summary>Catalogue refresh changes release metadata without starting package-source checks.</summary>
        [Test] public async Task CatalogueOnlyRefreshDoesNotCheckPackages()
        {
            using (var fixture = new MetadataFixture())
            {
                await fixture.Controller.RefreshCatalogue();
                Assert.That(fixture.Reads, Is.EqualTo(1)); Assert.That(fixture.Checks, Is.Zero);
                Assert.That(fixture.Controller.Busy, Is.False);
            }
        }

        /// <summary>A failed catalogue refresh stops before stale release verification and withdraws previously staged targets.</summary>
        [Test] public async Task FailedRefreshDoesNotCheckCachedPinsOrClaimCurrent()
        {
            using (var fixture = new MetadataFixture())
            {
                var entry = fixture.Controller.Entries.Single();
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.TargetSource = Url + "#" + _new; entry.AvailableVersion = "0.5.2";
                fixture.Read = token => Task.FromException<string>(new IOException("Controlled refresh failure"));
                await fixture.Controller.RefreshAndCheck();
                Assert.That(fixture.Checks, Is.Zero); Assert.That(fixture.Controller.Busy, Is.False);
                Assert.That(fixture.Controller.CheckUnavailable, Is.True);
                Assert.That(fixture.Controller.Entries.Single().UpdateState, Is.EqualTo(UPDATE_STATE.UNKNOWN));
                Assert.That(fixture.Controller.Entries.Single().TargetSource, Is.Null);
                Assert.That(fixture.Controller.ActionNoticeMessage, Does.Contain("Controlled refresh failure"));
                fixture.Read = token => Task.FromResult(fixture.Json);
                await fixture.Controller.RefreshAndCheck();
                Assert.That(fixture.Checks, Is.EqualTo(1)); Assert.That(fixture.Controller.CheckFailed, Is.False);
            }
        }

        /// <summary>A selected card refreshes release pins but never checks unrelated installed packages.</summary>
        [Test] public async Task SelectedRefreshChecksOnlyRequestedIdentity()
        {
            using (var fixture = new MetadataFixture())
            {
                var other = Package("0.44.2", _old); Set(other, "m_Name", BrickHost.GodId);
                fixture.Controller.InstalledPackagesForTests = () => new[] { Package("0.5.1", _old), other };
                fixture.Controller.Rebuild();
                await fixture.Controller.RefreshAndCheck(new[] { fixture.Controller.Entries.Single(item => item.Id == Id) });
                Assert.That(fixture.Reads, Is.EqualTo(1)); Assert.That(fixture.Checks, Is.EqualTo(1));
                Assert.That(fixture.Controller.Entries.Single(item => item.Id == BrickHost.GodId).LastChecked, Is.Null);
            }
        }

        /// <summary>Timeout retires an uncooperative package check so its late result cannot restore an update target.</summary>
        [Test] public async Task PackageTimeoutReleasesBusyAndRejectsLateProgress()
        {
            using (var fixture = new MetadataFixture())
            {
                var stalled = new TaskCompletionSource<bool>(); Action progress = null;
                var retired = fixture.Controller.Entries.Single();
                fixture.Controller.PackageCheckTimeoutForTests = TimeSpan.FromMilliseconds(20);
                fixture.Controller.CheckForTests = (entry, changed, token) => { progress = changed; return stalled.Task; };
                Task check = fixture.Controller.Check(fixture.Controller.Entries);
                Assert.That(await Task.WhenAny(check, Task.Delay(2000)), Is.SameAs(check)); await check;
                Assert.That(fixture.Controller.Busy, Is.False);
                var current = fixture.Controller.Entries.Single();
                Assert.That(current, Is.Not.SameAs(retired)); Assert.That(current.UpdateState, Is.EqualTo(UPDATE_STATE.FAILED));
                string message = fixture.Controller.Message;
                retired.AvailableVersion = "99.0.0"; retired.TargetSource = Url + "#" + _new;
                progress(); stalled.SetResult(true); await Task.Yield();
                Assert.That(current.TargetSource, Is.Null); Assert.That(current.CanUpdate, Is.False);
                Assert.That(fixture.Controller.Message, Is.EqualTo(message));
            }
        }

        /// <summary>An unexpected transport exception releases the request, retires its checking card and permits a fresh check.</summary>
        [Test] public async Task UnexpectedCheckFailureDoesNotLeaveACardChecking()
        {
            using (var fixture = new MetadataFixture())
            {
                fixture.Controller.CheckForTests = (entry, changed, token) => throw new IOException("Controlled unexpected transport failure");
                try { await fixture.Controller.Check(fixture.Controller.Entries); Assert.Fail("The failing request must report its exception."); }
                catch (IOException) { }
                Assert.That(fixture.Controller.Busy, Is.False);
                var entry = fixture.Controller.Entries.Single();
                Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.FAILED)); Assert.That(entry.TargetSource, Is.Null);
                fixture.Controller.CheckForTests = (current, changed, token) => { current.UpdateState = UPDATE_STATE.UP_TO_DATE; return Task.CompletedTask; };
                await fixture.Controller.Check(fixture.Controller.Entries);
                Assert.That(fixture.Controller.CheckFailed, Is.False);
            }
        }

        /// <summary>Explicit cancellation releases a stalled read-only refresh without closing God or starting package work.</summary>
        [Test] public async Task CancelRefreshReleasesBusyAndAllowsRetry()
        {
            using (var fixture = new MetadataFixture())
            {
                var stalled = new TaskCompletionSource<string>();
                fixture.Read = token => stalled.Task;
                Task refresh = fixture.Controller.RefreshCatalogue();
                Assert.That(fixture.Controller.CanCancelMetadata, Is.True);
                fixture.Controller.CancelMetadata();
                Assert.That(await Task.WhenAny(refresh, Task.Delay(2000)), Is.SameAs(refresh)); await refresh;
                Assert.That(fixture.Controller.Busy, Is.False); Assert.That(fixture.Controller.CanCancelMetadata, Is.False);
                Assert.That(fixture.Controller.ActionNoticeHeading, Does.Contain("Cancelled"));
                fixture.Read = token => Task.FromResult(fixture.Json);
                await fixture.Controller.RefreshCatalogue();
                stalled.SetResult("{\"schemaVersion\":99}"); await Task.Yield();
                Assert.That(fixture.Controller.Catalogue.Failed, Is.False); Assert.That(fixture.Checks, Is.Zero);
            }
        }

        /// <summary>Unconfirmed AI requests and empty explicit selections never construct a controller or start remote reads.</summary>
        [Test] public async Task BackgroundRequestsRequireCurrentAuthorizationAndExplicitScope()
        {
            int created = 0;
            BrickUpdateIntegration.ControllerForTests = () => { created++; throw new InvalidOperationException("Unexpected preparation"); };
            try
            {
                Assert.That((await BrickUpdateIntegration.UpdateAllAsync(false)).Started, Is.False);
                Assert.That((await BrickUpdateIntegration.UpdateAsync(Array.Empty<string>(), true)).Started, Is.False);
                Assert.That((await BrickUpdateIntegration.UpdateAsync(new[] { Id, Id }, true)).Started, Is.False);
                using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
                Assert.That((await BrickUpdateIntegration.UpdateAllAsync(true, cancelled.Token)).Started, Is.False);
                Assert.That(created, Is.Zero);
            }
            finally { BrickUpdateIntegration.ControllerForTests = null; }
        }

        /// <summary>AI preparation uses one checked selection and the persistent queue without displaying confirmation UI.</summary>
        /// <param name="all">Selects the explicit all-installed or named-package entry point.</param>
        [TestCase(false)] [TestCase(true)]
        public async Task BackgroundRequestsUseSharedPlannerAndReturnQueueReceipt(bool all)
        {
            using var fixture = new MetadataFixture();
            var controller = fixture.Controller;
            controller.RequiredToolProblemForTests = () => null;
            controller.Confirm = (title, detail, yes, no) => throw new InvalidOperationException("Foreground dialog forbidden");
            controller.CheckForTests = (entry, changed, token) => {
                fixture.Checks++; entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "0.5.2";
                entry.TargetSource = Url + "#" + _new; entry.TargetCommit = _new; entry.LastChecked = DateTime.UtcNow;
                changed(); return Task.CompletedTask;
            };
            var record = new OperationRecord { operationId = "background_fixture", state = OPERATION_STATE.RUNNING };
            int dispatched = 0;
            controller.BeginForTests = (jobs, confirmed) => {
                Assert.That(confirmed, Is.True); var job = jobs.Single();
                Assert.That(job.id, Is.EqualTo(Id)); Assert.That(job.commit, Is.EqualTo(_new));
                Assert.That(job.updating, Is.True); Assert.That(job.remove, Is.False);
                record.jobs = jobs.ToList(); dispatched++; return true;
            };
            BrickUpdateIntegration.ControllerForTests = () => controller;
            BrickUpdateIntegration.RecordForTests = () => record;
            try
            {
                var receipt = all ? await BrickUpdateIntegration.UpdateAllAsync(true) : await BrickUpdateIntegration.UpdateAsync(new[] { Id }, true);
                Assert.That(receipt.Started, Is.True, receipt.Detail);
                Assert.That(receipt.OperationId, Is.EqualTo(record.operationId));
                Assert.That(dispatched, Is.EqualTo(1)); Assert.That(fixture.Reads, Is.EqualTo(1)); Assert.That(fixture.Checks, Is.EqualTo(1));
                var snapshot = BrickUpdateIntegration.ReadStatus(receipt.OperationId);
                snapshot.jobs[0].version = "caller mutation"; snapshot.state = OPERATION_STATE.SUCCEEDED;
                Assert.That(record.state, Is.EqualTo(OPERATION_STATE.RUNNING)); Assert.That(record.jobs[0].version, Is.EqualTo("0.5.2"));
                record.state = OPERATION_STATE.FAILED; record.message = "Native request failed";
                Assert.That(BrickUpdateIntegration.ReadStatus(receipt.OperationId).state, Is.EqualTo(OPERATION_STATE.FAILED));
                Assert.That(BrickUpdateIntegration.ReadStatus("different_operation"), Is.Null);
            }
            finally { BrickUpdateIntegration.ControllerForTests = null; BrickUpdateIntegration.RecordForTests = null; }
        }

        /// <summary>Missing, current, failed and interrupted checks never dispatch unrelated or unverified package changes.</summary>
        /// <param name="scenario">The preparation boundary exercised by this request.</param>
        [TestCase("missing")] [TestCase("current")] [TestCase("failed")] [TestCase("cancelled")] [TestCase("refresh failed")]
        public async Task BackgroundPreparationPreservesNonActionableRequests(string scenario)
        {
            using var fixture = new MetadataFixture(); using var cancellation = new CancellationTokenSource();
            fixture.Controller.Confirm = (title, detail, yes, no) => throw new InvalidOperationException("Foreground dialog forbidden");
            int dispatches = 0;
            fixture.Controller.BeginForTests = (jobs, confirmed) => { dispatches++; return true; };
            if (scenario == "failed") fixture.Controller.CheckForTests = (entry, changed, token) => throw new IOException("Read failed");
            if (scenario == "refresh failed") fixture.Read = token => throw new IOException("Catalogue unavailable");
            if (scenario == "cancelled") fixture.Read = token => { cancellation.Cancel(); token.ThrowIfCancellationRequested(); return Task.FromResult(fixture.Json); };
            BrickUpdateIntegration.ControllerForTests = () => fixture.Controller;
            try
            {
                var receipt = await BrickUpdateIntegration.UpdateAsync(new[] { scenario == "missing" ? "com.geurts.gameforge.absent" : Id }, true, cancellation.Token);
                Assert.That(receipt.Started, Is.False); Assert.That(receipt.OperationId, Is.Empty);
                Assert.That(dispatches, Is.Zero); Assert.That(receipt.Detail, Is.Not.Empty);
                if (scenario == "missing") Assert.That(fixture.Reads, Is.Zero);
            }
            finally { BrickUpdateIntegration.ControllerForTests = null; }
        }

        /// <summary>Background dispatch retains stale-card, source, downgrade, compatibility and idle admission.</summary>
        /// <param name="scenario">The guard that must reject this frozen request.</param>
        [TestCase("local")] [TestCase("downgrade")] [TestCase("warning")] [TestCase("stale")] [TestCase("busy")] [TestCase("tools")]
        public async Task BackgroundDispatchRetainsHardGuardsWithoutDialogs(string scenario)
        {
            using var fixture = new MetadataFixture(); var controller = fixture.Controller;
            var entry = controller.Entries.Single(); entry.UpdateState = UPDATE_STATE.AVAILABLE;
            entry.TargetSource = Url + "#" + _new; entry.TargetCommit = _new; entry.AvailableVersion = "0.5.2";
            controller.RequiredToolProblemForTests = () => scenario == "tools" ? "Missing licensed tools" : null;
            controller.Confirm = (title, detail, yes, no) => throw new InvalidOperationException("Foreground dialog forbidden");
            int dispatches = 0; controller.BeginForTests = (jobs, confirmed) => { dispatches++; return true; };
            if (scenario == "local") entry.Installed = Package("0.5.1", null, "file:source", PackageSource.Local);
            if (scenario == "downgrade") entry.AvailableVersion = "0.4.0";
            if (scenario == "warning") entry.UpdateState = UPDATE_STATE.VERSION_WARNING;
            if (scenario == "stale") controller.Entries.Clear();
            if (scenario == "busy") controller.ExternalBusyReasonForTests = () => "Other package work";
            Assert.That(await controller.UpdateInBackgroundAsync(new[] { entry }, true), Is.False);
            Assert.That(dispatches, Is.Zero); Assert.That(controller.Message, Is.Not.Empty);
        }

        /// <summary>Owns the isolated catalogue and controller used by metadata queue and inventory tests.</summary>
        private sealed class MetadataFixture : IDisposable
        {
            private readonly string _path = Path.Combine(Path.GetTempPath(), "GeurtsMetadataWait-" + Guid.NewGuid().ToString("N"));
            internal readonly BrickManagerController Controller;
            internal readonly string Json = JsonUtility.ToJson(new BrickCatalogue { schemaVersion = 1, bricks = new[] { Entry().Catalogue } });
            internal int Reads, Checks;
            internal BrickEntry CheckedEntry;
            internal Func<CancellationToken, Task<string>> Read;

            /// <summary>Creates the local catalogue and substitutes controlled metadata readers and update checks.</summary>
            internal MetadataFixture()
            {
                Directory.CreateDirectory(_path);
                string cache = Path.Combine(_path, "catalogue.json"); File.WriteAllText(cache, Json);
                var catalogue = new CatalogueService(cache, Path.Combine(_path, "absent.json"), (url, token) =>
                { Reads++; return Read != null ? Read(token) : Task.FromResult(Json); });
                Controller = new BrickManagerController(catalogue, () => new[] { Package("0.5.1", _old) });
                Controller.ExternalBusyReasonForTests = () => null;
                Controller.CheckForTests = (entry, changed, token) =>
                {
                    token.ThrowIfCancellationRequested(); Checks++; CheckedEntry = entry;
                    entry.UpdateState = UPDATE_STATE.UP_TO_DATE; entry.LastChecked = DateTime.UtcNow;
                    entry.CheckMessage = "Verified by the isolated metadata fixture."; changed();
                    return Task.CompletedTask;
                };
            }

            /// <summary>Releases the controller and removes the temporary catalogue directory.</summary>
            public void Dispose() { Controller.Dispose(); Directory.Delete(_path, true); }
        }

        /// <summary>Asserts version Mismatch At Identical Commit Fails Instead Of Claiming Current using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task VersionMismatchAtIdenticalCommitFailsInsteadOfClaimingCurrent()
        {
            var entry = Entry("0.5.1", _new);
            await UpdateChecker.Check(entry, Remote());
            Assert.That(entry.UpdateState, Is.EqualTo(UPDATE_STATE.FAILED));
            Assert.That(entry.CheckMessage, Does.Contain("same Git commit"));
        }

        /// <summary>Asserts unsupported Packages Never Check Or Enable Release Replacement using isolated fixture state.</summary>
        /// <param name="source">Caller-supplied PackageSource input selecting the source for this operation.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [TestCase(PackageSource.Local)] [TestCase(PackageSource.Embedded)] [TestCase(PackageSource.Registry)]
        public async Task UnsupportedPackagesNeverCheckOrEnableReleaseReplacement(PackageSource source)
        {
            var entry = Entry(); entry.Installed = Package("0.18.0", null, "file:test", source);
            int reads = 0;
            await UpdateChecker.Check(entry, (url, token, accept) => { reads++; return Task.FromResult(""); });
            Assert.That(reads, Is.Zero); Assert.That(entry.TargetSource, Is.Null);
            Assert.That(entry.CanUpdate, Is.False);
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain("Only Git"));
        }

        /// <summary>Unknown and active checks explain the next step before an update can be selected.</summary>
        /// <param name="state">Caller-supplied UPDATE_STATE input selecting the state for this operation.</param>
        /// <param name="guidance">Caller-supplied string input selecting the guidance for this operation.</param>
        [TestCase(UPDATE_STATE.UNKNOWN, "Check for Updates")]
        [TestCase(UPDATE_STATE.CHECKING, "Wait for the check to finish")]
        public void UnverifiedUpdateExplainsHowToProceed(UPDATE_STATE state, string guidance)
        {
            var entry = Entry(); entry.UpdateState = state;
            Assert.That(BrickManagerController.PackageUpdateDisabledReason(entry), Does.Contain(guidance));
            Assert.That(entry.CanUpdate, Is.False);
        }

        /// <summary>Asserts progress Publishes Checking And Version Stages Before Completion using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task ProgressPublishesCheckingAndVersionStagesBeforeCompletion()
        {
            var entry = Entry(); var stages = new List<string>();
            var source = new TaskCompletionSource<string>();
            Task check = UpdateChecker.Check(entry, (url, token, accept) => url.EndsWith("/package.json")
                ? Remote()(url, token, accept) : source.Task, () => stages.Add(entry.CheckMessage));
            Assert.That(check.IsCompleted, Is.False);
            var status = BrickCardStatus.Read(entry, new OperationRecord());
            Assert.That(status.Busy, Is.True); Assert.That(status.Progress, Is.LessThan(0)); Assert.That(status.Tone, Is.EqualTo(CARD_TONE.BLUE));
            source.SetResult(_new); await check;
            Assert.That(stages.Any(text => text.Contains("Resolving Git")), Is.True);
            Assert.That(stages.Any(text => text.Contains("Reading package version")), Is.True);
            Assert.That(entry.LastChecked, Is.Not.Null);
        }

        /// <summary>Asserts different Catalogue Repository Does Not Redirect An Installed Pinned Package using isolated fixture state.</summary>
        [Test] public void DifferentCatalogueRepositoryDoesNotRedirectAnInstalledPinnedPackage()
        {
            var entry = Entry(source: Url + "#" + _new);
            entry.Catalogue.source = "https://github.com/Geurtsy/unrelated.git#" + _old;
            Assert.That(UpdateChecker.SelectSource(entry, out bool catalogue), Is.EqualTo(Url + "#" + _new));
            Assert.That(catalogue, Is.False);
        }

        /// <summary>A God-only update includes the checked provider upgrade and keeps provider-before-consumer ordering.</summary>
        [Test] public void GodOnlyUpdateQueuesVerifiedInsufficientDependencyBeforeGod()
        {
            var god = GodUpdate();
            var documentation = DocumentationUpdate();
            var selected = new Dictionary<string, BrickEntry> { { god.Id, god } };
            string[] warnings = BrickManagerController.AddDependencies(selected, new[] { god, documentation }, new[] { god.Installed, documentation.Installed });
            var ordered = BrickInventory.Order(selected.Values);
            Assert.That(warnings, Is.Empty);
            Assert.That(ordered.Select(entry => entry.Id), Is.EqualTo(new[] { Id, BrickHost.GodId }));
            Assert.That(selected[Id], Is.SameAs(documentation));
            Assert.That(documentation.TargetSource, Is.EqualTo(Url + "#" + _new));
            Assert.That(documentation.Installed.version, Is.EqualTo("0.7.0"), "Planning must not alter installed package metadata.");
            Assert.That(BrickManagerController.Compatibility(god, true, ordered), Does.Not.Contain("requires at least"));
        }

        /// <summary>Existing providers that already satisfy the consumer are not unnecessarily updated.</summary>
        /// <param name="installedVersion">Caller-supplied string input selecting the installed version for this operation.</param>
        [TestCase("0.8.0")]
        [TestCase("0.9.0")]
        public void SufficientDependencyIsNotAddedToGodOnlyUpdate(string installedVersion)
        {
            var god = GodUpdate();
            var documentation = DocumentationUpdate(installedVersion);
            var selected = new Dictionary<string, BrickEntry> { { god.Id, god } };
            Assert.That(BrickManagerController.AddDependencies(selected, new[] { god, documentation }, new[] { god.Installed, documentation.Installed }), Is.Empty);
            Assert.That(selected.Keys, Is.EquivalentTo(new[] { god.Id }));
        }

        /// <summary>Dependency expansion never implicitly replaces local, embedded or unsupported installed sources.</summary>
        /// <param name="source">Caller-supplied PackageSource input selecting the source for this operation.</param>
        [TestCase(PackageSource.Local)]
        [TestCase(PackageSource.Embedded)]
        [TestCase(PackageSource.Unknown)]
        public void DependencySourceRequiringExplicitChoiceIsPreservedAndExplained(PackageSource source)
        {
            var god = GodUpdate();
            var documentation = DocumentationUpdate(kind: source);
            var selected = new Dictionary<string, BrickEntry> { { god.Id, god } };
            string[] warnings = BrickManagerController.AddDependencies(selected, new[] { god, documentation }, new[] { god.Installed, documentation.Installed });
            Assert.That(selected.Keys, Is.EquivalentTo(new[] { god.Id }));
            Assert.That(warnings.Single(), Does.Contain(Id).And.Contain("Update this dependency first").And.Contain("compilation errors").And.Contain("Cancel"));
            Assert.That(documentation.Installed.source, Is.EqualTo(source));
        }

        /// <summary>An unavailable or unchecked target remains an explicit compatibility decision rather than an automatic install.</summary>
        /// <param name="state">Caller-supplied UPDATE_STATE input selecting the state for this operation.</param>
        [TestCase(UPDATE_STATE.UNKNOWN)]
        [TestCase(UPDATE_STATE.FAILED)]
        [TestCase(UPDATE_STATE.UP_TO_DATE)]
        public void UnverifiedDependencyUpdateIsNotQueuedAndHasContinueCancelWarning(UPDATE_STATE state)
        {
            var god = GodUpdate();
            var documentation = DocumentationUpdate();
            documentation.UpdateState = state;
            var selected = new Dictionary<string, BrickEntry> { { god.Id, god } };
            string[] warnings = BrickManagerController.AddDependencies(selected, new[] { god, documentation }, new[] { god.Installed, documentation.Installed });
            Assert.That(selected.ContainsKey(Id), Is.False);
            Assert.That(warnings.Single(), Does.Contain("No verified actionable update").And.Contain("Continuing can leave compilation errors"));
        }

        /// <summary>A checked upgrade is insufficient when its actual target version still falls below the consumer's requirement.</summary>
        [Test] public void TooOldDependencyTargetIsNotAutomaticallyQueued()
        {
            var god = GodUpdate();
            var documentation = DocumentationUpdate();
            documentation.AvailableVersion = "0.7.5";
            var selected = new Dictionary<string, BrickEntry> { { god.Id, god } };
            Assert.That(BrickManagerController.AddDependencies(selected, new[] { god, documentation }, new[] { god.Installed, documentation.Installed }).Single(),
                Does.Contain("0.8.0").And.Contain("Update this dependency first"));
            Assert.That(selected.ContainsKey(Id), Is.False);
        }

        /// <summary>An explicitly selected dependency source is retained, with a warning if its selected target is insufficient.</summary>
        [Test] public void ExplicitlySelectedInsufficientDependencyIsPreservedAndWarned()
        {
            var god = GodUpdate();
            var documentation = DocumentationUpdate();
            documentation.AvailableVersion = "0.7.5";
            documentation.TargetSource = Url + "#supported-legacy";
            var selected = new Dictionary<string, BrickEntry> { { god.Id, god }, { documentation.Id, documentation } };
            string[] warnings = BrickManagerController.AddDependencies(selected, new[] { god, documentation }, new[] { god.Installed, documentation.Installed });
            Assert.That(selected[Id].TargetSource, Is.EqualTo(Url + "#supported-legacy"));
            Assert.That(warnings.Single(), Does.Contain("selected target 0.7.5").And.Contain("compilation errors"));
        }

        /// <summary>Cancelling the combined dependency confirmation starts no request and preserves manifests and settings.</summary>
        [Test] public void CancellingGodAndDependencyUpdatePreservesPackageFilesAndSettings()
        {
            var god = GodUpdate();
            var documentation = DocumentationUpdate();
            var controller = new BrickManagerController { InstalledPackagesForTests = () => new[] { god.Installed, documentation.Installed } };
            controller.Entries.Clear(); controller.Entries.Add(god); controller.Entries.Add(documentation);
            string[] paths = { Path.Combine(CatalogueService.ProjectRoot, "Packages/manifest.json"), Path.Combine(CatalogueService.ProjectRoot, "Packages/packages-lock.json"),
                Path.Combine(CatalogueService.ProjectRoot, "ProjectSettings/GeurtsGameForge/" + BrickHost.GodId + ".json"),
                Path.Combine(CatalogueService.ProjectRoot, "ProjectSettings/GeurtsGameForge/" + Id + ".json") };
            var before = paths.Select(path => File.Exists(path) ? File.ReadAllBytes(path) : null).ToArray();
            int confirmations = 0;
            string confirmationText = null, acceptLabel = null, cancelLabel = null;
            controller.Confirm = (title, message, accept, cancel) =>
            {
                confirmations++;
                confirmationText = message; acceptLabel = accept; cancelLabel = cancel;
                return false;
            };
            Assert.That(controller.Busy, Is.False);
            controller.InstallOrUpdate(new[] { god }, true);
            Assert.That(confirmations, Is.EqualTo(1), controller.Message);
            Assert.That(confirmationText, Does.Contain("0.7.0 → 0.8.0").And.Contain("0.5.0 → 0.6.2"));
            Assert.That(confirmationText.IndexOf(documentation.Name, StringComparison.Ordinal), Is.LessThan(confirmationText.IndexOf(god.Name, StringComparison.Ordinal)));
            Assert.That(confirmationText, Does.Not.Contain("requires at least"), "The verified queued provider satisfies the consumer already.");
            Assert.That(acceptLabel, Is.EqualTo("Update")); Assert.That(cancelLabel, Is.EqualTo("Cancel"));
            Assert.That(PackageOperations.instance.Busy, Is.False);
            Assert.That(PackageOperations.instance.Record.state, Is.EqualTo(OPERATION_STATE.CANCELLED));
            Assert.That(PackageOperations.instance.Record.jobs, Is.Empty);
            for (int index = 0; index < paths.Length; index++)
                Assert.That(File.Exists(paths[index]) ? File.ReadAllBytes(paths[index]) : null, Is.EqualTo(before[index]), paths[index]);
        }

        /// <summary>Creates an eligible Commandments update with the selected installed version and source type.</summary>
        private static BrickEntry DocumentationUpdate(string installedVersion = "0.7.0", PackageSource kind = PackageSource.Git)
        {
            var entry = Entry(installedVersion, _old, Url + "#" + _old);
            entry.Installed = Package(installedVersion, _old, Url + "#" + _old, kind);
            entry.Catalogue.version = entry.AvailableVersion = "0.8.0";
            entry.Catalogue.source = entry.TargetSource = Url + "#" + _new;
            entry.TargetCommit = _new; entry.UpdateState = UPDATE_STATE.AVAILABLE;
            return entry;
        }

        /// <summary>Creates an eligible God update that declares a minimum Commandments version.</summary>
        private static BrickEntry GodUpdate()
        {
            const string source = "https://github.com/Geurtsy/GeurtsGameForge.git?path=/Packages/com.geurts.gameforge.god";
            var installed = Package("0.5.0", _old, source + "#" + _old);
            Set(installed, "m_Name", BrickHost.GodId); Set(installed, "m_DisplayName", "Geurts Game Forge God");
            Set(installed, "m_PackageId", BrickHost.GodId + "@" + source + "#" + _old);
            return new BrickEntry { Installed = installed, AvailableVersion = "0.6.2", TargetSource = source + "#" + _new,
                TargetCommit = _new, UpdateState = UPDATE_STATE.AVAILABLE,
                Catalogue = new CatalogueEntry { id = BrickHost.GodId, name = "Geurts Game Forge God", version = "0.6.2", released = true,
                    sourceKind = "git", source = source + "#" + _new,
                    dependencies = new[] { new CatalogueDependency { id = Id, minimumVersion = "0.8.0" } } } };
        }

        /// <summary>Asserts git Process Arguments Retain Spaces Quotes And Trailing Slashes using isolated fixture state.</summary>
        /// <param name="value">The string value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <param name="expected">Caller-supplied string input selecting the expected for this operation.</param>
        [TestCase("release branch", "\"release branch\"")]
        [TestCase("release\"name", "\"release\\\"name\"")]
        [TestCase("folder\\", "\"folder\\\\\"")]
        public void GitProcessArgumentsRetainSpacesQuotesAndTrailingSlashes(string value, string expected)
        { Assert.That(GitCredentialMetadata.Quote(value), Is.EqualTo(expected)); }

        /// <summary>Asserts git Metadata Reader Accepts Small Results And Rejects Oversized Responses using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task GitMetadataReaderAcceptsSmallResultsAndRejectsOversizedResponses()
        {
            using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("package metadata")))
            using (var reader = new StreamReader(stream))
                Assert.That(await GitCredentialMetadata.ReadBounded(reader), Is.EqualTo("package metadata"));
            using (var stream = new MemoryStream(new byte[262145]))
            using (var reader = new StreamReader(stream))
                Assert.ThrowsAsync<IOException>(() => GitCredentialMetadata.ReadBounded(reader));
        }

        /// <summary>Asserts card Separates Active Queued Completed And Failed Jobs Across Record Reload using isolated fixture state.</summary>
        [Test] public void CardSeparatesActiveQueuedCompletedAndFailedJobsAcrossRecordReload()
        {
            var entry = Entry();
            var record = new OperationRecord { state = OPERATION_STATE.RUNNING, index = 0, message = "Resolving and installing…" };
            record.jobs.Add(new PackageJob { id = BrickHost.GodId });
            record.jobs.Add(new PackageJob { id = Id, name = entry.Name });
            var status = BrickCardStatus.Read(entry, record);
            Assert.That(status.Label, Is.EqualTo("QUEUED")); Assert.That(status.Busy, Is.True);
            record.index = 1;
            Assert.That(BrickCardStatus.Read(entry, record).Label, Is.EqualTo("INSTALLING"));
            record.state = OPERATION_STATE.FAILED; record.message = "Network unavailable";
            Assert.That(BrickCardStatus.Read(entry, record).Message, Is.EqualTo("Network unavailable"));
            record.state = OPERATION_STATE.SUCCEEDED; record.index = 2; entry.UpdateState = UPDATE_STATE.UP_TO_DATE;
            var reloaded = JsonUtility.FromJson<OperationRecord>(JsonUtility.ToJson(record));
            status = BrickCardStatus.Read(entry, reloaded);
            Assert.That(status.Tone, Is.EqualTo(CARD_TONE.GREEN)); Assert.That(status.Progress, Is.EqualTo(1));
            Assert.That(status.Message, Does.Contain("completed successfully"));
        }

        /// <summary>Asserts compatibility Text Does Not Duplicate The Cards Version Warning using isolated fixture state.</summary>
        [Test] public void CompatibilityTextDoesNotDuplicateTheCardsVersionWarning()
        {
            var entry = Entry(); entry.UpdateState = UPDATE_STATE.VERSION_WARNING; entry.CheckMessage = "Review Git history.";
            Assert.That(BrickManagerController.Compatibility(entry), Does.Contain(entry.CheckMessage));
            Assert.That(BrickManagerController.Compatibility(entry, false), Does.Not.Contain(entry.CheckMessage));
        }

        /// <summary>Asserts odin Window Can Repaint Every Status And Defers Actions Until Layout Ends using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator OdinWindowCanRepaintEveryStatusAndDefersActionsUntilLayoutEnds()
        {
            var window = EditorWindow.GetWindow<BrickManagerWindow>();
            window.position = new Rect(40, 40, 700, 900); window.Show();
            try
            {
                var controller = (BrickManagerController)typeof(BrickManagerWindow).GetField("_controller", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
                if (!controller.Entries.Any(item => item.IsPlanned)) controller.Entries.Add(PlannedCatalogueTests.Planned());
                Set(window, "_expandedCatalogueEntries", controller.Entries.Select(item => item.Id).ToList());
                foreach (UPDATE_STATE state in Enum.GetValues(typeof(UPDATE_STATE)))
                {
                    foreach (var item in controller.Entries) { item.UpdateState = state; item.CheckMessage = "Status test: " + state; }
                    window.Repaint(); yield return null;
                }
                bool invoked = false;
                window.Defer(() => { invoked = true; Assert.That(Event.current, Is.Null); });
                Assert.That(invoked, Is.False);
                // Editor delayCall cadence is independent of the test runner's frame count.
                double deadline = EditorApplication.timeSinceStartup + 5;
                while (!invoked && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(invoked, Is.True);
                LogAssert.NoUnexpectedReceived();
            }
            finally { window.Close(); }
        }

        /// <summary>The real card explains a disabled local update and removes that notice when release updates become available.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator LocalUpdateNoticeAndButtonRefreshWhenReleaseBecomesVerified()
        {
            var previousWindow = EditorWindow.focusedWindow;
            BrickManagerWindow window = null;
            try
            {
                window = ScriptableObject.CreateInstance<BrickManagerWindow>();
                // Batch mode suppresses this callback already; remove it for interactive test runs as well.
                var refresh = (EditorApplication.CallbackFunction)Delegate.CreateDelegate(typeof(EditorApplication.CallbackFunction), window,
                    typeof(BrickManagerWindow).GetMethod("RefreshOnOpen", BindingFlags.NonPublic | BindingFlags.Instance));
                EditorApplication.delayCall -= refresh;
                window.position = new Rect(40, 40, 560, 900); window.Show();
                var controller = (BrickManagerController)typeof(BrickManagerWindow).GetField("_controller", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
                Set(window, "_expandedDependencies", false); Set(window, "_showActivity", false);
                controller.Entries.Clear();
                var entry = Entry(); entry.Installed = Package("0.5.2", null, "file:test", PackageSource.Local);
                entry.UpdateState = UPDATE_STATE.LOCAL_DEVELOPMENT; entry.AvailableVersion = "0.5.1";
                entry.TargetSource = Url + "#" + _old; entry.TargetCommit = _old;
                controller.Entries.Add(entry);
                Assert.That(entry.CanUpdate, Is.False);
                Set(window, "_expandedCatalogueEntries", new List<string> { entry.Id });

                bool? buttonEnabled = null; bool noticeDrawn = false; string notice = null;
                window.UpdateButtonDrawnForTests = (item, rect) => { if (item == entry) buttonEnabled = GUI.enabled; };
                window.UpdateNoticeDrawnForTests = (item, reason) =>
                { if (item == entry) { noticeDrawn = true; notice = reason; } };
                entry.TargetSource = null;
                double deadline = EditorApplication.timeSinceStartup + 5;
                while ((!buttonEnabled.HasValue || !noticeDrawn) && EditorApplication.timeSinceStartup < deadline)
                { window.Repaint(); yield return null; }
                Assert.That(noticeDrawn, Is.True, "The local brick's update notice must be drawn.");
                Assert.That(buttonEnabled, Is.EqualTo(false));
                Assert.That(notice, Does.Contain("Only Git"));
                entry.TargetSource = Url + "#" + _old;

                buttonEnabled = null; noticeDrawn = false;
                deadline = EditorApplication.timeSinceStartup + 5;
                while ((!buttonEnabled.HasValue || !noticeDrawn) && EditorApplication.timeSinceStartup < deadline)
                { window.Repaint(); yield return null; }
                Assert.That(noticeDrawn, Is.True, "The card must repaint after a release target is verified.");
                Assert.That(buttonEnabled, Is.EqualTo(false), "Unsupported sources remain blocked after metadata changes.");
                Assert.That(notice, Does.Contain("Only Git"));
                Assert.That(PackageOperations.instance.Busy, Is.False);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (window != null)
                { window.UpdateButtonDrawnForTests = null; window.UpdateNoticeDrawnForTests = null; window.Close(); }
                if (previousWindow != null) previousWindow.Focus();
            }
        }

        /// <summary>Asserts git Metadata Cache Is Short Stable And Project Scoped using isolated fixture state.</summary>
        [Test] public void GitMetadataCacheIsShortStableAndProjectScoped()
        {
            string root = Path.GetTempPath();
            string project = Path.Combine(Path.GetPathRoot(root), new string('p', 200));
            string cache = GitCredentialMetadata.CacheDirectory(project, "Geurtsy/fixture");
            Assert.That(cache.StartsWith(Path.Combine(root, "GGF", "g2")), Is.True);
            Assert.That(GitCredentialMetadata.ReservedOutputPath(cache).Length, Is.LessThanOrEqualTo(259));
            Assert.That(GitCredentialMetadata.CacheDirectory(project.ToUpperInvariant(), "geurtsy/FIXTURE"), Is.EqualTo(cache));
            Assert.That(GitCredentialMetadata.CacheDirectory(project + "2", "Geurtsy/fixture"), Is.Not.EqualTo(cache));
            Assert.That(GitCredentialMetadata.CacheDirectory(project, "Geurtsy/other"), Is.Not.EqualTo(cache));
            Assert.Throws<ArgumentException>(() => GitCredentialMetadata.CacheDirectory(project, "Geurtsy/fixture", "relative"));
        }

        /// <summary>Asserts git Metadata Reserves Generated Paths At259 Character Boundary using isolated fixture state.</summary>
        [Test] public void GitMetadataReservesGeneratedPathsAt259CharacterBoundary()
        {
            string root = Path.GetPathRoot(Path.GetTempPath());
            int suffix = GitCredentialMetadata.ReservedOutputPath(root).Length - root.Length;
            string allowed = Path.Combine(root, new string('p', 258 - suffix - root.Length));
            Assert.That(GitCredentialMetadata.ReservedOutputPath(allowed).Length, Is.EqualTo(259));
            Assert.DoesNotThrow(() => GitCredentialMetadata.ValidateCachePath(allowed));
            string rejected = allowed + "p";
            var error = Assert.Throws<PathTooLongException>(() => GitCredentialMetadata.ValidateCachePath(rejected));
            Assert.That(error.Message, Does.Contain(GitCredentialMetadata.ReservedOutputPath(rejected)));
            Assert.That(error.Message, Does.Contain("260 characters"));
            Assert.That(Directory.Exists(rejected), Is.False);
        }

        /// <summary>Asserts git Metadata Blocks Oversized Roots And Commands Before Writes using isolated fixture state.</summary>
        [Test] public void GitMetadataBlocksOversizedRootsAndCommandsBeforeWrites()
        {
            string root = Path.GetPathRoot(Path.GetTempPath());
            string oversized = Path.Combine(root, new string('p', 260 - root.Length));
            var error = Assert.Throws<PathTooLongException>(() => GitCredentialMetadata.CacheDirectory(oversized, "Geurtsy/fixture"));
            Assert.That(error.Message, Does.Contain(oversized));
            Assert.That(error.Message, Does.Contain("260 characters"));
            Assert.ThrowsAsync<PathTooLongException>(async () => await GitCredentialMetadata.Run(oversized, default, "init", "--bare", "--template="));
            Assert.That(Directory.Exists(oversized), Is.False);
            using (var cancelled = new System.Threading.CancellationTokenSource())
            {
                cancelled.Cancel();
                Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(), async () => await GitCredentialMetadata.Run(oversized, cancelled.Token, "init"));
            }
        }

        /// <summary>Asserts git Metadata Fetch And Lazy Manifest Read Stay Within Path Budget using isolated fixture state.</summary>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        [Test] public async Task GitMetadataFetchAndLazyManifestReadStayWithinPathBudget()
        {
            string root = Path.Combine(Path.GetTempPath(), "g" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string source = Path.Combine(root, "source");
            string deepProject = Path.Combine(Path.GetPathRoot(root), new string('p', 200));
            // Exercise the supported default cache root. Nesting it under another fixture parent can exceed
            // the deliberately conservative GCM reserve even when the real production location fits.
            string cache = GitCredentialMetadata.CacheDirectory(deepProject, "Geurtsy/fixture-" + Guid.NewGuid().ToString("N"));
            string cacheParent = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "GGF", "g2")) + Path.DirectorySeparatorChar;
            Assert.That(cache.StartsWith(cacheParent, StringComparison.OrdinalIgnoreCase), Is.True);
            Assert.That(Directory.Exists(cache), Is.False, "Never reuse another fixture's scoped cache.");
            Assert.That(Directory.Exists(root), Is.False, "Never reuse another fixture's temporary content.");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(cache);
            try
            {
                Assert.That(GitCredentialMetadata.ReservedOutputPath(cache).Length, Is.LessThanOrEqualTo(259));
                await GitCredentialMetadata.Run(source, default, "init", "--template=");
                await GitCredentialMetadata.Run(source, default, "config", "user.name", "Forge Git Test");
                await GitCredentialMetadata.Run(source, default, "config", "user.email", "forge-test@example.invalid");
                await GitCredentialMetadata.Run(source, default, "config", "core.autocrlf", "false");
                await GitCredentialMetadata.Run(source, default, "config", "uploadpack.allowFilter", "true");
                const string manifest = "{\"name\":\"com.geurts.fixture\",\"version\":\"0.1.0\"}";
                File.WriteAllText(Path.Combine(source, "package.json"), manifest);
                await GitCredentialMetadata.Run(source, default, "add", "package.json");
                await GitCredentialMetadata.Run(source, default, "-c", "commit.gpgsign=false", "-c",
                    "core.hooksPath=" + Path.Combine(root, "unused-hooks"), "commit", "-m", "Isolated metadata fixture");
                string commit = (await GitCredentialMetadata.Run(source, default, "rev-parse", "HEAD")).Trim();
                await GitCredentialMetadata.Run(cache, default, "init", "--bare", "--template=");
                // Metadata fetches must work without relying on long-path support.
                await GitCredentialMetadata.Run(cache, default, "config", "core.longpaths", "false");
                await GitCredentialMetadata.Run(cache, default, "config", "protocol.file.allow", "always");
                await GitCredentialMetadata.Run(cache, default, "config", "remote.origin.url", new Uri(source + "/").AbsoluteUri);
                await GitCredentialMetadata.Run(cache, default, "config", "remote.origin.promisor", "true");
                await GitCredentialMetadata.Run(cache, default, "config", "remote.origin.partialclonefilter", "blob:none");
                await GitCredentialMetadata.Run(cache, default, "-c", "protocol.version=2", "fetch", "--filter=blob:none",
                    "--depth=32", "--no-tags", "--", "origin", commit);
                Assert.That((await GitCredentialMetadata.Run(cache, default, "rev-parse", "FETCH_HEAD")).Trim(), Is.EqualTo(commit));
                Assert.That(await GitCredentialMetadata.Run(cache, default, "rev-list", "--objects", "--missing=print", "FETCH_HEAD"),
                    Does.Contain("?"), "The manifest blob must still require a lazy fetch.");
                Assert.That((await GitCredentialMetadata.Run(cache, default, "show", commit + ":package.json")).Trim(), Is.EqualTo(manifest));
                Assert.That((await GitCredentialMetadata.Run(cache, default, "config", "--local", "--get", "core.longpaths")).Trim(), Is.EqualTo("false"));
                foreach (string generated in Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories))
                    Assert.That(generated.Length, Is.LessThanOrEqualTo(259), generated);
            }
            finally
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(root, true);
                GitCredentialMetadata.ValidateCachePath(cache);
                Assert.That(Path.GetFullPath(cache).StartsWith(cacheParent, StringComparison.OrdinalIgnoreCase), Is.True);
                foreach (string file in Directory.EnumerateFiles(cache, "*", SearchOption.AllDirectories))
                    File.SetAttributes(file, FileAttributes.Normal);
                Directory.Delete(cache, true);
            }
        }

        /// <summary>Asserts real Update Button Confirms Outside Odin Layout And Cancel Starts No Request using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest] public IEnumerator RealUpdateButtonConfirmsOutsideOdinLayoutAndCancelStartsNoRequest()
        {
            var window = EditorWindow.GetWindow<BrickManagerWindow>();
            window.position = new Rect(40, 40, 700, 900); window.Show();
            try
            {
                var controller = (BrickManagerController)typeof(BrickManagerWindow).GetField("_controller", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(window);
                // Keep this catalogue interaction visible independently of the dependency section's height.
                typeof(BrickManagerWindow).GetField("_expandedDependencies", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(window, false);
                controller.Entries.Clear();
                var entry = Entry("0.5.1", _old);
                entry.UpdateState = UPDATE_STATE.AVAILABLE; entry.AvailableVersion = "0.5.2";
                entry.TargetSource = Url + "#main"; entry.TargetCommit = _new;
                controller.Entries.Add(entry);
                Set(window, "_expandedCatalogueEntries", new List<string> { entry.Id });
                bool asked = false; Rect button = default;
                controller.Confirm = (title, message, yes, no) =>
                {
                    Assert.That(Event.current, Is.Null); Assert.That(message, Does.Contain("0.5.1 → 0.5.2"));
                    asked = true; return false;
                };
                window.UpdateButtonDrawnForTests = (item, rect) => button = new Rect(GUIUtility.GUIToScreenPoint(rect.position) - window.position.position, rect.size);
                for (int frame = 0; frame < 30 && button.width == 0; frame++) { window.Repaint(); yield return null; }
                Assert.That(button.width, Is.GreaterThan(0));
                // Scroll the real dashboard before clicking catalogue actions below the setup card.
                double scrollDeadline = EditorApplication.timeSinceStartup + 5;
                while (button.yMax >= window.position.height - 25 && EditorApplication.timeSinceStartup < scrollDeadline)
                {
                    window.SendEvent(new Event { type = EventType.ScrollWheel,
                        mousePosition = new Vector2(window.position.width / 2, window.position.height / 2), delta = new Vector2(0, 3) });
                    window.Repaint(); yield return null;
                }
                Assert.That(button.yMax, Is.LessThan(window.position.height - 25), "The catalogue action must be reachable by scrolling.");
                Assert.That(button.yMin, Is.GreaterThanOrEqualTo(0));
                Assert.That(controller.Busy, Is.False, "The update button must be enabled before the click.");
                Assert.That(entry.CanUpdate, Is.True);
                window.SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = button.center });
                window.SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = button.center });
                double deadline = EditorApplication.timeSinceStartup + 5;
                while (!asked && EditorApplication.timeSinceStartup < deadline) yield return null;
                Assert.That(asked, Is.True, "Button: " + button + ". Controller: " + controller.Message);
                Assert.That(PackageOperations.instance.Busy, Is.False);
                Assert.That(PackageOperations.instance.Record.state, Is.EqualTo(OPERATION_STATE.CANCELLED));
                LogAssert.NoUnexpectedReceived();
            }
            finally { window.Close(); }
        }
    }

    /// <summary>Protects readable dashboard failures without losing the underlying prerequisite findings.</summary>
    public sealed class CompatibilityFindingsTests
    {
        /// <summary>Checks the real collapsed and expanded report geometry at normal and narrow supported widths.</summary>
        [UnityTest]
        public IEnumerator DetailsStayCollapsedAndBoundedAtNormalAndNarrowWidths()
        {
            var window = ScriptableObject.CreateInstance<BrickManagerWindow>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            try
            {
                window.Show();
                typeof(BrickManagerWindow).GetField("_showInstalledMenus", flags).SetValue(window, false);
                typeof(BrickManagerWindow).GetField("_showForgeStatus", flags).SetValue(window, false);
                typeof(BrickManagerWindow).GetField("_showDocumentationDetails", flags).SetValue(window, false);
                BrickManagerController.CacheCompatibilityStatus(false, Enumerable.Range(0, 30).Select(index => "Dependency " + index + ": source requires preparation. " + new string('x', 100)).ToArray());
                foreach (int width in new[] { 760, 560 })
                {
                    window.position = new Rect(40, 40, width, 1100);
                    foreach (bool expanded in new[] { false, true })
                    {
                        typeof(BrickManagerWindow).GetField("_showCompatibilityDetails", flags).SetValue(window, expanded);
                        bool drawn = false; Rect details = default;
                        window.CompatibilityDetailsDrawnForTests = (actual, rect) => { if (actual == expanded) { drawn = true; details = rect; } };
                        for (int frame = 0; frame < 30 && !drawn; frame++) { window.Repaint(); yield return null; }
                        Assert.That(drawn, Is.True, "The native dashboard must draw its current report state.");
                        if (expanded) Assert.That(details.height, Is.InRange(175f, 185f));
                        else Assert.That(details.height, Is.EqualTo(0f));
                    }
                }
                LogAssert.NoUnexpectedReceived();
            }
            finally { window.Close(); BrickManagerController.ToolProblem(); }
        }

        /// <summary>Large dependency reports remain available while the action explanation stays bounded.</summary>
        [Test]
        public void LargeReportRetainsAllDetailsBehindShortSummary()
        {
            string[] findings = Enumerable.Range(0, 30).Select(index => "Dependency " + index + ": " + new string('x', 400)).ToArray();
            try
            {
                string summary = BrickManagerController.CacheCompatibilityStatus(false, findings);
                Assert.That(summary.Length, Is.LessThan(160));
                Assert.That(summary, Does.Contain("Compatibility needs action"));
                Assert.That(BrickManagerController.CompatibilityDetails, Does.Contain(findings[0]).And.Contain(findings[29]));
            }
            finally { BrickManagerController.CacheCompatibilityStatus(true, null); }
        }

        /// <summary>A successful recheck clears stale failures and expanded report content.</summary>
        [Test]
        public void SuccessfulRecheckClearsOldReport()
        {
            BrickManagerController.CacheCompatibilityStatus(false, new[] { "Old prerequisite failure" });
            Assert.That(BrickManagerController.CacheCompatibilityStatus(true, Array.Empty<string>()), Is.Null);
            Assert.That(BrickManagerController.CompatibilityDetails, Is.Null);
        }

        /// <summary>Withdraws stale findings immediately and refreshes once after the Editor becomes idle.</summary>
        [Test]
        public void QueuedCheckHidesPreviousFindingsAndWaitsForIdle()
        {
            try
            {
                string current = BrickManagerController.ToolProblem();
                string details = BrickManagerController.CompatibilityDetails;
                BrickManagerController.CacheCompatibilityStatus(false, new[] { "Previous package source" });
                BrickManagerController.RequestToolCheck();
                BrickManagerController.RequestToolCheck();

                Assert.That(BrickManagerController.ToolCheckPending, Is.True);
                Assert.That(BrickManagerController.CachedToolProblem, Is.Null);
                Assert.That(BrickManagerController.CompatibilityDetails, Is.Null);
                Assert.That(BrickManagerController.RefreshToolCheck(false), Is.False);
                Assert.That(BrickManagerController.ToolCheckPending, Is.True);

                Assert.That(BrickManagerController.RefreshToolCheck(true), Is.True);
                Assert.That(BrickManagerController.ToolCheckPending, Is.False);
                Assert.That(BrickManagerController.CachedToolProblem, Is.EqualTo(current));
                Assert.That(BrickManagerController.CompatibilityDetails, Is.EqualTo(details));
                Assert.That(BrickManagerController.RefreshToolCheck(true), Is.False);
            }
            finally { BrickManagerController.RequestToolCheck(); }
        }
    }
}
