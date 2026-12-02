// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Forge Logging Route behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class ForgeLoggingRouteTests
    {
        /// <summary>Records routed log messages and can simulate provider failure or recursive logging.</summary>
        private sealed class Provider : IForgeLogCapture
        {
            public int ContractVersion => 1;
            public readonly ConcurrentQueue<ForgeLogMessage> Records = new ConcurrentQueue<ForgeLogMessage>();
            public bool Throw, Reenter;
            /// <summary>Records one message unless the fixture is configured to fail and can trigger a recursive log.</summary>
            /// <param name="message">The log message routed by God.</param>
            public void Capture(ForgeLogMessage message) { if (Throw) throw new InvalidOperationException("Provider fault"); if (Reenter) ForgeLog.Warning("recursive"); Records.Enqueue(message); }
        }
        /// <summary>Asserts available Provider Captures Once Without Unity Or Ordinary Stack Trace using isolated fixture state.</summary>
        [Test] public void AvailableProviderCapturesOnceWithoutUnityOrOrdinaryStackTrace()
        {
            if (ForgeLog.CaptureAvailable) Assert.Ignore("Run in the God-only fixture without an already attached Diagnostics provider.");
            int native = 0; Application.LogCallback observe = (message, trace, type) => { if (message == "ordinary" || message == "recursive") native++; };
            Application.logMessageReceivedThreaded += observe;
            try
            {
                var capture = new Provider { Reenter = true }; using (ForgeLog.Attach(capture))
                {
                    ForgeLog.Info("ordinary"); Assert.That(capture.Records.Count, Is.EqualTo(1));
                    Assert.That(capture.Records.TryDequeue(out var record), Is.True); Assert.That(record.Details, Is.Empty);
                }
                ForgeLog.Error("ordinary"); Assert.That(native, Is.Zero);
            }
            finally { Application.logMessageReceivedThreaded -= observe; }
        }
        /// <summary>Asserts throwing Provider Becomes Unavailable And Retains Independent Failure using isolated fixture state.</summary>
        [Test] public void ThrowingProviderBecomesUnavailableAndRetainsIndependentFailure()
        {
            if (ForgeLog.CaptureAvailable) Assert.Ignore("Run in the God-only fixture.");
            using (ForgeLog.Attach(new Provider { Throw = true })) { ForgeLog.Warning("failure"); Assert.That(ForgeLog.CaptureAvailable, Is.False); Assert.That(ForgeLog.CaptureFailure, Does.Contain("Provider fault")); }
            var next = new Provider(); using (ForgeLog.Attach(next)) { Assert.That(ForgeLog.CaptureFailure, Is.Null); ForgeLog.Info("new provider"); Assert.That(next.Records.Count, Is.EqualTo(1)); }
        }
        /// <summary>Asserts worker Burst And Exception Preserve One Envelope Per Accepted Message using isolated fixture state.</summary>
        [Test] public void WorkerBurstAndExceptionPreserveOneEnvelopePerAcceptedMessage()
        {
            if (ForgeLog.CaptureAvailable) Assert.Ignore("Run in the God-only fixture.");
            var capture = new Provider(); using (ForgeLog.Attach(capture))
            {
                Parallel.For(0, 1024, index => ForgeLog.Info("worker"));
                ForgeLog.Exception(new InvalidOperationException("Exception context"));
                Assert.That(capture.Records.Count, Is.EqualTo(1025));
                bool details = false; foreach (var record in capture.Records) if (record.Details.Contains("Exception context")) details = true;
                Assert.That(details, Is.True);
            }
        }
        /// <summary>Asserts absent Provider Does Not Construct Envelopes Or Grow Per Call Allocation using isolated fixture state.</summary>
        [Test] public void AbsentProviderDoesNotConstructEnvelopesOrGrowPerCallAllocation()
        {
            if (ForgeLog.CaptureAvailable) Assert.Ignore("Run in the God-only fixture.");
            for (int i = 0; i < 32; i++) ForgeLog.Info("no provider");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++) ForgeLog.Info("no provider");
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.EqualTo(0), "This measures the warmed facade with constant input; callers must guard their own dynamic formatting.");
        }
    }
}
