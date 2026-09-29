// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;

namespace Geurts.GameForge.God
{
    /// <summary>Explicit recovery choice; preparing it stages a review and does not replace files.</summary>
    public enum FORGE_SETTINGS_RECOVERY { RESET, BACKUP, RETRY_AFTER_REPAIR }
    /// <summary>One external-merge overlap, retaining both values and reset provenance.</summary>
    public sealed class ForgeSettingsMergeConflict
    {
        public string Id { get; }
        public ForgeSettingValue Local { get; }
        public ForgeSettingValue External { get; }
        /// <summary>Creates a conflict; a null side denotes following Default.</summary>
        /// <param name="id">Stable owner-qualified identity.</param>
        /// <param name="local">Current local desired state including pending edits.</param>
        /// <param name="external">Detached document read from the external editor.</param>
        public ForgeSettingsMergeConflict(string id, ForgeSettingValue local, ForgeSettingValue external) { Id = id; Local = local; External = external; }
    }
    /// <summary>Optional file-review capability. No UI implementation needs a concrete Settings reference.</summary>
    public interface IForgeSettingsFiles
    {
        /// <summary>Enumerates validated backup identities available for explicit recovery.</summary>
        /// <returns>The available backups result described above.</returns>
        IReadOnlyList<string> AvailableBackups();
        /// <summary>Stages a validated recovery choice. The ordinary Apply action completes accepted recovery.</summary>
        /// <param name="choice">Explicit player recovery or confirmation choice.</param>
        /// <param name="backup">Previously validated backup path.</param>
        void PrepareRecovery(FORGE_SETTINGS_RECOVERY choice, string backup = null);
        /// <summary>Starts a current-file review, returning differing overlaps; no values activate.</summary>
        /// <returns>The begin external review result described above.</returns>
        IReadOnlyList<ForgeSettingsMergeConflict> BeginExternalReview();
        /// <summary>Stages the reviewed merge; null selected values explicitly reset those overlaps to Default.</summary>
        /// <param name="resolutions">Explicit choices for every overlapping external edit.</param>
        void CompleteExternalReview(IReadOnlyDictionary<string, ForgeSettingValue> resolutions);
    }
}
