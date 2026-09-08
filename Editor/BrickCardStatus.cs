// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;

namespace Geurts.GameForge.God.Editor
{
    internal enum CARD_TONE { NEUTRAL, GREEN, ORANGE, BLUE, RED, PURPLE }

    /// <summary>One presentation policy for every package, including queued jobs and reload-persisted outcomes.</summary>
    internal sealed class BrickCardStatus
    {
        internal string Label, Message;
        internal CARD_TONE Tone;
        internal bool Busy;
        internal float Progress;

        internal static BrickCardStatus Read(BrickEntry entry, OperationRecord operation)
        {
            var status = new BrickCardStatus { Label = "NOT CHECKED", Message = entry.CheckMessage, Tone = CARD_TONE.NEUTRAL };
            if (entry.IsPlanned)
            {
                status.Label = "NOT RELEASED"; status.Tone = CARD_TONE.PURPLE;
                status.Message = "Planned package. A release is not available yet.";
                return status;
            }
            int jobIndex = operation.jobs.FindIndex(job => job.id == entry.Id);
            if (operation.state == OPERATION_STATE.RUNNING && jobIndex >= operation.index && jobIndex >= 0)
            {
                status.Busy = true; status.Progress = -1; status.Tone = CARD_TONE.BLUE;
                bool active = jobIndex == operation.index;
                status.Label = active ? operation.jobs[jobIndex].remove ? "REMOVING" : "INSTALLING" : "QUEUED";
                status.Message = active ? operation.message : "Waiting for " + (jobIndex - operation.index) + " earlier package operation(s).";
                return status;
            }
            switch (entry.UpdateState)
            {
                case UPDATE_STATE.CHECKING:
                    status.Label = "CHECKING FOR UPDATES"; status.Tone = CARD_TONE.BLUE; status.Busy = true; status.Progress = -1; break;
                case UPDATE_STATE.UP_TO_DATE:
                    status.Label = "UP TO DATE"; status.Tone = CARD_TONE.GREEN; status.Progress = 1; break;
                case UPDATE_STATE.INSTALLED_NEWER:
                    status.Label = "INSTALLED VERSION IS NEWER"; status.Tone = CARD_TONE.GREEN; status.Progress = 1; break;
                case UPDATE_STATE.AVAILABLE:
                    status.Label = entry.Installed == null ? "READY TO INSTALL" : "UPDATE AVAILABLE";
                    status.Tone = entry.Installed == null ? CARD_TONE.NEUTRAL : CARD_TONE.ORANGE; break;
                case UPDATE_STATE.LOCAL_DEVELOPMENT:
                    status.Label = "LOCAL SOURCE ACTIVE"; status.Tone = CARD_TONE.NEUTRAL; status.Progress = 0; break;
                case UPDATE_STATE.VERSION_WARNING:
                    status.Label = "REVIEW VERSION DIFFERENCES"; status.Tone = CARD_TONE.ORANGE; break;
                case UPDATE_STATE.FAILED:
                    status.Label = "CHECK FAILED"; status.Tone = CARD_TONE.RED; break;
            }
            if (!status.Busy && jobIndex >= 0)
            {
                if (operation.state == OPERATION_STATE.FAILED && jobIndex == operation.index)
                { status.Label = "OPERATION FAILED"; status.Tone = CARD_TONE.RED; status.Message = operation.message; status.Progress = 0; }
                else if (jobIndex < operation.index)
                    status.Message += "\nLast operation: " + operation.jobs[jobIndex].name + " completed successfully.";
                else if (operation.state == OPERATION_STATE.CANCELLED)
                    status.Message += "\nOperation cancelled. Packages and settings are unchanged.";
                else if (operation.state == OPERATION_STATE.FAILED && jobIndex > operation.index)
                    status.Message += "\nNot started because an earlier package operation failed.";
            }
            return status;
        }
    }
}
