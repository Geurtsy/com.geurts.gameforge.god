// IMPORTANT: Follow the active Geurts technical, code, naming, authoring and folder techniques.
using NUnit.Framework;

namespace Geurts.GameForge.God.Editor.Tests
{
    /// <summary>Neutral optional-service evidence and defensive data ownership, requiring no platform SDK.</summary>
    internal sealed class PlatformServiceContractsTests
    {
        /// <summary>Cached writes and unknown effects cannot be mistaken for acknowledged success.</summary>
        [Test] public void CacheAcceptanceAndUncertainWritesRetainIndependentEvidence()
        {
            var cache = new ForgePlatformResult(FORGE_PLATFORM_OPERATION.LOCAL_CHANGE, "cache accepted");
            var uncertain = new ForgePlatformResult(FORGE_PLATFORM_OPERATION.UNKNOWN, "callback missing", true);
            Assert.That(cache.Succeeded, Is.False); Assert.That(uncertain.Succeeded, Is.False); Assert.That(uncertain.MayHaveCommitted, Is.True);
            Assert.That(new ForgePlatformResult(FORGE_PLATFORM_OPERATION.SUCCEEDED, "ack").Succeeded, Is.True);
        }
        /// <summary>Provider and consumer mutations cannot alter a frozen cloud read.</summary>
        [Test] public void CloudReadRetainsDefensiveCopiesAndAccountQualifiedRevision()
        {
            byte[] bytes = { 1, 2, 3 };
            var revision = new ForgeCloudRevision("provider", "account", "file", 1, 3, "checksum");
            var read = new ForgeCloudRead(new ForgePlatformResult(FORGE_PLATFORM_OPERATION.SUCCEEDED, "read"), bytes, revision);
            bytes[0] = 9; var consumer = read.Bytes; consumer[1] = 9;
            Assert.That(read.Bytes, Is.EqualTo(new byte[] { 1, 2, 3 })); Assert.That(read.Revision.UserId, Is.EqualTo("account"));
        }
    }
}
