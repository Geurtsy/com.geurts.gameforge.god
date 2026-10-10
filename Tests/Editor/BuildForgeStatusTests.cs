// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Build Forge Status behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class BuildForgeStatusTests
    {
        private Func<BuildForgeStepStatus[]> _evaluate;
        private Func<CommandmentsReadiness> _foundation;
        private Func<string> _waiting;
        /// <summary>Creates isolated fixture inputs and captures state needed for restoration after this test.</summary>
        [SetUp] public void Setup()
        {
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero);
            _evaluate = BuildForgeStatus.EvaluateForTests; _foundation = BuildForgeStatus.EvaluateFoundationForTests; _waiting = BuildForgeStatus.WaitingReasonForTests;
            BuildForgeStatus.WaitingReasonForTests = () => null;
            BuildForgeStatus.EvaluateFoundationForTests = () => new CommandmentsReadiness(true, "0.45.0", "Local content ready");
            BuildForgeStatus.EvaluateForTests = () => new[] { new BuildForgeStepStatus("BigBang bootstrap", true, "Saved bootstrap ready") };
        }
        /// <summary>Restores the fixture's prior state and disposes only resources created by this test.</summary>
        [TearDown] public void Teardown()
        {
            BuildForgeStatus.EvaluateForTests = _evaluate; BuildForgeStatus.EvaluateFoundationForTests = _foundation; BuildForgeStatus.WaitingReasonForTests = _waiting;
            Assert.That(BuildForgeStatus.ObserverCount, Is.Zero, "Closed observers must release monitoring.");
        }
        /// <summary>Asserts foundation And Bootstrap Are Distinct And Optional Tools Are Not Counted using isolated fixture state.</summary>
        [Test] public void FoundationAndBootstrapAreDistinctAndOptionalToolsAreNotCounted()
        {
            bool content = false;
            BuildForgeStatus.EvaluateFoundationForTests = () => new CommandmentsReadiness(content, null, "Acquire compatible local content");
            using (BuildForgeStatus.Subscribe(() => { }))
            {
                BuildForgeStatus.Tick(); Assert.That(BuildForgeStatus.StepCount, Is.EqualTo(1)); Assert.That(BuildForgeStatus.Steps[0].Complete, Is.True);
                Assert.That(BuildForgeStatus.IsComplete, Is.False); Assert.That(BuildForgeStatus.ProgressText, Does.Contain("Commandments"));
                content = true; BuildForgeStatus.RequestRefresh(); Assert.That(BuildForgeStatus.IsComplete, Is.False);
                BuildForgeStatus.Tick(); Assert.That(BuildForgeStatus.IsComplete, Is.True);
            }
        }
        /// <summary>Asserts observers Share One Evaluation And Final Disposal Stops Work using isolated fixture state.</summary>
        [Test] public void ObserversShareOneEvaluationAndFinalDisposalStopsWork()
        {
            int calls = 0, notifications = 0;
            BuildForgeStatus.EvaluateForTests = () => { calls++; return new[] { new BuildForgeStepStatus("BigBang bootstrap", true, "Ready") }; };
            var first = BuildForgeStatus.Subscribe(() => notifications++); var second = BuildForgeStatus.Subscribe(() => notifications++);
            try
            {
                BuildForgeStatus.Tick(); for (int i = 0; i < 30; i++) BuildForgeStatus.Tick(); Assert.That(calls, Is.EqualTo(1));
                first.Dispose(); BuildForgeStatus.RequestRefresh(); BuildForgeStatus.Tick(); Assert.That(calls, Is.EqualTo(2));
                second.Dispose(); int before = notifications; BuildForgeStatus.Tick(); Assert.That(calls, Is.EqualTo(2)); Assert.That(notifications, Is.EqualTo(before));
            }
            finally { first.Dispose(); second.Dispose(); }
        }
        /// <summary>Asserts busy And Changed Inputs Withdraw Cached Readiness using isolated fixture state.</summary>
        [Test] public void BusyAndChangedInputsWithdrawCachedReadiness()
        {
            string waiting = null; bool complete = true;
            BuildForgeStatus.WaitingReasonForTests = () => waiting;
            BuildForgeStatus.EvaluateForTests = () => new[] { new BuildForgeStepStatus("BigBang bootstrap", complete, "Missing scene") };
            using (BuildForgeStatus.Subscribe(() => { }))
            {
                BuildForgeStatus.Tick(); Assert.That(BuildForgeStatus.IsComplete, Is.True);
                waiting = "Unity is importing"; BuildForgeStatus.Tick(); Assert.That(BuildForgeStatus.IsCurrent, Is.False);
                complete = false; waiting = null; BuildForgeStatus.Tick(); Assert.That(BuildForgeStatus.IsComplete, Is.False); Assert.That(BuildForgeStatus.NextStep, Is.Zero);
                complete = true; BuildForgeStatus.RequestRefresh(); Assert.That(BuildForgeStatus.IsCurrent, Is.False); BuildForgeStatus.Tick(); Assert.That(BuildForgeStatus.IsComplete, Is.True);
            }
        }
    }
}
