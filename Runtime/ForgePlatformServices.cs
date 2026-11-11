// IMPORTANT: Follow the active Geurts technical, code, naming, authoring and folder techniques.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God
{
    /// <summary>Optional platform operation evidence. A cached change or uncertain write is never a server acknowledgement.</summary>
    public enum FORGE_PLATFORM_OPERATION { SUCCEEDED, LOCAL_CHANGE, UNAVAILABLE, INVALID_REQUEST, BUSY, NOT_FOUND, CONFLICT, QUOTA_EXCEEDED, ACCOUNT_CHANGED, CANCELLED, FAILED, UNKNOWN }

    /// <summary>Frozen outcome from an optional provider; construction never contacts a platform.</summary>
    public sealed class ForgePlatformResult
    {
        public FORGE_PLATFORM_OPERATION Status { get; }
        public string Message { get; }
        public bool MayHaveCommitted { get; }
        public bool Succeeded => Status == FORGE_PLATFORM_OPERATION.SUCCEEDED;
        /// <summary>Captures actual provider evidence, including uncertainty after native dispatch.</summary>
        /// <param name="status">Observed outcome, rather than an assumed eventual result.</param>
        /// <param name="message">Useful explanation and any required next action.</param>
        /// <param name="mayHaveCommitted">A native write was dispatched and its final effect is uncertain.</param>
        public ForgePlatformResult(FORGE_PLATFORM_OPERATION status, string message, bool mayHaveCommitted = false)
        { Status = status; Message = message ?? ""; MayHaveCommitted = mayHaveCommitted; }
    }

    /// <summary>Provider cache observation independent of whether changes have reached its servers.</summary>
    public sealed class ForgePlatformValue<T>
    {
        public ForgePlatformResult Result { get; }
        public T Value { get; }
        /// <summary>Freezes the value and the evidence returned by its provider.</summary>
        /// <param name="result">Actual read outcome.</param>
        /// <param name="value">Value meaningful only on a successful read.</param>
        public ForgePlatformValue(ForgePlatformResult result, T value)
        { Result = result ?? throw new ArgumentNullException(nameof(result)); Value = value; }
    }

    /// <summary>Optional platform achievement and typed stat cache. All methods are explicit main-thread calls.</summary>
    public interface IForgeAchievements
    {
        /// <summary>Reads an exact provider API name; does not initialize a session.</summary>
        /// <param name="apiName">Exact published achievement API name, retaining its case.</param>
        /// <returns>A cache observation, or an actionable unavailable result.</returns>
        ForgePlatformValue<bool> GetAchievement(string apiName);
        /// <summary>Sets an achievement in the provider cache; a separate CommitAsync acknowledges server storage.</summary>
        /// <param name="apiName">Exact published achievement API name.</param>
        /// <returns>LOCAL_CHANGE on acceptance, never an inferred server acknowledgement.</returns>
        ForgePlatformResult Unlock(string apiName);
        /// <summary>Reads an integer stat from the current provider cache.</summary>
        /// <param name="apiName">Exact published integer stat API name.</param>
        /// <returns>The observed integer and read outcome.</returns>
        ForgePlatformValue<int> GetInteger(string apiName);
        /// <summary>Reads a finite floating-point stat from the provider cache.</summary>
        /// <param name="apiName">Exact published floating-point stat API name.</param>
        /// <returns>The observed number and read outcome.</returns>
        ForgePlatformValue<float> GetNumber(string apiName);
        /// <summary>Sets the integer cache value, subject to the provider's published constraints.</summary>
        /// <param name="apiName">Exact published integer stat API name.</param>
        /// <param name="value">Game-owned absolute stat value.</param>
        /// <returns>LOCAL_CHANGE on cache acceptance.</returns>
        ForgePlatformResult SetInteger(string apiName, int value);
        /// <summary>Sets a finite floating-point cache value.</summary>
        /// <param name="apiName">Exact published floating-point stat API name.</param>
        /// <param name="value">Game-owned finite absolute value.</param>
        /// <returns>LOCAL_CHANGE on cache acceptance.</returns>
        ForgePlatformResult SetNumber(string apiName, float value);
        /// <summary>Explicitly submits cached stats and achievements, awaiting the owned provider callback.</summary>
        /// <param name="cancellation">Honoured before dispatch; a dispatched write is awaited and may remain uncertain.</param>
        /// <returns>Acknowledged server storage or a truthful failure/unknown result.</returns>
        Task<ForgePlatformResult> CommitAsync(CancellationToken cancellation = default);
    }

    /// <summary>Account-qualified content review. This is a local provider-cache revision, not a cross-device transaction.</summary>
    public sealed class ForgeCloudRevision
    {
        public string ProviderId { get; }
        public string UserId { get; }
        public string FileName { get; }
        public long Timestamp { get; }
        public int Length { get; }
        public string Sha256 { get; }
        /// <summary>Captures a reviewed bounded cache file without retaining mutable bytes.</summary>
        /// <param name="providerId">Provider that owns this cache.</param>
        /// <param name="userId">Exact account whose cache was read.</param>
        /// <param name="fileName">Exact provider-scoped name.</param>
        /// <param name="timestamp">Observed provider timestamp.</param>
        /// <param name="length">Observed byte length.</param>
        /// <param name="sha256">Checksum of the actual bytes read.</param>
        public ForgeCloudRevision(string providerId, string userId, string fileName, long timestamp, int length, string sha256)
        { ProviderId = providerId; UserId = userId; FileName = fileName; Timestamp = timestamp; Length = length; Sha256 = sha256; }
    }

    /// <summary>A bounded read, retaining its account-qualified content revision and defensive byte copies.</summary>
    public sealed class ForgeCloudRead
    {
        private readonly byte[] _bytes;
        public ForgePlatformResult Result { get; }
        public ForgeCloudRevision Revision { get; }
        public byte[] Bytes => _bytes == null ? null : (byte[])_bytes.Clone();
        /// <summary>Freezes a read without exposing the provider's mutable buffer.</summary>
        /// <param name="result">Actual read result.</param>
        /// <param name="bytes">Complete bounded bytes, or null on failure.</param>
        /// <param name="revision">Review usable for a later explicit replacement.</param>
        public ForgeCloudRead(ForgePlatformResult result, byte[] bytes = null, ForgeCloudRevision revision = null)
        { Result = result ?? throw new ArgumentNullException(nameof(result)); _bytes = bytes == null ? null : (byte[])bytes.Clone(); Revision = revision; }
    }

    /// <summary>Optional account-pinned byte transfers, including create-only uploads whose remote file has no prior revision.</summary>
    public interface IForgeAccountCloudStorage : IForgeCloudStorage
    {
        /// <summary>Reads only the explicitly selected account, rechecking actual ownership around asynchronous work.</summary>
        /// <param name="expectedUserId">Exact caller-selected account, never an inferred local-save owner.</param>
        /// <param name="fileId">Namespace-relative file identity.</param>
        /// <param name="cancellation">Cancels before dispatch.</param>
        /// <returns>Account-qualified read evidence or an actionable rejection.</returns>
        Task<ForgeCloudRead> ReadForAccountAsync(string expectedUserId, string fileId, CancellationToken cancellation = default);
        /// <summary>Writes only the selected account, including new files; replacement also requires its reviewed content.</summary>
        /// <param name="expectedUserId">Exact caller-selected account, checked immediately before native dispatch.</param>
        /// <param name="fileId">Namespace-relative file identity.</param>
        /// <param name="bytes">Complete bounded payload.</param>
        /// <param name="expected">Null for create-only, or the exact reviewed account-qualified replacement revision.</param>
        /// <param name="cancellation">Cancels before dispatch; dispatched writes may remain uncertain.</param>
        /// <returns>Actual provider-cache outcome, never inferred server sync.</returns>
        Task<ForgePlatformResult> WriteForAccountAsync(string expectedUserId, string fileId, byte[] bytes, ForgeCloudRevision expected = null, CancellationToken cancellation = default);
    }

    /// <summary>Optional bounded provider cache; no automatic local save, settings upload, merge or account migration.</summary>
    public interface IForgeCloudStorage
    {
        /// <summary>Reads one explicit file ID in the provider's authored namespace, without applying gameplay.</summary>
        /// <param name="fileId">Lowercase snake_case game-owned file identity.</param>
        /// <param name="cancellation">Honoured before dispatch; dispatched reads are awaited.</param>
        /// <returns>Actual bytes and content review, or a typed unavailable/failure result.</returns>
        Task<ForgeCloudRead> ReadAsync(string fileId, CancellationToken cancellation = default);
        /// <summary>Creates a new cache file, or replaces exactly the reviewed account's current cache revision.</summary>
        /// <param name="fileId">Exact namespace-relative game file identity.</param>
        /// <param name="bytes">Complete bounded game-owned payload, copied before native dispatch.</param>
        /// <param name="expected">Null means create only; replacement requires the exact last reviewed cache revision.</param>
        /// <param name="cancellation">Honoured before dispatch. Native dispatch cannot be safely undone.</param>
        /// <returns>LOCAL_CHANGE on acknowledged cache write; server synchronization remains independently unverified.</returns>
        Task<ForgePlatformResult> WriteAsync(string fileId, byte[] bytes, ForgeCloudRevision expected = null, CancellationToken cancellation = default);
    }
}
