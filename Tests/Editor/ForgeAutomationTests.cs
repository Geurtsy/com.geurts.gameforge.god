// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises the supported operation contracts, persistent targets, partial evidence and installed capability declarations in an isolated Editor fixture.</summary>
    public sealed class ForgeAutomationTests
    {
        /// <summary>Verifies input Collections And Returned Identity Are Frozen.</summary>
        [Test]
        public void InputCollectionsAndReturnedIdentityAreFrozen()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var value = new GameObject("Before"); SceneManager.MoveGameObjectToScene(value, scene);
            try
            {
                var targets = new List<Object> { value }; var arguments = new Dictionary<string, string> { { "name", "reviewed" } };
                var request = new ForgeOperationRequest(BrickHost.GodId, "inspect_sources", targets, arguments);
                var target = ForgeTarget.Capture(value); targets.Clear(); arguments["name"] = "changed"; value.name = "After";
                Assert.That(request.Targets.Count, Is.EqualTo(1)); Assert.That(request.Argument("name"), Is.EqualTo("reviewed"));
                Assert.That(target.Label, Is.EqualTo("Before")); Assert.That(target.IdentityState, Is.EqualTo("unknown")); Assert.That(target.GlobalObjectId, Is.Empty);
            }
            finally { Object.DestroyImmediate(value); EditorSceneManager.ClosePreviewScene(scene); }
        }
        /// <summary>Verifies exact Serialized Paths Resolve And Unknown Labels Remain Unknown.</summary>
        [Test]
        public void ExactSerializedPathsResolveAndUnknownLabelsRemainUnknown()
        {
            var value = new GameObject("Unsaved bootstrap");
            try
            {
                var owner = value.AddComponent<ForgeBootstrap>();
                var exact = ForgeTarget.Capture(owner, "_initialScenePath"); var label = ForgeTarget.Capture(owner, "Initial Scene Path");
                Assert.That(exact.PropertyPath, Is.EqualTo("_initialScenePath")); Assert.That(exact.PropertyState, Is.EqualTo("resolved"));
                Assert.That(label.PropertyPath, Is.Empty); Assert.That(label.PropertyState, Is.EqualTo("unknown"));
                var data = new SerializedObject(owner); data.FindProperty("_initialScenePath").stringValue = ""; data.ApplyModifiedPropertiesWithoutUndo();
                var finding = GodAuthoringRules.Bootstrap(owner).Findings.Single();
                Assert.That(finding.RuleId, Is.EqualTo("initial_scene_reference")); Assert.That(finding.OwnerPackageId, Is.EqualTo(BrickHost.GodId));
                Assert.That(finding.Target.PropertyPath, Is.EqualTo("_initialScenePath")); Assert.That(finding.Remedy, Is.Not.Empty);
            }
            finally { Object.DestroyImmediate(value); }
        }
        /// <summary>Verifies persistent Prefab Component Keeps Asset And Global Identity.</summary>
        [Test]
        public void PersistentPrefabComponentKeepsAssetAndGlobalIdentity()
        {
            string directory = "Assets/ForgeAutomationTest_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(directory));
            var value = new GameObject("Prefab identity");
            try
            {
                value.AddComponent<ForgeBootstrap>(); string path = directory + "/PFB_Identity.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(value, path); var owner = prefab.GetComponent<ForgeBootstrap>();
                var target = ForgeTarget.Capture(owner, "_initialScenePath");
                Assert.That(target.Path, Is.EqualTo(path)); Assert.That(target.IdentityState, Is.EqualTo("resolved")); Assert.That(target.GlobalObjectId, Is.Not.Empty);
            }
            finally { Object.DestroyImmediate(value); AssetDatabase.DeleteAsset(directory); }
        }
        /// <summary>Verifies authoring Errors Retain Confirmed Changes As Partial And Unknown Verification.</summary>
        [Test]
        public void AuthoringErrorsRetainConfirmedChangesAsPartialAndUnknownVerification()
        {
            var value = new GameObject("Changed owner");
            try
            {
                var request = new ForgeOperationRequest(BrickHost.GodId, "setup_bootstrap"); var result = new ForgeAuthoringResult(); result.Changed.Add(value);
                result.Issues.Add(new ForgeAuthoringIssue("fixture_failure", "Another part failed.", "Review the changed object."));
                var outcome = ForgeOperationResult.FromAuthoring(request, result);
                Assert.That(outcome.Status, Is.EqualTo(FORGE_OPERATION_STATUS.PARTIAL)); Assert.That(outcome.Verification, Is.EqualTo(FORGE_VERIFICATION.UNKNOWN)); Assert.That(outcome.Targets.Count, Is.EqualTo(1));
                Assert.That(outcome.ToJson(), Does.Contain("\"status\": \"partial\"")); Assert.That(outcome.ToJson(), Does.Contain("\"verification\": \"unknown\""));
            }
            finally { Object.DestroyImmediate(value); }
        }
        /// <summary>Verifies unknown Operation Does Not Become Success.</summary>
        [Test]
        public void UnknownOperationDoesNotBecomeSuccess()
        {
            var request = new ForgeOperationRequest(BrickHost.GodId, "missing_fixture_operation");
            Assert.That(ForgeOperations.Inspect(request).Status, Is.EqualTo(FORGE_OPERATION_STATUS.UNAVAILABLE));
            Assert.That(ForgeOperations.Execute(request).Verification, Is.EqualTo(FORGE_VERIFICATION.UNKNOWN));
        }
        /// <summary>Verifies duplicate Operation Descriptors Are Rejected.</summary>
        [Test]
        public void DuplicateOperationDescriptorsAreRejected()
        {
            Assert.Throws<InvalidOperationException>(() => ForgeOperations.Validate(new FixtureProvider { Duplicate = true }));
        }
        /// <summary>Verifies failed Inspection Retains Earlier Evidence And Other Owner Can Still Run.</summary>
        [Test]
        public void FailedInspectionRetainsEarlierEvidenceAndOtherOwnerCanStillRun()
        {
            var failed = ForgeProjectReport.InspectOwner(new FixtureProvider { ThrowAfterFirst = true }, null);
            var good = ForgeProjectReport.InspectOwner(new FixtureProvider(), null);
            Assert.That(failed.state, Is.EqualTo("partial")); Assert.That(failed.objects.Length, Is.EqualTo(1)); Assert.That(failed.detail, Does.Contain("fixture failure"));
            Assert.That(good.state, Is.EqualTo("checked"));
        }
        /// <summary>Verifies checked Source With Unknown Rule Never Invents An Identifier Or Property.</summary>
        [Test]
        public void CheckedSourceWithUnknownRuleNeverInventsAnIdentifierOrProperty()
        {
            var data = ForgeProjectReport.InspectOwner(new FixtureProvider(), null);
            var finding = data.objects.Single().findings.Single();
            Assert.That(finding.ruleState, Is.EqualTo("unknown")); Assert.That(finding.target.PropertyState, Is.EqualTo("unknown")); Assert.That(finding.ownerPackageId, Is.EqualTo(BrickHost.GodId));
        }
        /// <summary>Verifies installed Identity And Version Must Match Declaration.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <param name="version">Caller-supplied string input selecting the version for this operation.</param>
        [TestCase("com.geurts.gameforge.other", "0.35.0")]
        [TestCase("com.geurts.gameforge.god", "0.34.0")]
        public void InstalledIdentityAndVersionMustMatchDeclaration(string id, string version)
        {
            Assert.Throws<InvalidDataException>(() => ForgeProjectReport.ValidateDeclaration(Declaration(), id, version));
        }
        /// <summary>Verifies planned Features Cannot Advertise Operations.</summary>
        [Test]
        public void PlannedFeaturesCannotAdvertiseOperations()
        {
            var declaration = OperationDeclaration(); declaration.features[0].implemented = false;
            Assert.Throws<InvalidDataException>(() => ForgeProjectReport.ValidateDeclaration(declaration, declaration.packageId, declaration.packageVersion));
        }
        /// <summary>Verifies explicit Report Scope And Read Only Source Operation Do Not Mutate Object.</summary>
        [Test]
        public void ExplicitReportScopeAndReadOnlySourceOperationDoNotMutateObject()
        {
            var value = new GameObject("Read-only report");
            try
            {
                var owner = value.AddComponent<ForgeBootstrap>(); string before = EditorJsonUtility.ToJson(owner);
                string report = ForgeProjectReport.Capture(new Object[] { owner }).Json;
                var result = ForgeOperations.Inspect(new ForgeOperationRequest(BrickHost.GodId, "inspect_sources", new Object[] { owner }));
                Assert.That(EditorJsonUtility.ToJson(owner), Is.EqualTo(before)); Assert.That(report, Does.Contain("Explicit targets only"));
                Assert.That(result.Findings.Count, Is.EqualTo(GodAuthoringRules.Bootstrap(owner).Findings.Count));
            }
            finally { Object.DestroyImmediate(value); }
        }
        /// <summary>Verifies omitted And Explicitly Empty Selections Have Different Scope.</summary>
        [Test]
        public void OmittedAndExplicitlyEmptySelectionsHaveDifferentScope()
        {
            var omitted = new ForgeOperationRequest(BrickHost.GodId, "inspect_sources");
            var empty = new ForgeOperationRequest(BrickHost.GodId, "inspect_sources", Array.Empty<Object>());
            Assert.That(omitted.HasExplicitTargets, Is.False); Assert.That(empty.HasExplicitTargets, Is.True);
            Assert.That(ForgeOperations.Inspect(empty).Status, Is.EqualTo(FORGE_OPERATION_STATUS.UNAVAILABLE));
            Assert.That(ForgeOperations.Inspect(omitted).Status, Is.Not.EqualTo(FORGE_OPERATION_STATUS.UNAVAILABLE), "God always inspects saved bootstrap setup when no selection was supplied.");
        }
        /// <summary>Verifies the public report can observe external dependencies while listing only Forge packages.</summary>
        [Test]
        public void ProjectReportResolvesRegisteredUnityPrerequisites()
        {
            var registered = PackageInfo.GetAllRegisteredPackages();
            var source = JsonUtility.FromJson<PackageSnapshot>(ForgeProjectReport.Capture(Array.Empty<Object>()).Json);
            Assert.That(source.packages.Select(package => package.packageId), Is.EqualTo(registered
                .Select(package => package.name)
                .Where(id => id.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal))
                .OrderBy(id => id, StringComparer.Ordinal)));

            var god = source.packages.Single(package => package.packageId == BrickHost.GodId);
            Assert.That(god.declarationState, Is.EqualTo("matched"), god.detail);
            string[] unityDependencies = { "com.unity.inputsystem", "com.unity.ugui", "com.unity.modules.jsonserialize", "com.unity.modules.unitywebrequest" };
            foreach (string id in unityDependencies)
            {
                Assert.That(registered.Any(package => package.name == id), Is.True, "Unity registry is missing " + id);
                Assert.That(god.prerequisites.Single(prerequisite => prerequisite.id == id).state, Is.EqualTo("available"), id);
            }
        }

        /// <summary>Checks each installed Forge owner's supported actions and confirmation flags against its declaration.</summary>
        [Test]
        public void EveryInstalledDeclarationMatchesRealOwnerOperations()
        {
            var registered = PackageInfo.GetAllRegisteredPackages();
            var installed = registered.ToLookup(package => package.name, StringComparer.Ordinal);
            var providers = ForgeOperations.Providers.ToArray();
            foreach (var package in registered.Where(value => value.name.StartsWith("com.geurts.gameforge.", StringComparison.Ordinal)))
            {
                var declaration = JsonUtility.FromJson<ForgeCapabilityDeclaration>(File.ReadAllText(Path.Combine(package.resolvedPath, "ForgeCapabilities.json")));
                ForgeProjectReport.ValidateDeclaration(declaration, package.name, package.version);
                var actual = ForgeOperations.Discover(package.name);
                ForgeProjectReport.ValidateDeclaredOperations(declaration, actual);
                Assert.That(actual.Select(value => value.Id), Is.EquivalentTo(declaration.operations.Select(value => value.id)), package.name);
                foreach (var operation in actual) Assert.That(operation.ConfirmationRequired, Is.EqualTo(declaration.operations.Single(value => value.id == operation.Id).confirmationRequired), package.name + "/" + operation.Id);
                var registration = BrickHost.Current?.Find(package.name);
                var observation = ForgeProjectReport.InspectPackage(package, providers, installed, registration);
                Assert.That(observation.declarationState, Is.EqualTo("matched"), package.name + ": " + observation.detail);
                if (registration != null)
                    Assert.That(registration.Brick.Version, Is.EqualTo(package.version), package.name + ": " + observation.detail);
                foreach (var feature in observation.features.Where(value => !value.implemented)) Assert.That(feature.state, Is.EqualTo("planned"));
            }
        }

        /// <summary>Distinguishes a successful declaration check from a stale registered version.</summary>
        [Test]
        public void ProjectReportIdentifiesStaleRegisteredVersion()
        {
            var installed = PackageInfo.GetAllRegisteredPackages().ToLookup(package => package.name, StringComparer.Ordinal);
            var package = installed[BrickHost.GodId].Single();
            var providers = ForgeOperations.Providers.ToArray();
            using var registry = new BrickRegistry(new BrickSettingsStore(Path.GetTempPath()));
            Assert.That(registry.Register(new StaleVersionBrick()), Is.True);

            var observation = ForgeProjectReport.InspectPackage(package, providers, installed, registry.Find(package.name));
            Assert.That(observation.declarationState, Is.EqualTo("matched"));
            Assert.That(observation.runtimeState, Is.EqualTo(BRICK_STATUS.RUNNING.ToString()));
            Assert.That(observation.detail, Does.Contain(StaleVersionBrick.ReportedVersion).And.Contain(package.version));

            var unobserved = ForgeProjectReport.InspectPackage(package, providers, installed, null);
            Assert.That(unobserved.runtimeState, Is.EqualTo("not_observed"));
            Assert.That(unobserved.detail, Does.Not.Contain(StaleVersionBrick.ReportedVersion));
        }
        /// <summary>Rejects duplicate links, unknown actions and incomplete feature metadata instead of publishing ambiguous claims.</summary>
        /// <param name="failure">The capability graph defect to introduce.</param>
        [TestCase("duplicate_link"), TestCase("unknown_link"), TestCase("description"), TestCase("maturity"), TestCase("validation"), TestCase("source")]
        public void MalformedCapabilityGraphsAreRejected(string failure)
        {
            var declaration = OperationDeclaration();
            switch (failure)
            {
                case "duplicate_link": declaration.features[0].operations = new[] { "fixture_inspection", "fixture_inspection" }; break;
                case "unknown_link": declaration.features[0].operations = new[] { "missing_action" }; break;
                case "description": declaration.features[0].description = ""; break;
                case "maturity": declaration.features[0].maturity = ""; break;
                case "validation": declaration.features[0].validation = Array.Empty<string>(); break;
                case "source": declaration.operations[0].source = "../Provider.cs"; break;
            }
            Assert.Throws<InvalidDataException>(() => ForgeProjectReport.ValidateDeclaration(declaration, declaration.packageId, declaration.packageVersion));
        }
        /// <summary>Rejects absent package identity even when the same malformed declaration supplies the parity helper's expected values.</summary>
        /// <param name="packageId">The release identity to validate.</param>
        /// <param name="packageVersion">The release version to validate.</param>
        [TestCase(null, "1.0.0"), TestCase("", "1.0.0"), TestCase("com.geurts.fixture", null), TestCase("com.geurts.fixture", "")]
        public void EditorActionParityRequiresPackageIdentity(string packageId, string packageVersion)
        {
            var declaration = Declaration(); declaration.packageId = packageId; declaration.packageVersion = packageVersion;
            Assert.Throws<InvalidDataException>(() => ForgeProjectReport.ValidateDeclaredOperations(declaration, Array.Empty<ForgeOperation>()));
        }
        /// <summary>Rejects missing/extra/duplicate Editor actions and changed consent, without invoking owner delegates.</summary>
        /// <param name="failure">The observed Editor interface mismatch.</param>
        [TestCase("missing"), TestCase("extra"), TestCase("duplicate"), TestCase("consent")]
        public void EditorActionParityRejectsUnsupportedClaims(string failure)
        {
            var declaration = OperationDeclaration();
            var action = new ForgeOperation("fixture_inspection", "Fixture inspection.", _ => throw new AssertionException("Inspection must not run."), execute: _ => throw new AssertionException("Execution must not run."), confirmationRequired: failure == "consent", mutatesProject: false);
            var actual = new[] { action };
            if (failure == "missing") actual = Array.Empty<ForgeOperation>();
            if (failure == "extra") actual = new[] { action, new ForgeOperation("extra_action", "Extra action.", null, execute: _ => throw new AssertionException("Execution must not run.")) };
            if (failure == "duplicate") actual = new[] { action, action };
            Assert.Throws<InvalidDataException>(() => ForgeProjectReport.ValidateDeclaredOperations(declaration, actual));
        }
        /// <summary>Matching action metadata passes without performing target inspection or mutation.</summary>
        [Test]
        public void EditorActionParityIsReadOnly()
        {
            var action = new ForgeOperation("fixture_inspection", "Fixture inspection.", _ => throw new AssertionException("Inspection must not run."), execute: _ => throw new AssertionException("Execution must not run."), mutatesProject: false);
            Assert.DoesNotThrow(() => ForgeProjectReport.ValidateDeclaredOperations(OperationDeclaration(), new[] { action }));
            Assert.DoesNotThrow(() => ForgeProjectReport.ValidateDeclaredOperations(Declaration(), Array.Empty<ForgeOperation>()));
        }
        /// <summary>Creates a valid declaration for one read-only operation and its feature.</summary>
        private static ForgeCapabilityDeclaration OperationDeclaration()
        {
            var declaration = Declaration();
            declaration.operations = new[] { new ForgeCapabilityOperation { id="fixture_inspection", description="Read-only fixture inspection.", source="Editor/Provider.cs", symbol="Provider" } };
            declaration.features = new[] { new ForgeCapabilityFeature { id="inspection", description="Read-only fixture inspection.", maturity="pre_release", provider="editor", implemented=true, operations=new[] { "fixture_inspection" }, validation=new[] { "editor_interface_parity" } } };
            return declaration;
        }
        /// <summary>Supplies a valid release declaration with no optional capabilities or dependencies.</summary>
        private static ForgeCapabilityDeclaration Declaration() => new ForgeCapabilityDeclaration { schemaVersion = "1.0.0", packageId = BrickHost.GodId, packageVersion = "0.35.0", maturity = "pre_release", operations = Array.Empty<ForgeCapabilityOperation>(), features = Array.Empty<ForgeCapabilityFeature>(), prerequisites = Array.Empty<ForgeCapabilityPrerequisite>(), validation = new ForgeCapabilityValidation { unityVersion="6000.6.3f1", scope="Editor fixture contracts only.", unverified=Array.Empty<string>() } };
        /// <summary>Reads public report package observations with the production serialization schema.</summary>
        [Serializable]
        private sealed class PackageSnapshot
        {
            public ForgeProjectReport.PackageData[] packages = Array.Empty<ForgeProjectReport.PackageData>();
        }

        /// <summary>Reports an intentionally stale version for God in a private test registry.</summary>
        private sealed class StaleVersionBrick : IBrick
        {
            internal const string ReportedVersion = "0.0.0-fixture";
            public string Id => BrickHost.GodId;
            public string DisplayName => "Fixture brick";
            public string Version => ReportedVersion;
            public string[] Dependencies => Array.Empty<string>();

            /// <summary>Allows the test registry to report a running brick without owning any resources.</summary>
            /// <param name="context">The unused private test lifecycle context.</param>
            public void Start(BrickContext context) { }

            /// <summary>Completes the resource-free test lifecycle.</summary>
            public void Stop() { }
        }

        /// <summary>Supplies a read-only fixture provider with optional duplicates or a partial inspection failure.</summary>
        private sealed class FixtureProvider : IForgeAutomationProvider
        {
            public int ContractVersion => 1;
            public string OwnerPackageId => BrickHost.GodId;
            internal bool Duplicate, ThrowAfterFirst;
            /// <summary>Verifies operations.</summary>
            public IEnumerable<ForgeOperation> Operations()
            {
                var operation = new ForgeOperation("fixture_inspection", "Fixture source inspection.", r => ForgeAutomationUtility.Available(r, "read"), r => ForgeAutomationUtility.Available(r, "read"), mutatesProject: false);
                yield return operation; if (Duplicate) yield return operation;
            }
            /// <summary>Verifies inspect.</summary>
            public IEnumerable<ForgeAuthoringObjectResult> Inspect(IEnumerable<Object> targets)
            {
                yield return new ForgeAuthoringObjectResult("Fixture", FORGE_AUTHORING_STATE.CHECKED, new[] { new ForgeAuthoringFinding("Scope", "Label", "Fixture finding.") });
                if (ThrowAfterFirst) throw new IOException("fixture failure");
            }
        }
    }
}
