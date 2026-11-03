// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises shared ownership without loading or initializing a vendor SDK.</summary>
    public sealed class NativeSessionTests
    {
        /// <summary>Records dependent cleanup independently of provider shutdown.</summary>
        private sealed class Resource : IDisposable
        {
            private readonly Action _close;
            /// <summary>Captures one bounded cleanup observation.</summary>
            internal Resource(Action close) { _close = close; }
            /// <summary>Runs the injected cleanup.</summary>
            public void Dispose() { _close(); }
        }
        /// <summary>Supplies cached observations and a managed callback pump.</summary>
        private sealed class Source : IForgeNativeSessionSource
        {
            internal readonly List<string> Calls = new List<string>();
            internal Action OnPump;
            public ForgeNativeSessionContext Context { get; internal set; } = new ForgeNativeSessionContext("steam", "42", "77", true);
            /// <summary>Records a shared callback dispatch.</summary>
            public void Pump() { Calls.Add("pump"); OnPump?.Invoke(); }
            /// <summary>Records the final provider release.</summary>
            public void Dispose() { Calls.Add("shutdown"); }
        }
        /// <summary>Proves either module can reserve first, sharing identity and exactly one pump per frame.</summary>
        [TestCase("com.geurts.gameforge.steam")]
        [TestCase("com.geurts.gameforge.multiplayer")]
        public void EitherOwnerSharesOnePumpAndConsumerReleasePreservesProvider(string ownerId)
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source();
            using var owner = registry.Reserve(ownerId, "steam", "42", source); owner.Activate();
            Assert.That(registry.TryAcquire("steam", "42", out var consumer), Is.True);
            Assert.That(consumer.IsOwner, Is.False); Assert.That(consumer.Context.AccountId, Is.EqualTo("77"));
            consumer.Pump(10); owner.Pump(10); owner.Pump(11); consumer.Pump(11);
            consumer.Dispose(); owner.Pump(12);
            Assert.That(source.Calls, Is.EqualTo(new[] { "pump", "pump", "pump" }));
            owner.Dispose(); owner.Dispose(); Assert.That(source.Calls[source.Calls.Count - 1], Is.EqualTo("shutdown"));
        }
        /// <summary>Rejects pending reservations, a second initializer and a different application without dispatch.</summary>
        [Test]
        public void ReservationBlocksReentrantAndMismatchedInitialization()
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source();
            using var owner = registry.Reserve("owner", "steam", "42", source);
            Assert.Throws<InvalidOperationException>(() => registry.TryAcquire("steam", "42", out _));
            Assert.Throws<InvalidOperationException>(() => registry.Reserve("other", "steam", "42", new Source()));
            owner.Activate(); Assert.Throws<InvalidOperationException>(() => registry.TryAcquire("steam", "43", out _));
            Assert.That(source.Calls, Is.Empty);
        }
        /// <summary>Closes all borrowers and their resources before shutdown, even if a dependent throws.</summary>
        [Test]
        public void OwnerWithdrawalClosesEveryDependentBeforeShutdown()
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source();
            var owner = registry.Reserve("owner", "steam", "42", source); owner.Activate();
            registry.TryAcquire("steam", "42", out var consumer);
            owner.Own(new Resource(() => source.Calls.Add("owner_callback")));
            consumer.Own(new Resource(() => source.Calls.Add("lobby")));
            consumer.Own(new Resource(() => { source.Calls.Add("transport"); throw new InvalidOperationException("controlled cleanup"); }));
            Assert.Throws<AggregateException>(() => owner.Dispose());
            Assert.That(source.Calls, Is.EqualTo(new[] { "transport", "lobby", "owner_callback", "shutdown" }));
            Assert.That(consumer.Available, Is.False); Assert.That(consumer.Context, Is.Null);
            Assert.Throws<InvalidOperationException>(() => consumer.Pump(10)); consumer.Dispose();
        }
        /// <summary>Defers SDK shutdown when the owner is released inside a native callback.</summary>
        [Test]
        public void WithdrawalDuringPumpDefersShutdownUntilCallbackReturns()
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source();
            var owner = registry.Reserve("owner", "steam", "42", source); owner.Activate();
            registry.TryAcquire("steam", "42", out var consumer);
            source.OnPump = () => { owner.Dispose(); source.Calls.Add("callback_return"); };
            Assert.Throws<InvalidOperationException>(() => consumer.Pump(10));
            Assert.That(source.Calls, Is.EqualTo(new[] { "pump", "callback_return", "shutdown" }));
        }
        /// <summary>Invalidates both consumers after account changes or callback exceptions.</summary>
        [TestCase(false)] [TestCase(true)]
        public void ChangedIdentityAndPumpFailureWithdrawTheSession(bool fail)
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source();
            var owner = registry.Reserve("owner", "steam", "42", source); owner.Activate();
            registry.TryAcquire("steam", "42", out var consumer);
            source.OnPump = () => { if (fail) throw new InvalidOperationException("controlled callback failure"); source.Context = new ForgeNativeSessionContext("steam", "42", "88", true); };
            Assert.Catch<Exception>(() => consumer.Pump(10));
            Assert.That(owner.Available || consumer.Available, Is.False);
            Assert.That(source.Calls, Is.EqualTo(new[] { "pump", "shutdown" }));
        }
        /// <summary>Does not treat a connection outage as a new identity or another native initialization.</summary>
        [Test]
        public void CachedDisconnectRemainsDistinctFromIdentityWithdrawal()
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source();
            using var owner = registry.Reserve("owner", "steam", "42", source); owner.Activate();
            source.OnPump = () => source.Context = new ForgeNativeSessionContext("steam", "42", "77", false);
            owner.Pump(10); Assert.That(owner.Available, Is.True); Assert.That(owner.Context.Connected, Is.False);
        }
        /// <summary>Rejects an incorrectly initialized application before exposing its identity to consumers.</summary>
        [Test]
        public void ActivationRequiresObservedMatchingContext()
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source();
            using var owner = registry.Reserve("owner", "steam", "43", source);
            Assert.Throws<InvalidOperationException>(() => owner.Activate()); Assert.That(owner.Available, Is.False);
            owner.Dispose(); Assert.That(source.Calls, Is.EqualTo(new[] { "shutdown" }));
        }
        /// <summary>Checks warmed managed arbitration adds no per-frame allocation while the native context is stable.</summary>
        [Test]
        public void StableSharedPumpHasNoManagedArbitrationAllocation()
        {
            using var registry = new ForgeNativeSessionRegistry(); var source = new Source(); source.Calls.Capacity = 2048;
            using var owner = registry.Reserve("owner", "steam", "42", source); owner.Activate();
            for (int frame = 0; frame < 32; frame++) owner.Pump(frame);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int frame = 32; frame < 1032; frame++) owner.Pump(frame);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero, "The managed coordinator must not allocate a new error list per normal frame.");
        }
    }
}
