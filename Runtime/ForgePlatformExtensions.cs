// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God
{
    /// <summary>Optional cloud extension binding every operation, including create-only writes, to explicitly approved account identity.</summary>
    public interface IForgeAccountCloudStorage : IForgeCloudStorage
    {
        /// <summary>Observes the currently usable cloud account without initializing a provider or enabling cloud.</summary>
        /// <returns>Current identity only when native session, connection and account/app opt-in are usable.</returns>
        ForgePlatformValue<ForgePlatformIdentity> GetCloudAccount();
        /// <summary>Reads only for the caller-approved account, rejecting a changed account before dispatch and after completion.</summary>
        Task<ForgeCloudRead> ReadForAccountAsync(string fileId, ForgePlatformIdentity account, CancellationToken cancellation = default);
        /// <summary>Writes only for the caller-approved account; null expected remains create-only and never permits account migration.</summary>
        Task<ForgePlatformResult> WriteForAccountAsync(string fileId, byte[] bytes, ForgePlatformIdentity account, ForgeCloudRevision expected = null, CancellationToken cancellation = default);
    }

    /// <summary>One provider-defined presence field. Exact external keys and localization tokens retain their provider spelling.</summary>
    public sealed class ForgePresenceField
    {
        public string Key { get; }
        public string Value { get; }
        /// <summary>Freezes an authored field without publishing it.</summary>
        public ForgePresenceField(string key, string value) { Key = key; Value = value; }
    }

    /// <summary>Owned presence publication; disposal releases only this publication's fields and never shuts down the platform.</summary>
    public sealed class ForgePresencePublication : IDisposable
    {
        private Action _release;
        public ForgePlatformResult Result { get; }
        /// <summary>Captures provider acceptance and optional owned cleanup.</summary>
        public ForgePresencePublication(ForgePlatformResult result, Action release = null)
        { Result = result ?? throw new ArgumentNullException(nameof(result)); _release = release; }
        /// <summary>Releases this publication once; provider cleanup failures remain visible to the caller.</summary>
        public void Dispose() { var release = _release; _release = null; release?.Invoke(); }
    }

    /// <summary>Optional explicit presence publication. Neither localization configuration nor friends' observed display is implied.</summary>
    public interface IForgeRichPresence
    {
        /// <summary>Publishes a bounded authored field set and returns its exclusive lifetime; no game state is inferred.</summary>
        ForgePresencePublication Publish(IReadOnlyList<ForgePresenceField> fields);
    }

    /// <summary>Named client pages supported by the optional overlay provider.</summary>
    public enum FORGE_OVERLAY_PAGE { FRIENDS, COMMUNITY, PLAYERS, SETTINGS, ACHIEVEMENTS, STATS }

    /// <summary>Read-only current application facts, not entitlement enforcement or server authentication.</summary>
    public sealed class ForgePlatformApplication
    {
        public string ApplicationId { get; }
        public string Language { get; }
        public int BuildId { get; }
        public bool Subscribed { get; }
        public bool FamilyShared { get; }
        /// <summary>Freezes the platform's current application observations.</summary>
        public ForgePlatformApplication(string applicationId, string language, int buildId, bool subscribed, bool familyShared)
        { ApplicationId = applicationId; Language = language; BuildId = buildId; Subscribed = subscribed; FamilyShared = familyShared; }
    }

    /// <summary>One bounded friend-list observation; persona state is provider-defined presentation data.</summary>
    public sealed class ForgePlatformFriend
    {
        public ForgePlatformIdentity Identity { get; }
        public string State { get; }
        /// <summary>Freezes one observed friend without sending a message or invitation.</summary>
        public ForgePlatformFriend(ForgePlatformIdentity identity, string state) { Identity = identity; State = state; }
    }

    /// <summary>Optional client utilities with explicit UI actions and bounded read-only observations.</summary>
    public interface IForgePlatformClient
    {
        /// <summary>Reads current application metadata without changing subscription or account state.</summary>
        ForgePlatformValue<ForgePlatformApplication> GetApplication();
        /// <summary>Reads up to a caller-selected bound of current friends; does not request chat histories.</summary>
        ForgePlatformValue<IReadOnlyList<ForgePlatformFriend>> GetFriends(int maximumCount = 100);
        /// <summary>Checks local DLC availability for an explicit provider application identity; never buys, installs or uninstalls content.</summary>
        ForgePlatformValue<bool> IsContentInstalled(string applicationId);
        /// <summary>Requests an explicit overlay page. Acceptance never proves the overlay rendered.</summary>
        ForgePlatformResult OpenOverlay(FORGE_OVERLAY_PAGE page);
        /// <summary>Requests the provider's screenshot action. Acceptance is not a saved-file or upload acknowledgement.</summary>
        ForgePlatformResult RequestScreenshot();
    }
}
