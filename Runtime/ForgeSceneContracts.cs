// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God
{
    /// <summary>Optional startup owner published through BrickContext. God never references its implementing package.</summary>
    public interface IForgeSceneStartup
    {
        /// <summary>Claims this startup synchronously before starting asynchronous scene work. False retains God's legacy loader.</summary>
        /// <param name="bootstrap">The loaded bootstrap instance that will remain available during startup.</param>
        /// <returns>True when the provider owns startup, including reporting and recovering its failures.</returns>
        bool TryHandleStartup(ForgeBootstrap bootstrap);
    }

    /// <summary>Local presentation/background work is never implicitly promoted to shared network intent.</summary>
    public enum FORGE_SCENE_INTENT { LOCAL, SHARED }

    /// <summary>Gameplay scene mutation; bootstrap remains outside the outgoing scene set.</summary>
    public enum FORGE_SCENE_OPERATION { REPLACE, ADD, REMOVE }

    /// <summary>Immutable scene intent. It carries no networking permission and no local presentation settings.</summary>
    public sealed class ForgeSceneRequest
    {
        public FORGE_SCENE_OPERATION Operation { get; }
        public FORGE_SCENE_INTENT Intent { get; }
        public IReadOnlyList<string> ScenePaths { get; }
        public string MainScenePath { get; }
        public bool SetActiveScene { get; }

        /// <summary>Copies a nonempty, unique scene list. Loads designate one listed main scene; removals may omit it.</summary>
        /// <param name="operation">Whether to replace gameplay scenes, add scenes, or remove scenes.</param>
        /// <param name="intent">Explicit local or authority-coordinated intent.</param>
        /// <param name="scenePaths">Exact Assets/ or Packages/ scene paths, excluding bootstrap.</param>
        /// <param name="mainScenePath">One listed main scene for loads; optional for removals.</param>
        /// <param name="setActiveScene">Explicit active-scene intent; defaults to true for replacement and false for background additions/removals.</param>
        public ForgeSceneRequest(FORGE_SCENE_OPERATION operation, FORGE_SCENE_INTENT intent,
            IEnumerable<string> scenePaths, string mainScenePath = null, bool? setActiveScene = null)
        {
            if (!Enum.IsDefined(typeof(FORGE_SCENE_OPERATION), operation)) throw new ArgumentOutOfRangeException(nameof(operation));
            if (!Enum.IsDefined(typeof(FORGE_SCENE_INTENT), intent)) throw new ArgumentOutOfRangeException(nameof(intent));
            Operation = operation;
            Intent = intent;
            SetActiveScene = setActiveScene ?? operation == FORGE_SCENE_OPERATION.REPLACE;
            if (operation == FORGE_SCENE_OPERATION.REMOVE && SetActiveScene)
                throw new ArgumentException("A removed scene cannot become active.", nameof(setActiveScene));
            ScenePaths = CopyPaths(scenePaths, false);
            MainScenePath = mainScenePath ?? string.Empty;
            if ((operation != FORGE_SCENE_OPERATION.REMOVE || MainScenePath.Length != 0) && !Contains(ScenePaths, MainScenePath))
                throw new ArgumentException("The main scene must occur in the requested scene list.", nameof(mainScenePath));
        }

        /// <summary>Copies exact Unity scene paths, rejecting duplicates and unsupported path forms.</summary>
        /// <param name="paths">The caller's scene paths in their intended order.</param>
        /// <param name="allowEmpty">Whether the request can contain no scene paths.</param>
        /// <returns>A read-only copy independent of the caller's collection.</returns>
        internal static ReadOnlyCollection<string> CopyPaths(IEnumerable<string> paths, bool allowEmpty)
        {
            if (paths == null) throw new ArgumentNullException(nameof(paths));
            var copy = new List<string>();
            var unique = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in paths)
            {
                if (string.IsNullOrWhiteSpace(path) || (!path.StartsWith("Assets/", StringComparison.Ordinal) && !path.StartsWith("Packages/", StringComparison.Ordinal)) ||
                    !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || path.IndexOf('\\') >= 0 ||
                    path.IndexOf("//", StringComparison.Ordinal) >= 0 || path.IndexOf("/../", StringComparison.Ordinal) >= 0 ||
                    path.IndexOf("/./", StringComparison.Ordinal) >= 0)
                    throw new ArgumentException("Use exact Assets/.../*.unity or Packages/.../*.unity scene paths.", nameof(paths));
                if (!unique.Add(path)) throw new ArgumentException("Scene paths must be unique.", nameof(paths));
                copy.Add(path);
            }
            if (!allowEmpty && copy.Count == 0) throw new ArgumentException("At least one scene is required.", nameof(paths));
            return copy.AsReadOnly();
        }

        /// <summary>Searches the owned scene list with an ordinal comparison.</summary>
        /// <param name="paths">The scene list to search.</param>
        /// <param name="value">The exact path to match.</param>
        /// <returns>True if the path occurs in the list.</returns>
        internal static bool Contains(IReadOnlyList<string> paths, string value)
        {
            for (int i = 0; i < paths.Count; i++) if (string.Equals(paths[i], value, StringComparison.Ordinal)) return true;
            return false;
        }
    }

    /// <summary>An authority-issued correlated change. Constructing a ticket locally is not proof of authority.</summary>
    public sealed class ForgeSceneTicket
    {
        public string OperationId { get; }
        public string SessionId { get; }
        public long Revision { get; }
        public ForgeSceneRequest Request { get; }

        /// <summary>Identifies one shared operation within a session's monotonic scene revision sequence.</summary>
        /// <param name="operationId">Authority-issued unique operation correlation identifier.</param>
        /// <param name="sessionId">Current authoritative session identifier.</param>
        /// <param name="revision">Positive scene revision; adapters reject stale or conflicting revisions.</param>
        /// <param name="request">Immutable shared scene intent accepted by authority.</param>
        public ForgeSceneTicket(string operationId, string sessionId, long revision, ForgeSceneRequest request)
        {
            if (string.IsNullOrWhiteSpace(operationId)) throw new ArgumentException("An operation identifier is required.", nameof(operationId));
            if (string.IsNullOrWhiteSpace(sessionId)) throw new ArgumentException("A session identifier is required.", nameof(sessionId));
            if (revision < 1) throw new ArgumentOutOfRangeException(nameof(revision));
            Request = request ?? throw new ArgumentNullException(nameof(request));
            if (request.Intent != FORGE_SCENE_INTENT.SHARED) throw new ArgumentException("Tickets describe shared scene changes only.", nameof(request));
            OperationId = operationId;
            SessionId = sessionId;
            Revision = revision;
        }
    }

    /// <summary>Authoritative committed state plus any pending operation, used when joining an existing session.</summary>
    public sealed class ForgeSceneSessionSnapshot
    {
        public string SessionId { get; }
        public long Revision { get; }
        public IReadOnlyList<string> ScenePaths { get; }
        public string MainScenePath { get; }
        public ForgeSceneTicket PendingOperation { get; }

        /// <summary>Copies committed gameplay scenes; a pending change must belong to this session and follow its revision.</summary>
        /// <param name="sessionId">Authoritative session identity.</param>
        /// <param name="revision">Last committed revision, or zero before the first change.</param>
        /// <param name="scenePaths">Committed gameplay scene paths, excluding bootstrap and private local scenes.</param>
        /// <param name="mainScenePath">Committed main scene, or empty when no gameplay scenes are committed.</param>
        /// <param name="pendingOperation">In-flight operation whose readiness barrier a joining player must join.</param>
        public ForgeSceneSessionSnapshot(string sessionId, long revision, IEnumerable<string> scenePaths,
            string mainScenePath, ForgeSceneTicket pendingOperation = null)
        {
            if (string.IsNullOrWhiteSpace(sessionId)) throw new ArgumentException("A session identifier is required.", nameof(sessionId));
            if (revision < 0) throw new ArgumentOutOfRangeException(nameof(revision));
            ScenePaths = ForgeSceneRequest.CopyPaths(scenePaths, true);
            MainScenePath = mainScenePath ?? string.Empty;
            if (ScenePaths.Count == 0 ? MainScenePath.Length != 0 : !ForgeSceneRequest.Contains(ScenePaths, MainScenePath))
                throw new ArgumentException("The committed main scene must occur in the committed scene list.", nameof(mainScenePath));
            if (pendingOperation != null && (pendingOperation.SessionId != sessionId || pendingOperation.Revision <= revision))
                throw new ArgumentException("A pending operation must follow the committed revision in the same session.", nameof(pendingOperation));
            SessionId = sessionId;
            Revision = revision;
            PendingOperation = pendingOperation;
        }
    }

    /// <summary>
    /// Optional selected-network adapter, published through BrickContext. All callbacks and task completions
    /// return on Unity's main thread. The adapter owns authentication, authority, ticket validation,
    /// transport, player membership, late/duplicate-message rejection, disconnect policy and barrier timeouts.
    /// Scene providers retain per-player transitions, input, loading UI and local readiness work.
    /// No implementation or networking framework is supplied by God.
    /// </summary>
    public interface IForgeSceneNetworkCoordinator
    {
        bool IsConnected { get; }
        bool HasSceneAuthority { get; }

        /// <summary>Delivers accepted authority tickets to participants, including the initiating player; duplicates may occur.</summary>
        event Action<ForgeSceneTicket> ChangeAuthorized;

        /// <summary>Requests authority approval for a shared change; rejects unauthorized, disconnected, or conflicting requests.</summary>
        /// <param name="request">Shared scene intent. Local operations bypass the adapter.</param>
        /// <param name="cancellationToken">Cancels this wait; does not assert cancellation of distributed or Unity work.</param>
        /// <returns>The exact authority-issued ticket, also delivered through ChangeAuthorized.</returns>
        Task<ForgeSceneTicket> RequestChangeAsync(ForgeSceneRequest request, CancellationToken cancellationToken);

        /// <summary>Reports this player's completed scene activation/setup or a terminal failure for the exact ticket.</summary>
        /// <param name="ticket">Accepted ticket whose session/revision/correlation the adapter must revalidate.</param>
        /// <param name="success">True only after local setup succeeds; false reports a failure.</param>
        /// <param name="reason">Non-sensitive failure description, or empty for success.</param>
        /// <param name="cancellationToken">Cancels reporting without pretending other work was cancelled.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task ReportReadyAsync(ForgeSceneTicket ticket, bool success, string reason, CancellationToken cancellationToken);

        /// <summary>Waits for authority's readiness barrier before local reveal. Player failures/disconnects cannot silently count as ready.</summary>
        /// <param name="ticket">Exact shared operation to await.</param>
        /// <param name="cancellationToken">Cancels the local wait; adapter owns distributed timeout/failure policy.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task WaitForPlayersReadyAsync(ForgeSceneTicket ticket, CancellationToken cancellationToken);

        /// <summary>Gets a coherent authority snapshot and registers the joining player with any current readiness barrier.</summary>
        /// <param name="cancellationToken">Cancels the snapshot request.</param>
        /// <returns>Committed scenes plus the latest pending operation; adapters reconcile races with ChangeAuthorized.</returns>
        Task<ForgeSceneSessionSnapshot> GetSessionSnapshotAsync(CancellationToken cancellationToken);

        /// <summary>Confirms a joining player's local setup before admission; rejects a stale session/snapshot instead of admitting incompatible state.</summary>
        /// <param name="snapshot">Authority snapshot actually prepared, including its pending ticket when present.</param>
        /// <param name="success">True after committed state or its pending change completed local setup and the applicable barrier.</param>
        /// <param name="reason">Non-sensitive failure explanation, or empty on success.</param>
        /// <param name="cancellationToken">Cancels admission/reporting; the adapter owns player membership cleanup.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task ReportSnapshotReadyAsync(ForgeSceneSessionSnapshot snapshot, bool success, string reason, CancellationToken cancellationToken);
    }
}
