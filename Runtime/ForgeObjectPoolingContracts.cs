// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Geurts.GameForge.God
{
    /// <summary>Observed completion for an optional pool participant; failure, pause and unstarted content are never completion.</summary>
    public enum FORGE_POOL_COMPLETION_STATE { WAITING_TO_START, RUNNING, PAUSED, COMPLETED, FAILED }

    /// <summary>Neutral clone lifecycle for optional bricks. Each use is identified by its complete captured lease.</summary>
    public interface IForgePoolLifecycle
    {
        /// <summary>Initialises once while the clone is inactive, without depending on Awake.</summary>
        void PoolInitialize();
        /// <summary>Prepares an inactive clone for the captured generation.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        void PoolPrepare(ForgePoolLease lease);
        /// <summary>Notifies successful activation of that generation.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        void PoolSpawned(ForgePoolLease lease);
        /// <summary>Releases per-use resources before reuse, including partially prepared state.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        void PoolReturning(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason);
        /// <summary>Releases permanent clone resources before destruction.</summary>
        void PoolDispose();
    }

    /// <summary>Optional generation-aware completion participant, without a concrete pooling or audio dependency.</summary>
    public interface IForgePoolCompletionSource
    {
        /// <summary>Observes the exact lease on the main thread; unknown or retired leases return FAILED.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>The FORGE_POOL_COMPLETION_STATE result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        FORGE_POOL_COMPLETION_STATE GetCompletion(ForgePoolLease lease);
    }

    /// <summary>Expected local pooling outcomes. OK alone indicates success.</summary>
    public enum FORGE_POOL_RESULT
    {
        OK, SERVICE_UNAVAILABLE, INVALID_DEFINITION, DEFINITION_NOT_REGISTERED,
        INVALID_OWNER_SCENE, SCENE_UNLOADING, INVALID_PARENT, CAPACITY_REACHED,
        CREATION_FAILED, PREPARATION_FAILED, INITIALISATION_FAILED, RETURNED_DURING_SPAWN,
        INVALID_LEASE, STALE_LEASE, ALREADY_RETURNING, INSTANCE_DESTROYED,
        UNSUPPORTED_CONFIGURATION, WRONG_THREAD, CANCELLED, RETURN_DEFERRED, RETURN_DENIED
    }

    /// <summary>First accepted return cause; later requests never replace it.</summary>
    public enum FORGE_POOL_RETURN_REASON { EXPLICIT, LIFETIME, COMPLETION, COMPLETION_FAILED, COLLISION_2D, COLLISION_3D, TRIGGER_2D, TRIGGER_3D, SCENE_UNLOAD, SERVICE_STOP, ADAPTER_ABORT }

    /// <summary>External lifetime owner decision, without any networking implementation.</summary>
    public enum FORGE_POOL_RETURN_DECISION { ALLOW, DEFER, DENY }

    /// <summary>A copied local use identity. Capture this value for delayed work; never substitute a later generation.</summary>
    public readonly struct ForgePoolLease : IEquatable<ForgePoolLease>
    {
        public readonly Guid Epoch;
        public readonly long Pool;
        public readonly int Slot;
        public readonly ulong Generation;
        /// <summary>Creates an immutable identity; construction does not grant ownership.</summary>
        public ForgePoolLease(Guid epoch, long pool, int slot, ulong generation) { Epoch = epoch; Pool = pool; Slot = slot; Generation = generation; }
        /// <summary>Compares every lifetime identity field.</summary>
        /// <param name="other">Caller-supplied ForgePoolLease input selecting the other for this operation.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public bool Equals(ForgePoolLease other) => Epoch == other.Epoch && Pool == other.Pool && Slot == other.Slot && Generation == other.Generation;
        /// <summary>Compares a boxed lease.</summary>
        /// <param name="value">The object value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        public override bool Equals(object value) => value is ForgePoolLease lease && Equals(lease);
        /// <summary>Hashes the complete immutable identity.</summary>
        /// <returns>The int result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public override int GetHashCode() => HashCode.Combine(Epoch, Pool, Slot, Generation);
    }

    /// <summary>Expected outcome and optional actual preparation count. Routine failure does not throw.</summary>
    public readonly struct ForgePoolResult
    {
        public readonly FORGE_POOL_RESULT Code;
        public readonly string Message;
        public readonly int Created;
        public bool Success => Code == FORGE_POOL_RESULT.OK;
        /// <summary>Creates an operation result without formatting in the warm path.</summary>
        public ForgePoolResult(FORGE_POOL_RESULT code, string message = "", int created = 0) { Code = code; Message = message; Created = created; }
    }

    /// <summary>World pose with local scale override; owner is explicit and parent must be compatible with it.</summary>
    public struct ForgePoolSpawnRequest
    {
        public Scene Owner;
        public Vector3 Position;
        public Quaternion Rotation;
        public Transform Parent;
        public bool OverrideScale;
        public Vector3 Scale;
        public GameObject IgnoreOwner;
        public Action<GameObject, ForgePoolLease> Initialize;
        public IForgePoolLifetimeController LifetimeController;
        public CancellationToken ReservationCancellation;
        /// <summary>Creates a request with an identity rotation and explicit logical owner.</summary>
        public ForgePoolSpawnRequest(Scene owner, Vector3 position, Quaternion rotation)
        { Owner = owner; Position = position; Rotation = rotation; Parent = null; OverrideScale = false; Scale = Vector3.one; IgnoreOwner = null; Initialize = null; LifetimeController = null; ReservationCancellation = default; }
    }

    /// <summary>A local adapter owns its external despawn work. Forced scope/stop teardown cannot wait indefinitely.</summary>
    public interface IForgePoolLifetimeController
    {
        /// <summary>May defer a return; complete it later with the exact lease and CompleteDeferredReturn.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>The FORGE_POOL_RETURN_DECISION result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        FORGE_POOL_RETURN_DECISION RequestReturn(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason);
        /// <summary>Notifies forced retirement so the adapter can release its owned resources.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        void Cancel(ForgePoolLease lease);
    }

    /// <summary>Read-only counters. Pending stock is owned but unavailable for reuse.</summary>
    public struct ForgePoolSnapshot
    {
        public string DefinitionId, Name, LastFailure;
        public long Pool;
        public SceneHandle SceneHandle;
        public int Active, Inactive, Pending, Total, Initial, Minimum, Maximum, PeakActive, Creations, Reuses, ShrinkDestructions, UnexpectedDestructions, CapacityFailures, ExternallyDisabled;
        public bool Preparing;
        public FORGE_POOL_RETURN_REASON LastReturnReason;
    }

    /// <summary>God-owned optional contract. The provider owns all pooling state and Unity objects.</summary>
    public interface IForgeObjectPooling
    {
        /// <summary>Prepares and activates one lease, subject to the total ownership cap.</summary>
        /// <param name="definitionId">Caller-supplied string input selecting the definition id for this operation.</param>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult TrySpawn(string definitionId, in ForgePoolSpawnRequest request, out ForgePoolLease lease);
        /// <summary>Reserves and prepares an inactive lease for an external adapter; it counts toward capacity.</summary>
        /// <param name="definitionId">Caller-supplied string input selecting the definition id for this operation.</param>
        /// <param name="request">Explicit selected inputs and arguments for this operation; no implicit project-wide scope is added.</param>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="instance">Caller-supplied GameObject input selecting the instance for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult AcquireInactive(string definitionId, in ForgePoolSpawnRequest request, out ForgePoolLease lease, out GameObject instance);
        /// <summary>Activates an exact outstanding reservation, or rejects a cancelled/stale reservation.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult CommitActivation(ForgePoolLease lease);
        /// <summary>Retires an exact reservation without publishing it as active stock.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult AbortReservation(ForgePoolLease lease);
        /// <summary>Accepts one return. Reuse is no earlier than the next frame.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult TryReturn(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason = FORGE_POOL_RETURN_REASON.EXPLICIT);
        /// <summary>Completes a return previously deferred by its external lifetime owner.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult CompleteDeferredReturn(ForgePoolLease lease);
        /// <summary>Resolves only an active, usable generation; raw references must not outlive that lease.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="instance">Caller-supplied GameObject input selecting the instance for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult TryGetInstance(ForgePoolLease lease, out GameObject instance);
        /// <summary>Deduplicates preparation, independently cancelling this caller's wait.</summary>
        /// <param name="definitionId">Caller-supplied string input selecting the definition id for this operation.</param>
        /// <param name="owner">Caller-supplied Scene input selecting the owner for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task<ForgePoolResult> PrepareAsync(string definitionId, Scene owner, CancellationToken cancellationToken = default);
        /// <summary>Awaits the scene's explicit required preparation declarations.</summary>
        /// <param name="scene">Caller-supplied Scene input selecting the scene for this operation.</param>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task<ForgePoolResult> PrepareSceneAsync(Scene scene, CancellationToken cancellationToken = default);
        /// <summary>Closes scope admission and cleans up before the caller starts native unload.</summary>
        /// <param name="scene">Caller-supplied Scene input selecting the scene for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult PrepareForSceneUnload(Scene scene);
        /// <summary>Reopens a still-loaded scene only after its caller confirms native unload has settled.</summary>
        /// <param name="scene">Caller-supplied Scene input selecting the scene for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult ReopenSceneScope(Scene scene);
        /// <summary>Transfers a persistent active lease to a compatible loaded logical owner.</summary>
        /// <param name="lease">Caller-supplied ForgePoolLease input selecting the lease for this operation.</param>
        /// <param name="owner">Caller-supplied Scene input selecting the owner for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult TryTransferOwner(ForgePoolLease lease, Scene owner);
        /// <summary>Copies current read-only counts into caller-owned storage.</summary>
        /// <param name="destination">Caller-supplied List&lt;ForgePoolSnapshot&gt; input selecting the destination for this operation.</param>
        /// <returns>The ForgePoolResult result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgePoolResult CopySnapshots(List<ForgePoolSnapshot> destination);
    }

    /// <summary>Scene-owned declaration discovered once at the scene loader's readiness boundary.</summary>
    public interface IForgePoolScenePreparation
    {
        bool RequiresBlockingPreparation { get; }
        /// <summary>Fails if required pooling is unavailable; shares the producer used by normal scene activation.</summary>
        /// <param name="cancellationToken">Caller-owned cancellation token; already completed changes retain their documented ownership.</param>
        /// <returns>The task completing with the operation&apos;s documented result; cancellation and failures propagate through its supported async contract.</returns>
        Task<ForgePoolResult> PreparePoolsAsync(CancellationToken cancellationToken);
    }
}
