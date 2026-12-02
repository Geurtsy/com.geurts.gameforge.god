// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using NUnit.Framework;

namespace Geurts.GameForge.God.Editor.Tests
{
    /// <summary>Checks platform-neutral identity, status and assembly dependency contracts.</summary>
    internal sealed class ForgePlatformContractTests
    {
        /// <summary>Verifies the named lifecycle contract using isolated owned resources.</summary>
        [Test] public void IdentityRetainsUInt64WithoutRoundingAndQualifiesItsProvider()
        {
            var identity = new ForgePlatformIdentity("steam", ulong.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture), "Name");
            Assert.That(identity.UserId, Is.EqualTo("18446744073709551615"));
            Assert.That(identity.Equals(new ForgePlatformIdentity("other", identity.UserId, "Name")), Is.False);
            Assert.That(identity.Equals(new ForgePlatformIdentity("steam", identity.UserId, "Changed")), Is.False);
            Assert.Throws<ArgumentException>(() => new ForgePlatformIdentity("steam", ""));
        }
        /// <summary>Verifies the named lifecycle contract using isolated owned resources.</summary>
        [Test] public void DisconnectedClientDoesNotImplyNativeSessionShutdownOrOverlayReadiness()
        {
            var snapshot = new ForgePlatformSnapshot("steam", FORGE_PLATFORM_AVAILABILITY.READY, "Offline client", true,
                FORGE_PLATFORM_FACT.UNAVAILABLE, FORGE_PLATFORM_FACT.AVAILABLE);
            Assert.That(snapshot.NativeSessionReady, Is.True);
            Assert.That(snapshot.ClientConnection, Is.EqualTo(FORGE_PLATFORM_FACT.UNAVAILABLE));
            Assert.That(snapshot.OverlayAvailability, Is.EqualTo(FORGE_PLATFORM_FACT.UNKNOWN));
        }
        /// <summary>Verifies the named lifecycle contract using isolated owned resources.</summary>
        [Test] public void NeutralContractsHaveNoSteamworksAssemblyReference()
        {
            foreach (var reference in typeof(IForgePlatformStatus).Assembly.GetReferencedAssemblies())
                Assert.That(reference.Name, Does.Not.Contain("steamworks").IgnoreCase);
        }
    }
}
