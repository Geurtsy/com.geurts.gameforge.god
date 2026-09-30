// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using UnityEngine;

namespace Geurts.GameForge.God
{
    /// <summary>Audio readiness is independent of the provider brick's registration state.</summary>
    public enum FORGE_AUDIO_STATE { UNCONFIGURED, INITIALISING, READY, FAILED, STOPPING, STOPPED, SERVER_SUPPRESSED }

    /// <summary>Stable outcomes shared with optional consumers; acceptance does not promise audibility.</summary>
    public enum FORGE_AUDIO_STATUS
    {
        AUDIO_UNAVAILABLE, ACCEPTED, AUDIO_NOT_READY, SOUND_NOT_FOUND, INVALID_CONFIGURATION,
        BANK_NOT_READY, BANK_LOAD_FAILED, EVENT_NOT_FOUND, INVALID_PARAMETER, LISTENER_UNAVAILABLE,
        VOICE_LIMIT_REACHED, STALE_HANDLE, OWNER_RELEASED, CANCELLED, NATIVE_FAILURE, SAVE_FAILED
    }

    /// <summary>Designed player mix categories; these do not describe native mixer handles.</summary>
    public enum FORGE_AUDIO_CATEGORY { MASTER, MUSIC, SOUND_EFFECTS, AMBIENCE, INTERFACE, DIALOGUE }
    /// <summary>Persistence status is separate from whether a preference was accepted in memory.</summary>
    public enum FORGE_AUDIO_SAVE_STATE { SAVED, PENDING, FAILED }

    /// <summary>Backend-neutral one-shot intent. Identifiers are ordinal and case sensitive.</summary>
    public readonly struct ForgeAudioRequest
    {
        public readonly string SoundId;
        public readonly bool HasPosition;
        public readonly Vector3 Position;
        public readonly string CorrelationId;

        /// <summary>Creates a two-dimensional request.</summary>
        public ForgeAudioRequest(string soundId, string correlationId = null)
        { SoundId = soundId; CorrelationId = correlationId; HasPosition = false; Position = default; }

        /// <summary>Creates a request at a fixed world position.</summary>
        public ForgeAudioRequest(string soundId, Vector3 position, string correlationId = null)
        { SoundId = soundId; CorrelationId = correlationId; HasPosition = true; Position = position; }
    }

    /// <summary>Expected rejection is a value, not an exception or proof of audible playback.</summary>
    public readonly struct ForgeAudioResult
    {
        public bool Accepted => Status == FORGE_AUDIO_STATUS.ACCEPTED;
        public readonly FORGE_AUDIO_STATUS Status;
        public readonly string Explanation;
        public readonly string CorrelationId;

        /// <summary>Describes the result without exposing backend objects.</summary>
        public ForgeAudioResult(FORGE_AUDIO_STATUS status, string explanation = null, string correlationId = null)
        { Status = status; Explanation = explanation ?? string.Empty; CorrelationId = correlationId; }
    }

    /// <summary>Resolve through BrickContext.TryGet and refresh on CapabilityChanged. Main thread only.</summary>
    public interface IForgeAudioPlayback
    {
        FORGE_AUDIO_STATE State { get; }
        /// <summary>Requests an ordinal sound ID; acceptance does not promise audibility.</summary>
        ForgeAudioResult PlayOneShot(ForgeAudioRequest request);
    }

    /// <summary>Optional, backend-neutral player preferences. Mutations report acceptance separately from saving.</summary>
    public interface IForgeAudioPreferences
    {
        /// <summary>Reads the effective normalized volume for a valid category.</summary>
        float GetVolume(FORGE_AUDIO_CATEGORY category);
        /// <summary>Reads mute independently of the retained volume preference.</summary>
        bool GetMuted(FORGE_AUDIO_CATEGORY category);
        /// <summary>Accepts a finite value from zero to one and schedules player persistence.</summary>
        ForgeAudioResult SetVolume(FORGE_AUDIO_CATEGORY category, float volume);
        /// <summary>Updates mute without replacing the retained volume preference.</summary>
        ForgeAudioResult SetMuted(FORGE_AUDIO_CATEGORY category, bool muted);
        /// <summary>Removes only Audio player overrides and restores current project defaults.</summary>
        ForgeAudioResult ResetPreferences();
        /// <summary>Attempts pending persistence; failure leaves the current in-memory mix intact.</summary>
        ForgeAudioResult Flush();
        FORGE_AUDIO_SAVE_STATE SaveState { get; }
        event Action<FORGE_AUDIO_CATEGORY> Changed;
        event Action<FORGE_AUDIO_SAVE_STATE> SaveStateChanged;
    }
}
