// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using NUnit.Framework;
namespace Geurts.GameForge.God.Editor.Tests
{
    /// <summary>Exercises Forge Setup Registry behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeSetupRegistryTests
    {
        /// <summary>Creates a ready God setup recommendation with a configurable order and prerequisites.</summary>
        /// <param name="id">The setup step identity.</param>
        /// <param name="order">The relative sort order.</param>
        /// <param name="dependencies">The identities of required predecessor steps.</param>
        /// <returns>The setup recommendation for graph tests.</returns>
        private static ForgeSetupStep Step(string id, int order = 0, params string[] dependencies) => new ForgeSetupStep(id, BrickHost.GodId, id, order, false, dependencies,
            () => new ForgeSetupAssessment(FORGE_SETUP_STATUS.READY, "ready"), () => { });
        /// <summary>Asserts prerequisites Come Before Low Order Dependent And Independent Order Is Stable using isolated fixture state.</summary>
        [Test] public void PrerequisitesComeBeforeLowOrderDependentAndIndependentOrderIsStable()
        {
            var steps = new[] { Step("dependent", -10, "prerequisite"), Step("prerequisite", 20), Step("independent", 0) };
            Assert.That(ForgeSetupRegistry.OrderSteps(steps).Select(item => item.Id), Is.EqualTo(new[] { "independent", "prerequisite", "dependent" }));
        }
        /// <summary>Asserts invalid Graph Blocks Only Affected Steps using isolated fixture state.</summary>
        [Test] public void InvalidGraphBlocksOnlyAffectedSteps()
        {
            var steps = new[] { Step("good"), Step("cycle_a", 0, "cycle_b"), Step("cycle_b", 0, "cycle_a"), Step("missing", 0, "absent"), Step("child", 0, "missing") };
            var foundation = new CommandmentsReadiness(true, "0.45.0", "Ready");
            Assert.That(ForgeSetupRegistry.ValidateGraph(steps).Count, Is.EqualTo(2));
            Assert.That(ForgeSetupRegistry.Inspect(steps[0], steps, foundation).Status, Is.EqualTo(FORGE_SETUP_STATUS.READY));
            foreach (var step in steps.Skip(1)) Assert.That(ForgeSetupRegistry.Inspect(step, steps, foundation).Status, Is.EqualTo(FORGE_SETUP_STATUS.BLOCKED));
        }
        /// <summary>Asserts duplicate Identity Is Visible Without Blocking Independent Step using isolated fixture state.</summary>
        [Test] public void DuplicateIdentityIsVisibleWithoutBlockingIndependentStep()
        {
            var steps = new[] { Step("duplicate"), Step("duplicate"), Step("good") };
            Assert.That(ForgeSetupRegistry.ValidateGraph(steps).Single(), Does.Contain("Duplicate"));
            Assert.That(ForgeSetupRegistry.Inspect(steps[2], steps, new CommandmentsReadiness(true, "0.45.0", "ready")).Status, Is.EqualTo(FORGE_SETUP_STATUS.READY));
        }
    }
}
