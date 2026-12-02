// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.

using System;

namespace Geurts.GameForge.God.Editor.Commandments
{
    internal sealed class UpdateProgress
    {
        internal UpdateProgress(string message, float fraction = -1f)
        {
            Message = message;
            Fraction = fraction;
        }

        internal string Message { get; }
        // A negative fraction means the operation has no measurable total.
        internal float Fraction { get; }
        internal CommandmentsDownloadProgress Download { get; private set; }

        internal static UpdateProgress ForDownload(long received, long? total, bool complete = false)
        {
            var download = new CommandmentsDownloadProgress(received, total, complete);
            return new UpdateProgress(download.SizeLabel, download.Fraction ?? -1f) { Download = download };
        }
    }

    internal sealed class UpdateStatus
    {
        internal DOCUMENTATION_AVAILABILITY Availability { get; set; }
        internal string InstalledVersion { get; set; } = "Unknown";
        internal string AvailableVersion { get; set; } = "Not checked";
        internal string InstalledCommit { get; set; }
        internal string RemoteCommit { get; set; }
        internal string Message { get; set; } = "Choose Check for updates to refresh Git versions.";
        internal string LastChecked { get; private set; } = "Not checked yet";
        internal bool IsChecking { get; private set; }
        internal bool Failed { get; set; }
        internal UpdateProgress Progress { get; set; }
        internal CommandmentsDownloadProgress Download { get; private set; }

        /// <summary>Candidate-bound estimate, or null when no matching observation is available.</summary>
        internal CommandmentsDownloadEstimate Estimate { get; private set; }
        /// <summary>Time of the read-only observation of the official candidate.</summary>
        internal DateTimeOffset? SourceObservedAtUtc { get; private set; }
        /// <summary>Time the separately read or fully updated local version was recorded.</summary>
        internal DateTimeOffset? LocalObservedAtUtc { get; private set; }
        /// <summary>Version last read from the local authority, independent of the comparison commit.</summary>
        internal string LocalObservedVersion { get; private set; } = "Unknown";

        /// <summary>Records the local version after a separate offline read or full managed replacement.</summary>
        internal void ObserveLocalVersion(string version)
        {
            InstalledVersion = LocalObservedVersion = version;
            LocalObservedAtUtc = DateTimeOffset.UtcNow;
        }

        /// <summary>Records the selected candidate independently of any verified local write.</summary>
        internal void ObserveCandidate(string version, string commit)
        {
            AvailableVersion = version;
            RemoteCommit = commit;
            SourceObservedAtUtc = DateTimeOffset.UtcNow;
        }

        internal void ClearDownload() => Download = null;

        /// <summary>Discards the previous candidate before resolving the next remote action.</summary>
        internal void ClearCandidate()
        {
            Estimate = null;
            SourceObservedAtUtc = null;
            RemoteCommit = null;
            AvailableVersion = "Not checked";
        }

        internal void Report(UpdateProgress progress)
        {
            Progress = progress;
            if (progress.Download != null) Download = progress.Download;
            Message = progress.Message;
        }

        internal void BeginCheck()
        {
            IsChecking = true;
            ClearDownload();
            Failed = false;
            Availability = DOCUMENTATION_AVAILABILITY.UNKNOWN;
            ClearCandidate();
            AvailableVersion = "Checking...";
            Message = "Connecting to Git and resolving the selected revision...";
            Progress = new UpdateProgress(Message);
        }

        internal void CompleteCheck(string version, string commit, bool canCompare, CommandmentsDownloadEstimate estimate = null)
        {
            ObserveCandidate(version, commit);
            Estimate = estimate;
            Availability = Compare(InstalledCommit, commit, canCompare);
            Message = Availability == DOCUMENTATION_AVAILABILITY.CURRENT
                ? "Up to date with the checked Git revision."
                : canCompare
                    ? "Update available. Git differs from the installed revision, or no successful install is recorded."
                    : "Git version retrieved. This installation has no Git revision to compare.";
            FinishCheck();
        }

        internal void FailCheck(string message)
        {
            ClearCandidate();
            AvailableVersion = "Unavailable";
            Availability = DOCUMENTATION_AVAILABILITY.UNKNOWN;
            Failed = true;
            Message = message + " Use Check for updates to retry.";
            FinishCheck();
        }

        internal static DOCUMENTATION_AVAILABILITY Compare(string installed, string remote, bool canCompare)
        {
            if (!canCompare || string.IsNullOrEmpty(remote))
                return DOCUMENTATION_AVAILABILITY.UNKNOWN;
            return string.Equals(installed, remote, StringComparison.OrdinalIgnoreCase)
                ? DOCUMENTATION_AVAILABILITY.CURRENT : DOCUMENTATION_AVAILABILITY.UPDATE_AVAILABLE;
        }

        private void FinishCheck()
        {
            IsChecking = false;
            Progress = null;
            LastChecked = DateTime.Now.ToString("HH:mm:ss, d MMM yyyy");
        }
    }
}
