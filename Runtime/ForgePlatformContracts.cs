// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;

namespace Geurts.GameForge.God
{
    /// <summary>Platform service lifetime; connectivity, identity and overlay evidence remain independent.</summary>
    public enum FORGE_PLATFORM_AVAILABILITY { DISABLED, UNCONFIGURED, UNAVAILABLE, STARTING, READY, FAILED, STOPPED }
    /// <summary>A separately observed platform fact. Unknown must never be presented as available.</summary>
    public enum FORGE_PLATFORM_FACT { UNKNOWN, UNAVAILABLE, AVAILABLE }

    /// <summary>Immutable provider-qualified user identity. Identifiers retain their exact lossless string representation.</summary>
    public sealed class ForgePlatformIdentity : IEquatable<ForgePlatformIdentity>
    {
        public string ProviderId { get; }
        public string UserId { get; }
        public string DisplayName { get; }
        /// <summary>Captures an observed identity without acquiring or authenticating a platform session.</summary>
        /// <param name="providerId">The provider's stable identity.</param>
        /// <param name="userId">An opaque, lossless user identifier owned by that provider.</param>
        /// <param name="displayName">Optional current presentation name; never an authentication credential.</param>
        public ForgePlatformIdentity(string providerId, string userId, string displayName = "")
        {
            if (string.IsNullOrWhiteSpace(providerId)) throw new ArgumentException("A provider identity is required.", nameof(providerId));
            if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("An observed user identity is required.", nameof(userId));
            ProviderId = providerId; UserId = userId; DisplayName = displayName ?? "";
        }
        /// <summary>Compares provider, exact identifier and current display name.</summary>
        /// <param name="other">Another observed identity.</param>
        /// <returns>Whether all captured values agree.</returns>
        public bool Equals(ForgePlatformIdentity other) => other != null && ProviderId == other.ProviderId && UserId == other.UserId && DisplayName == other.DisplayName;
        /// <summary>Compares another object with this immutable identity.</summary>
        /// <param name="obj">The object to compare.</param>
        /// <returns>Whether it represents the same captured values.</returns>
        public override bool Equals(object obj) => Equals(obj as ForgePlatformIdentity);
        /// <summary>Returns a hash of the exact captured values.</summary>
        /// <returns>A value suitable for a managed collection.</returns>
        public override int GetHashCode() => HashCode.Combine(ProviderId, UserId, DisplayName);
    }

    /// <summary>Immutable cached platform observations. Reading this object never initializes a provider.</summary>
    public sealed class ForgePlatformSnapshot
    {
        public string ProviderId { get; }
        public FORGE_PLATFORM_AVAILABILITY Availability { get; }
        public string Reason { get; }
        public bool NativeSessionReady { get; }
        public FORGE_PLATFORM_FACT ClientConnection { get; }
        public FORGE_PLATFORM_FACT IdentityAvailability { get; }
        public FORGE_PLATFORM_FACT OverlayAvailability { get; }
        public FORGE_PLATFORM_FACT OverlayActive { get; }
        /// <summary>Freezes independent facts observed by the owning provider.</summary>
        /// <param name="providerId">Stable provider identity.</param>
        /// <param name="availability">The service lifetime state.</param>
        /// <param name="reason">Current explanation and useful next action.</param>
        /// <param name="nativeSessionReady">Whether this provider owns a successfully initialized native session.</param>
        /// <param name="clientConnection">Observed current connectivity; a disconnection need not end the session.</param>
        /// <param name="identityAvailability">Whether a current identity has been observed.</param>
        /// <param name="overlayAvailability">Observed overlay support, independently of overlay activation.</param>
        /// <param name="overlayActive">Current activation observation, so late consumers can reconcile without waiting for another event.</param>
        public ForgePlatformSnapshot(string providerId, FORGE_PLATFORM_AVAILABILITY availability, string reason,
            bool nativeSessionReady = false, FORGE_PLATFORM_FACT clientConnection = FORGE_PLATFORM_FACT.UNKNOWN,
            FORGE_PLATFORM_FACT identityAvailability = FORGE_PLATFORM_FACT.UNKNOWN, FORGE_PLATFORM_FACT overlayAvailability = FORGE_PLATFORM_FACT.UNKNOWN,
            FORGE_PLATFORM_FACT overlayActive = FORGE_PLATFORM_FACT.UNKNOWN)
        {
            if (string.IsNullOrWhiteSpace(providerId)) throw new ArgumentException("A provider identity is required.", nameof(providerId));
            ProviderId = providerId; Availability = availability; Reason = reason ?? "";
            NativeSessionReady = nativeSessionReady; ClientConnection = clientConnection;
            IdentityAvailability = identityAvailability; OverlayAvailability = overlayAvailability;
            OverlayActive = overlayActive;
        }
    }
    /// <summary>Optional platform provider's cached status, available through BrickContext.TryGet.</summary>
    public interface IForgePlatformStatus { ForgePlatformSnapshot Snapshot { get; } }
    /// <summary>Optional current identity observation, independent of server authentication or entitlement enforcement.</summary>
    public interface IForgePlatformIdentity
    {
        /// <summary>Returns cached current identity without initializing, polling or contacting a platform.</summary>
        /// <param name="identity">The current observation, or null when unavailable.</param>
        /// <returns>Whether a valid identity is currently available.</returns>
        bool TryGetIdentity(out ForgePlatformIdentity identity);
    }
    /// <summary>A material status or identity observation changed on Unity's main thread.</summary>
    public readonly struct ForgePlatformStatusChanged
    {
        public ForgePlatformSnapshot Snapshot { get; }
        /// <summary>Freezes the changed status notification.</summary>
        /// <param name="snapshot">The new immutable observation.</param>
        public ForgePlatformStatusChanged(ForgePlatformSnapshot snapshot) { Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot)); }
    }
    /// <summary>Provider-qualified overlay activation evidence; consumers decide their own gameplay behavior.</summary>
    public readonly struct ForgePlatformOverlayChanged
    {
        public string ProviderId { get; }
        public FORGE_PLATFORM_FACT Active { get; }
        /// <summary>Captures an observed active, inactive or unknown overlay state.</summary>
        /// <param name="providerId">Stable provider identity.</param>
        /// <param name="active">Available means active; unavailable means inactive; unknown means unobserved.</param>
        public ForgePlatformOverlayChanged(string providerId, FORGE_PLATFORM_FACT active)
        {
            if (string.IsNullOrWhiteSpace(providerId)) throw new ArgumentException("A provider identity is required.", nameof(providerId));
            ProviderId = providerId; Active = active;
        }
    }
}
