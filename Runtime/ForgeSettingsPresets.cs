// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God
{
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
        public ForgeSettingsPreset(Guid id, string name, string description, bool isProtected = false, string error = "", string fingerprint = null)
        { Id = id; Name = name; Description = description; Protected = isProtected; Error = error; Fingerprint = fingerprint; }
    }
    /// <summary>Optional Settings-owned preset library; UI does not own XML or a second preference store.</summary>
    public interface IForgeSettingsPresets
    {
        /// <summary>Returns a bounded page; custom preset count has no artificial limit.</summary>
        IReadOnlyList<ForgeSettingsPreset> ListPresets(string search, int offset, int count);
        /// <summary>Captures selected stable IDs into a new file without applying effects. Pending is the default source.</summary>
        ForgeSettingsPreset CreatePreset(string name, string description, IEnumerable<string> settingIds, FORGE_PRESET_SOURCE source = FORGE_PRESET_SOURCE.PENDING_CONFIGURATION);
        /// <summary>Stages a preset's selected entries while retaining unrelated drafts.</summary>
        IReadOnlyList<string> StagePreset(Guid id, string expectedFingerprint = null);
        /// <summary>Changes display metadata without changing stable file identity.</summary>
        void RenamePreset(Guid id, string name, string description, string expectedFingerprint = null);
        /// <summary>Copies a preset under a new stable identity.</summary>
        ForgeSettingsPreset DuplicatePreset(Guid id, string name, string expectedFingerprint = null);
        /// <summary>Deletes only a named custom preset after explicit confirmation; current settings are unchanged.</summary>
        void DeletePreset(Guid id, bool confirmed, string expectedFingerprint = null);
        /// <summary>Imports validated same-game XML under a fresh stable identity and an explicit nonconflicting name.</summary>
        ForgeSettingsPreset ImportPreset(byte[] bytes, string name);
        /// <summary>Returns validated XML bytes for a custom preset; caller selects the export destination.</summary>
        byte[] ExportPreset(Guid id, string expectedFingerprint = null);
    }
}
