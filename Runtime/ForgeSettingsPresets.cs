// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God
{
    /// <summary>Optional document-scoped preset recovery. Recovery never stages or applies game settings.</summary>
    public interface IForgeSettingsPresetRecovery
    {
        /// <summary>Lists validated history for the selected custom preset only.</summary>
        /// <param name="preset">Whether this document is a named partial preset.</param>
        /// <returns>The preset backups result described above.</returns>
        IReadOnlyList<string> PresetBackups(Guid preset);
        /// <summary>Restores a caller-confirmed backup while preserving replaced bytes and checking the selected file fingerprint.</summary>
        /// <param name="preset">Whether this document is a named partial preset.</param>
        /// <param name="backup">Previously validated backup path.</param>
        /// <param name="expectedFingerprint">Fingerprint of the selected document version.</param>
        void RestorePreset(Guid preset, string backup, string expectedFingerprint);
    }
    /// <summary>Explicit preset capture source; capture never applies a pending change.</summary>
    public enum FORGE_PRESET_SOURCE { PENDING_CONFIGURATION, APPLIED_SETTINGS }
    /// <summary>Inert preset list metadata; details load only when selected.</summary>
    public sealed class ForgeSettingsPreset
    {
        public Guid Id { get; }
        public string Name { get; }
        public string Description { get; }
        public bool Protected { get; }
        public string Error { get; }
        public string Fingerprint { get; }
        /// <summary>Creates a library row without activating values.</summary>
        /// <param name="id">Stable preset GUID; the empty GUID identifies protected Default where supported.</param>
        /// <param name="name">Player-visible preset name, independent of its filename.</param>
        /// <param name="description">Explanation presented to the author or player.</param>
        /// <param name="isProtected">Whether this preset is the immutable developer Default.</param>
        /// <param name="error">Actionable failure detail, or empty when successful.</param>
        /// <param name="fingerprint">Fingerprint of the selected document version.</param>
        public ForgeSettingsPreset(Guid id, string name, string description, bool isProtected = false, string error = "", string fingerprint = null)
        { Id = id; Name = name; Description = description; Protected = isProtected; Error = error; Fingerprint = fingerprint; }
    }
    /// <summary>Optional Settings-owned preset library; UI does not own XML or a second preference store.</summary>
    public interface IForgeSettingsPresets
    {
        /// <summary>Returns a bounded page; custom preset count has no artificial limit.</summary>
        /// <param name="search">Case-insensitive library search text.</param>
        /// <param name="offset">Number of matching results to skip.</param>
        /// <param name="count">Maximum number of results to return.</param>
        /// <returns>The list presets result described above.</returns>
        IReadOnlyList<ForgeSettingsPreset> ListPresets(string search, int offset, int count);
        /// <summary>Captures selected stable IDs into a new file without applying effects. Pending is the default source.</summary>
        /// <param name="name">Player-visible preset name, independent of its filename.</param>
        /// <param name="description">Explanation presented to the author or player.</param>
        /// <param name="settingIds">Snapshot of explicitly selected stable identities.</param>
        /// <param name="source">Whether to capture pending desired configuration or observed applied values.</param>
        /// <returns>The create preset result described above.</returns>
        ForgeSettingsPreset CreatePreset(string name, string description, IEnumerable<string> settingIds, FORGE_PRESET_SOURCE source = FORGE_PRESET_SOURCE.PENDING_CONFIGURATION);
        /// <summary>Stages a preset's selected entries while retaining unrelated drafts.</summary>
        /// <param name="id">Stable preset GUID; the empty GUID identifies protected Default where supported.</param>
        /// <param name="expectedFingerprint">Fingerprint of the selected document version.</param>
        /// <returns>The stage preset result described above.</returns>
        IReadOnlyList<string> StagePreset(Guid id, string expectedFingerprint = null);
        /// <summary>Changes display metadata without changing stable file identity.</summary>
        /// <param name="id">Stable preset GUID; the empty GUID identifies protected Default where supported.</param>
        /// <param name="name">Player-visible preset name, independent of its filename.</param>
        /// <param name="description">Explanation presented to the author or player.</param>
        /// <param name="expectedFingerprint">Fingerprint of the selected document version.</param>
        void RenamePreset(Guid id, string name, string description, string expectedFingerprint = null);
        /// <summary>Copies a preset under a new stable identity.</summary>
        /// <param name="id">Stable preset GUID; the empty GUID identifies protected Default where supported.</param>
        /// <param name="name">Player-visible preset name, independent of its filename.</param>
        /// <param name="expectedFingerprint">Fingerprint of the selected document version.</param>
        /// <returns>The duplicate preset result described above.</returns>
        ForgeSettingsPreset DuplicatePreset(Guid id, string name, string expectedFingerprint = null);
        /// <summary>Deletes only a named custom preset after explicit confirmation; current settings are unchanged.</summary>
        /// <param name="id">Stable preset GUID; the empty GUID identifies protected Default where supported.</param>
        /// <param name="confirmed">Whether the player explicitly confirmed the operation.</param>
        /// <param name="expectedFingerprint">Fingerprint of the selected document version.</param>
        void DeletePreset(Guid id, bool confirmed, string expectedFingerprint = null);
        /// <summary>Imports validated same-game XML under a fresh stable identity and an explicit nonconflicting name.</summary>
        /// <param name="bytes">Bounded document bytes.</param>
        /// <param name="name">Player-visible preset name, independent of its filename.</param>
        /// <returns>The import preset result described above.</returns>
        ForgeSettingsPreset ImportPreset(byte[] bytes, string name);
        /// <summary>Returns validated XML bytes for a custom preset; caller selects the export destination.</summary>
        /// <param name="id">Stable preset GUID; the empty GUID identifies protected Default where supported.</param>
        /// <param name="expectedFingerprint">Fingerprint of the selected document version.</param>
        /// <returns>The export preset result described above.</returns>
        byte[] ExportPreset(Guid id, string expectedFingerprint = null);
    }
}
