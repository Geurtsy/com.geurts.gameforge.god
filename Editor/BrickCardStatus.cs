// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;

namespace Geurts.GameForge.God.Editor
{
    internal enum CARD_TONE { NEUTRAL, GREEN, ORANGE, BLUE, RED, PURPLE }

    /// <summary>Read-only package card status derived from catalogue evidence and the current operation record.</summary>
    internal readonly struct BrickCardStatus
    {
        internal readonly string Label, Message;
        internal readonly CARD_TONE Tone;
        internal readonly bool Busy;
        internal readonly float Progress;

        /// <summary>Captures the visible label, detail, severity and progress for a single card.</summary>
        /// <param name="label">Short state shown on the card.</param>
        /// <param name="message">Available evidence or actionable detail.</param>
        /// <param name="tone">Semantic colour of the visible status.</param>
        /// <param name="busy">Whether current work owns the card.</param>
        /// <param name="progress">Reported fraction, or negative for indeterminate work.</param>
        private BrickCardStatus(string label, string message, CARD_TONE tone, bool busy = false, float progress = 0)
        {
            Label = label;
            Message = message;
            Tone = tone;
            Busy = busy;
            Progress = progress;
        }

        /// <summary>Reports current package or update state without letting incomplete operation records hide catalogue cards.</summary>
        /// <param name="entry">Catalogue and installed state for this card.</param>
        /// <param name="operation">Latest operation record, which can be absent or incomplete after a reload.</param>
        /// <returns>The label, message, tone, and progress visible to the dashboard.</returns>
        internal static BrickCardStatus Read(BrickEntry entry, OperationRecord operation)
        {
            if (entry.IsPlanned)
                return new BrickCardStatus("NOT RELEASED", "Planned package. A release is not available yet.", CARD_TONE.PURPLE);

            var jobs = operation?.jobs;
            int current = operation?.index ?? -1;
            int jobIndex = -1;
            if (jobs != null && current >= 0 && current <= jobs.Count)
            {
                // An incomplete active slot cannot justify per-package claims about running work.
                if (operation.state != OPERATION_STATE.RUNNING || (current < jobs.Count && jobs[current] != null))
                    jobIndex = FindJob(jobs, entry.Id);
            }

            if (jobIndex >= 0 && jobIndex >= current && operation.state == OPERATION_STATE.RUNNING)
            {
                if (jobIndex == current)
                    return new BrickCardStatus(jobs[jobIndex].remove ? "REMOVING" : "INSTALLING", operation.message, CARD_TONE.BLUE, true, -1);
                return new BrickCardStatus("QUEUED", "Waiting for " + (jobIndex - current) + " earlier package operation(s).", CARD_TONE.BLUE, true, -1);
            }

            string label = "NOT CHECKED";
            string message = entry.CheckMessage;
            CARD_TONE tone = CARD_TONE.NEUTRAL;
            float progress = 0;
            switch (entry.UpdateState)
            {
                case UPDATE_STATE.CHECKING:
                    return new BrickCardStatus("CHECKING FOR UPDATES", message, CARD_TONE.BLUE, true, -1);
                case UPDATE_STATE.UP_TO_DATE:
                    label = "UP TO DATE"; tone = CARD_TONE.GREEN; progress = 1; break;
                case UPDATE_STATE.INSTALLED_NEWER:
                    label = "INSTALLED VERSION IS NEWER"; tone = CARD_TONE.GREEN; progress = 1; break;
                case UPDATE_STATE.AVAILABLE:
                    label = entry.Installed == null ? "READY TO INSTALL" : "UPDATE AVAILABLE";
                    tone = entry.Installed == null ? CARD_TONE.NEUTRAL : CARD_TONE.ORANGE; break;
                case UPDATE_STATE.LOCAL_DEVELOPMENT:
                    label = "UNSUPPORTED SOURCE"; tone = CARD_TONE.ORANGE; break;
                case UPDATE_STATE.VERSION_WARNING:
                    label = "REVIEW VERSION DIFFERENCES"; tone = CARD_TONE.ORANGE; break;
                case UPDATE_STATE.FAILED:
                    label = "CHECK FAILED"; tone = CARD_TONE.RED; break;
            }

            if (jobIndex >= 0)
            {
                if (operation.state == OPERATION_STATE.FAILED && jobIndex == current)
                    return new BrickCardStatus("OPERATION FAILED", operation.message, CARD_TONE.RED);
                if (jobIndex < current)
                    message += "\nLast operation: " + jobs[jobIndex].name + " completed successfully.";
                else if (operation.state == OPERATION_STATE.CANCELLED)
                    message += "\nOperation cancelled. Packages and settings are unchanged.";
                else if (operation.state == OPERATION_STATE.FAILED && jobIndex > current)
                    message += "\nNot started because an earlier package operation failed.";
            }
            return new BrickCardStatus(label, message, tone, progress: progress);
        }

        /// <summary>Finds the first matching package job while skipping empty slots in retained records.</summary>
        /// <param name="jobs">Current job order.</param>
        /// <param name="id">Exact package ID displayed by this card.</param>
        /// <returns>The matching index, or minus one if the record has no matching job.</returns>
        private static int FindJob(List<PackageJob> jobs, string id)
        {
            for (int index = 0; index < jobs.Count; index++)
                if (jobs[index]?.id == id) return index;
            return -1;
        }
    }
}
