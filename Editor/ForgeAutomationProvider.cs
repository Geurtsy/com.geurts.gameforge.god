// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Owner base with one shared read-only inspection operation; subclasses add only supported owner actions.</summary>
    public abstract class ForgeAutomationProvider : IForgeAutomationProvider
    {
        public int ContractVersion => 1;
        public abstract string OwnerPackageId { get; }
        /// <summary>Collects this owner's actual source-rule results without applying changes.</summary>
        /// <param name="targets">Caller-supplied IEnumerable&lt;Object&gt; input selecting the targets for this operation.</param>
        /// <returns>The IEnumerable&lt;ForgeAuthoringObjectResult&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public abstract IEnumerable<ForgeAuthoringObjectResult> Inspect(IEnumerable<Object> targets);
        /// <summary>Enumerates the supported owner mutations, retaining their existing preflight and review.</summary>
        protected virtual IEnumerable<ForgeOperation> Actions() => Array.Empty<ForgeOperation>();
        /// <summary>Declares read-only source inspection and owner-specific explicit actions.</summary>
        /// <returns>The IEnumerable&lt;ForgeOperation&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public IEnumerable<ForgeOperation> Operations()
        {
            yield return new ForgeOperation("inspect_sources", "Inspect owned source rules; unopened scenes and runtime behavior remain unverified.", InspectSources, InspectSources, mutatesProject: false);
            foreach (var operation in Actions()) yield return operation;
        }
        /// <summary>Aggregates the inspected targets and their authoring findings into an operation result.</summary>
        /// <param name="request">The request and any explicitly selected targets.</param>
        /// <returns>The inspection availability, details and findings.</returns>
        private ForgeOperationResult InspectSources(ForgeOperationRequest request)
        {
            var results = Inspect(request.HasExplicitTargets ? request.Targets : null).ToArray();
            int checkedCount = results.Count(value => value.State == FORGE_AUTHORING_STATE.CHECKED);
            var findings = results.SelectMany(value => value.Findings).ToArray();
            return new ForgeOperationResult(OwnerPackageId, request.OperationId, checkedCount == 0 ? FORGE_OPERATION_STATUS.UNAVAILABLE : checkedCount != results.Length ? FORGE_OPERATION_STATUS.PARTIAL : FORGE_OPERATION_STATUS.SUCCEEDED,
                "Source rules checked " + checkedCount + " of " + results.Length + " result(s), with " + findings.Length + " finding(s). Unchecked evidence is not a pass.", results.Select(value => value.Target),
                results.Length > 0 && checkedCount == results.Length ? FORGE_VERIFICATION.VERIFIED : FORGE_VERIFICATION.UNKNOWN, findings);
        }
        /// <summary>Attaches an owning package to results while retaining unknown rule/property identities.</summary>
        protected ForgeAuthoringObjectResult Owned(ForgeAuthoringObjectResult result) => new ForgeAuthoringObjectResult(result.Owner, result.State, result.Findings, result.Detail, result.Target, OwnerPackageId);
    }

    /// <summary>God-owned bootstrap inspection and explicit setup using the existing foundation service.</summary>
    public sealed class GodAutomationProvider : ForgeAutomationProvider
    {
        public override string OwnerPackageId => BrickHost.GodId;
        /// <summary>Runs bootstrap source rules for saved assets and loaded scenes, or selected objects.</summary>
        /// <param name="targets">Caller-supplied IEnumerable&lt;Object&gt; input selecting the targets for this operation.</param>
        /// <returns>The IEnumerable&lt;ForgeAuthoringObjectResult&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override IEnumerable<ForgeAuthoringObjectResult> Inspect(IEnumerable<Object> targets)
        {
            foreach (var value in ForgeAutomationUtility.Targets<ForgeBootstrap>(targets)) yield return Owned(GodAuthoringRules.Bootstrap(value));
            foreach (var value in ForgeAutomationUtility.Targets<DeveloperConsoleBridge>(targets)) yield return Owned(GodAuthoringRules.ConsoleBridge(value));
            if (targets == null)
            {
                var status = BuildForgeSetup.InspectBootstrap();
                yield return new ForgeAuthoringObjectResult("Saved bootstrap setup", status.Status == FORGE_SETUP_STATUS.UNKNOWN ? FORGE_AUTHORING_STATE.UNAVAILABLE : FORGE_AUTHORING_STATE.CHECKED,
                    status.Status == FORGE_SETUP_STATUS.READY ? null : new[] { ForgeAuthoringFinding.Detailed("Bootstrap", "Saved setup", status.Detail, ruleId: "bootstrap_setup", ownerPackageId: OwnerPackageId, target: ForgeTarget.File(BuildForgeSetup.BootScenePath), remedy: "Run the explicit God bootstrap setup after resolving its preflight.") }, status.Detail, ForgeTarget.File(BuildForgeSetup.BootScenePath), OwnerPackageId);
            }
        }
        /// <summary>Exposes the setup and other supported project operations owned by God.</summary>
        /// <returns>The God operation declarations.</returns>
        protected override IEnumerable<ForgeOperation> Actions()
        {
            yield return new ForgeOperation("setup_bootstrap", "Create/repair the retained bootstrap through God's existing scoped setup.",
                request => { var state = BuildForgeSetup.InspectBootstrap(); return ForgeOperationResult.For(request, state.Status == FORGE_SETUP_STATUS.BLOCKED ? FORGE_OPERATION_STATUS.BLOCKED : FORGE_OPERATION_STATUS.SUCCEEDED, state.Detail, FORGE_VERIFICATION.NOT_APPLICABLE); },
                async request => { string detail = await BuildForgeSetup.SetupScenesAsync(); var state = BuildForgeSetup.InspectBootstrap(); return new ForgeOperationResult(OwnerPackageId, request.OperationId, state.Status == FORGE_SETUP_STATUS.READY ? FORGE_OPERATION_STATUS.SUCCEEDED : FORGE_OPERATION_STATUS.PARTIAL, detail, new[] { ForgeTarget.File(BuildForgeSetup.BootScenePath), ForgeTarget.File(BuildForgeSetup.DevelopmentScenePath) }, state.Status == FORGE_SETUP_STATUS.READY ? FORGE_VERIFICATION.VERIFIED : FORGE_VERIFICATION.UNKNOWN); });
        }
    }
}
