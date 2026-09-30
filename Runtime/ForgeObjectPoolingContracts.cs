// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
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
        void PoolPrepare(ForgePoolLease lease);
        /// <summary>Notifies successful activation of that generation.</summary>
        void PoolSpawned(ForgePoolLease lease);
        /// <summary>Releases per-use resources before reuse, including partially prepared state.</summary>
        void PoolReturning(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason);
        /// <summary>Releases permanent clone resources before destruction.</summary>
        void PoolDispose();
    }

    /// <summary>Optional generation-aware completion participant, without a concrete pooling or audio dependency.</summary>
    public interface IForgePoolCompletionSource
    {
        /// <summary>Observes the exact lease on the main thread; unknown or retired leases return FAILED.</summary>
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
        public bool Equals(ForgePoolLease other) => Epoch == other.Epoch && Pool == other.Pool && Slot == other.Slot && Generation == other.Generation;
        /// <summary>Compares a boxed lease.</summary>
        public override bool Equals(object value) => value is ForgePoolLease lease && Equals(lease);
        /// <summary>Hashes the complete immutable identity.</summary>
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
        FORGE_POOL_RETURN_DECISION RequestReturn(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason);
        /// <summary>Notifies forced retirement so the adapter can release its owned resources.</summary>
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
        ForgePoolResult TrySpawn(string definitionId, in ForgePoolSpawnRequest request, out ForgePoolLease lease);
        /// <summary>Reserves and prepares an inactive lease for an external adapter; it counts toward capacity.</summary>
        ForgePoolResult AcquireInactive(string definitionId, in ForgePoolSpawnRequest request, out ForgePoolLease lease, out GameObject instance);
        /// <summary>Activates an exact outstanding reservation, or rejects a cancelled/stale reservation.</summary>
        ForgePoolResult CommitActivation(ForgePoolLease lease);
        /// <summary>Retires an exact reservation without publishing it as active stock.</summary>
        ForgePoolResult AbortReservation(ForgePoolLease lease);
        /// <summary>Accepts one return. Reuse is no earlier than the next frame.</summary>
        ForgePoolResult TryReturn(ForgePoolLease lease, FORGE_POOL_RETURN_REASON reason = FORGE_POOL_RETURN_REASON.EXPLICIT);
        /// <summary>Completes a return previously deferred by its external lifetime owner.</summary>
        ForgePoolResult CompleteDeferredReturn(ForgePoolLease lease);
        /// <summary>Resolves only an active, usable generation; raw references must not outlive that lease.</summary>
        ForgePoolResult TryGetInstance(ForgePoolLease lease, out GameObject instance);
        /// <summary>Deduplicates preparation, independently cancelling this caller's wait.</summary>
        Task<ForgePoolResult> PrepareAsync(string definitionId, Scene owner, CancellationToken cancellationToken = default);
        /// <summary>Awaits the scene's explicit required preparation declarations.</summary>
        Task<ForgePoolResult> PrepareSceneAsync(Scene scene, CancellationToken cancellationToken = default);
        /// <summary>Closes scope admission and cleans up before the caller starts native unload.</summary>
        ForgePoolResult PrepareForSceneUnload(Scene scene);
        /// <summary>Reopens a still-loaded scene only after its caller confirms native unload has settled.</summary>
        ForgePoolResult ReopenSceneScope(Scene scene);
        /// <summary>Transfers a persistent active lease to a compatible loaded logical owner.</summary>
        ForgePoolResult TryTransferOwner(ForgePoolLease lease, Scene owner);
        /// <summary>Copies current read-only counts into caller-owned storage.</summary>
        ForgePoolResult CopySnapshots(List<ForgePoolSnapshot> destination);
    }

    /// <summary>Scene-owned declaration discovered once at the scene loader's readiness boundary.</summary>
    public interface IForgePoolScenePreparation
    {
        bool RequiresBlockingPreparation { get; }
        /// <summary>Fails if required pooling is unavailable; shares the producer used by normal scene activation.</summary>
        Task<ForgePoolResult> PreparePoolsAsync(CancellationToken cancellationToken);
    }
}
