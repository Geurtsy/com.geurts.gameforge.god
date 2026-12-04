// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace Geurts.GameForge.God
{
    public enum FORGE_AUDIENCE { PLAYER, DEVELOPER }
    public enum FORGE_SEVERITY { INFO, WARNING, ERROR }
    public enum FORGE_CHECK_STATUS { PASS, WARNING, FAIL, SKIPPED }
    public enum FORGE_CHEAT_POLICY { FORBIDDEN, REQUIRED, PLAYER_CHOICE }

    public interface IForgeNetworkContext
    {
        bool IsConnected { get; }
        bool HasHostAuthority { get; }
        int PingMilliseconds { get; }
    }
    /// <summary>Game-owned cheat provenance captured for a gameplay session save; it does not implement gameplay persistence.</summary>
    [Serializable]
    public sealed class ForgeGameplaySaveFlags { public string SessionId; public bool CheatsEnabled; }
    public interface IForgeGameplaySession
    {
        bool Active { get; }
        bool CheatsEnabled { get; }
        bool TestingOverride { get; }
        /// <summary>Begins an explicit game-owned gameplay session and resets its session-scoped cheat provenance.</summary>
        /// <param name="id">Stable identity selecting the requested owner, definition or authored route; existing saved identities are retained.</param>
        /// <param name="policy">Caller-supplied FORGE_CHEAT_POLICY input selecting the policy for this operation.</param>
        /// <param name="multiplayer">Caller-supplied bool input selecting the multiplayer for this operation.</param>
        /// <param name="enableCheats">Caller-supplied bool input selecting the enable cheats for this operation.</param>
        void Begin(string id, FORGE_CHEAT_POLICY policy, bool multiplayer = false, bool enableCheats = false);
        /// <summary>Ends the current game-owned session and clears its active authority state.</summary>
        void End();
        /// <summary>Changes the session's explicit cheat preference while retaining gameplay and host authority checks.</summary>
        void EnableCheats();
        /// <summary>Checks current session and host authority immediately before a classified cheat mutation.</summary>
        void RequireCheat();
        /// <summary>Reviews whether a gameplay-session transition is allowed without committing that transition.</summary>
        /// <param name="destination">Caller-supplied string input selecting the destination for this operation.</param>
        /// <param name="noCheats">Caller-supplied bool input selecting the no cheats for this operation.</param>
        /// <param name="reason">Actionable explanation returned to the caller when the requested capability cannot proceed.</param>
        /// <returns>True when the requested condition or operation succeeds; otherwise false according to the owning operation&apos;s status.</returns>
        bool TryEnter(string destination, bool noCheats, out string reason);
        /// <summary>Commits the previously accepted gameplay entry and its session provenance through the shared game-owned contract.</summary>
        /// <param name="destination">Caller-supplied string input selecting the destination for this operation.</param>
        /// <param name="noCheats">Caller-supplied bool input selecting the no cheats for this operation.</param>
        void CommitEntry(string destination, bool noCheats);
        /// <summary>Captures gameplay cheat provenance for a save record; this contract does not write gameplay saves.</summary>
        /// <returns>The ForgeGameplaySaveFlags result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        ForgeGameplaySaveFlags CaptureSave();
        /// <summary>Restores the explicitly supplied game-owned cheat provenance through the current session policy.</summary>
        /// <param name="flags">Caller-supplied ForgeGameplaySaveFlags input selecting the flags for this operation.</param>
        /// <param name="policy">Caller-supplied FORGE_CHEAT_POLICY input selecting the policy for this operation.</param>
        /// <param name="multiplayer">Caller-supplied bool input selecting the multiplayer for this operation.</param>
        void Restore(ForgeGameplaySaveFlags flags, FORGE_CHEAT_POLICY policy, bool multiplayer = false);
    }

    /// <summary>Immutable log envelope. Context is retained as a reference without invoking Unity APIs on worker threads.</summary>
    public sealed class ForgeLogMessage
    {
        public readonly DateTime TimestampUtc;
        public readonly string Message, Details;
        public readonly FORGE_AUDIENCE Audience;
        public readonly FORGE_SEVERITY Severity;
        public readonly string[] Topics;
        public readonly UnityEngine.Object Context;
        public readonly bool Response;
        /// <summary>Creates a captured message; callers retain their own topic arrays.</summary>
        public ForgeLogMessage(string message, FORGE_SEVERITY severity, FORGE_AUDIENCE audience,
            string[] topics, string details = null, UnityEngine.Object context = null, bool response = false)
        {
            TimestampUtc = DateTime.UtcNow; Message = message ?? ""; Severity = severity; Audience = audience;
            Topics = topics == null ? Array.Empty<string>() : (string[])topics.Clone(); Details = details ?? ""; Context = context; Response = response;
        }
    }

    /// <summary>Optional capture-only service. Implementations must not emit the received message to Unity again.</summary>
    public interface IForgeLogCapture { int ContractVersion { get; }
    /// <summary>Captures a detached snapshot of this provider's current state for its owning inspection or save boundary.</summary>
    /// <param name="message">Caller-supplied ForgeLogMessage input selecting the message for this operation.</param>
    void Capture(ForgeLogMessage message); }

    /// <summary>The same logging entry point works with and without Diagnostics installed, enabled or initialized.</summary>
    public static class ForgeLog
    {
        private static readonly object _gate = new object();
        private static readonly HashSet<string> _topics = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static IReadOnlyList<string> _topicSnapshot;
        private static IForgeLogCapture _capture;
        private static string _captureFailure;
        private static readonly string[] _responseTopics = { "QuantumConsole" };
        [ThreadStatic] private static bool _forwarding;
        internal static bool Forwarding => _forwarding;
        /// <summary>Whether this thread is already delivering a captured record; adapters can skip recursive envelope construction.</summary>
        public static bool IsForwarding => _forwarding;
        public static bool CaptureAvailable => Volatile.Read(ref _capture) != null;
        /// <summary>Retains the last provider failure without logging recursively. A new attachment clears it.</summary>
        public static string CaptureFailure => Volatile.Read(ref _captureFailure);
        public static string[] Topics { get { lock (_gate) return _topics.OrderBy(x => x).ToArray(); } }

        /// <summary>Returns a read-only snapshot of registered topic names in ordinal order.</summary>
        /// <remarks>Reuse the same snapshot until a new topic is added. A previously returned snapshot stays valid.</remarks>
        public static IReadOnlyList<string> TopicSnapshot
        {
            get
            {
                var snapshot = Volatile.Read(ref _topicSnapshot);
                if (snapshot != null) return snapshot;

                lock (_gate)
                {
                    snapshot = _topicSnapshot;
                    if (snapshot == null)
                    {
                        var names = _topics.ToArray();
                        Array.Sort(names, StringComparer.Ordinal);
                        snapshot = Array.AsReadOnly(names);
                        Volatile.Write(ref _topicSnapshot, snapshot);
                    }
                    return snapshot;
                }
            }
        }

        /// <summary>Registers game-defined topics before their first use; repeated registrations share one identity.</summary>
        /// <param name="topics">Caller-supplied string[] input selecting the topics for this operation.</param>
        public static void RegisterTopics(params string[] topics)
        {
            lock (_gate) foreach (var topic in topics ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(topic) || topic.Length > 64 || topic.Any(char.IsControl))
                    throw new ArgumentException("Topics must contain 1â€“64 readable characters.");
                if (_topics.Add(topic.Trim()))
                    Volatile.Write(ref _topicSnapshot, null);
            }
        }
        /// <summary>Attaches one compatible provider and returns its exact ownership token.</summary>
        /// <param name="capture">Caller-supplied IForgeLogCapture input selecting the capture for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable Attach(IForgeLogCapture capture)
        {
            if (capture == null || capture.ContractVersion != 1) throw new ArgumentException("Incompatible logging provider.");
            lock (_gate)
            {
                if (_capture != null) throw new InvalidOperationException("A logging provider is already attached.");
                Volatile.Write(ref _captureFailure, null);
                Volatile.Write(ref _capture, capture);
            }
            return new ForgeRegistration(() => { lock (_gate) if (ReferenceEquals(_capture, capture)) Volatile.Write(ref _capture, null); });
        }
        /// <summary>Captures information through available Diagnostics. Otherwise this is a no-op.</summary>
        /// <param name="message">Caller-supplied string input selecting the message for this operation.</param>
        /// <param name="audience">Caller-supplied FORGE_AUDIENCE input selecting the audience for this operation.</param>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="topics">Caller-supplied string[] input selecting the topics for this operation.</param>
        public static void Info(string message, FORGE_AUDIENCE audience = FORGE_AUDIENCE.DEVELOPER, UnityEngine.Object context = null, params string[] topics) => Write(message, FORGE_SEVERITY.INFO, audience, context, null, topics);
        /// <summary>Captures a warning through available Diagnostics. Otherwise this is a no-op.</summary>
        /// <param name="message">Caller-supplied string input selecting the message for this operation.</param>
        /// <param name="audience">Caller-supplied FORGE_AUDIENCE input selecting the audience for this operation.</param>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="topics">Caller-supplied string[] input selecting the topics for this operation.</param>
        public static void Warning(string message, FORGE_AUDIENCE audience = FORGE_AUDIENCE.DEVELOPER, UnityEngine.Object context = null, params string[] topics) => Write(message, FORGE_SEVERITY.WARNING, audience, context, null, topics);
        /// <summary>Captures an error through available Diagnostics. Otherwise this is a no-op.</summary>
        /// <param name="message">Caller-supplied string input selecting the message for this operation.</param>
        /// <param name="audience">Caller-supplied FORGE_AUDIENCE input selecting the audience for this operation.</param>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="topics">Caller-supplied string[] input selecting the topics for this operation.</param>
        public static void Error(string message, FORGE_AUDIENCE audience = FORGE_AUDIENCE.DEVELOPER, UnityEngine.Object context = null, params string[] topics) => Write(message, FORGE_SEVERITY.ERROR, audience, context, null, topics);
        /// <summary>Preserves exception details and context only when a Diagnostics provider is available.</summary>
        /// <param name="error">Caller-supplied Exception input selecting the error for this operation.</param>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        /// <param name="topics">Caller-supplied string[] input selecting the topics for this operation.</param>
        public static void Exception(Exception error, UnityEngine.Object context = null, params string[] topics) => Write(error?.Message, FORGE_SEVERITY.ERROR, FORGE_AUDIENCE.DEVELOPER, context, error, topics);
        /// <summary>Delivers a single envelope to the current provider and suppresses recursive forwarding on this thread.</summary>
        /// <param name="message">The text to capture.</param>
        /// <param name="severity">The message severity.</param>
        /// <param name="audience">The intended audience.</param>
        /// <param name="context">Optional Unity object associated with the message.</param>
        /// <param name="exception">Optional exception whose details are included.</param>
        /// <param name="topics">Topic labels attached to the record.</param>
        private static void Write(string message, FORGE_SEVERITY severity, FORGE_AUDIENCE audience, UnityEngine.Object context, Exception exception, string[] topics)
        {
            var capture = Volatile.Read(ref _capture);
            if (_forwarding || capture == null) return;
            _forwarding = true;
            try
            {
                capture.Capture(new ForgeLogMessage(message, severity, audience, topics, exception?.ToString(), context));
            }
            catch (Exception error) { FailCapture(capture, error); }
            finally { _forwarding = false; }
        }
        /// <summary>Used by supported external adapters; captured messages are not re-emitted to Unity.</summary>
        /// <param name="message">Caller-supplied ForgeLogMessage input selecting the message for this operation.</param>
        public static void CaptureExternal(ForgeLogMessage message)
        {
            var capture = Volatile.Read(ref _capture);
            if (_forwarding || message == null || capture == null) return;
            _forwarding = true;
            try { capture.Capture(message); }
            catch (Exception error) { FailCapture(capture, error); }
            finally { _forwarding = false; }
        }
        /// <summary>Detaches a failed provider if it is still current and retains the failure for inspection.</summary>
        /// <param name="capture">The provider that attempted capture.</param>
        /// <param name="error">The error reported by that provider.</param>
        private static void FailCapture(IForgeLogCapture capture, Exception error)
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_capture, capture)) return;
                Volatile.Write(ref _captureFailure, "Diagnostics capture stopped: " + error.Message + ". Restart Diagnostics after correcting the provider.");
                Volatile.Write(ref _capture, null);
            }
        }
        /// <summary>Explicit response adapter for deferred command work. Capture audience at invocation; check cheat/authority again before any deferred mutation.</summary>
        /// <param name="message">Caller-supplied string input selecting the message for this operation.</param>
        /// <param name="invocationAudience">Caller-supplied FORGE_AUDIENCE input selecting the invocation audience for this operation.</param>
        public static void CommandResponse(string message, FORGE_AUDIENCE invocationAudience)
        {
            if (!CaptureAvailable || _forwarding) return;
            CaptureExternal(new ForgeLogMessage(message, FORGE_SEVERITY.INFO, invocationAudience, _responseTopics, "Explicit command response", response: true));
        }
    }

    /// <summary>Policy metadata consumed by the optional Diagnostics Quantum Console integration.</summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field)]
    public sealed class ForgeCommandAttribute : Attribute
    {
        public FORGE_AUDIENCE Audience { get; }
        public bool Cheat { get; set; }
        /// <summary>Classifies a real Quantum Console command; unclassified execution is denied by Diagnostics.</summary>
        public ForgeCommandAttribute(FORGE_AUDIENCE audience) { Audience = audience; }
    }

    /// <summary>A named health-check result with availability, detail and contextual evidence kept separate from execution.</summary>
    public sealed class ForgeCheckResult
    {
        public string Id, Details, NextStep;
        public FORGE_CHECK_STATUS Status;
        /// <summary>Creates an actionable result from a system-owned check.</summary>
        public ForgeCheckResult(string id, FORGE_CHECK_STATUS status, string details, string nextStep = "")
        { Id = id; Status = status; Details = details; NextStep = nextStep; }
    }
    /// <summary>A registered health-check descriptor whose explicit callback evaluates the owning service.</summary>
    public sealed class ForgeHealthCheck
    {
        public string Owner, Id, Description;
        public bool Deep, ChangesGameplay;
        public Func<ForgeCheckResult> Run;
    }
    /// <summary>A detached inspection entry exposing an owner&apos;s current state without starting its functionality.</summary>
    public sealed class ForgeInspection
    {
        public string Owner, Id, Label;
        public FORGE_AUDIENCE Audience;
        public Func<string> Read;
    }
    /// <summary>Shared discovery survives an optional Diagnostics provider restarting. Contributors own their lifetime tokens.</summary>
    public static class ForgeDiagnostics
    {
        private static readonly List<ForgeHealthCheck> _checks = new List<ForgeHealthCheck>();
        private static readonly List<ForgeInspection> _values = new List<ForgeInspection>();
        private static IReadOnlyList<ForgeHealthCheck> _checkSnapshot;
        private static IReadOnlyList<ForgeInspection> _inspectionSnapshot;
        private static object _commandPolicy;
        public static bool CommandPolicyAvailable => Volatile.Read(ref _commandPolicy) != null;
        /// <summary>Claims explicit command-policy ownership independently of logging capture. Dispose before the provider stops enforcing commands.</summary>
        /// <param name="owner">Caller-supplied object input selecting the owner for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable RegisterCommandPolicy(object owner)
        {
            if (owner == null || Interlocked.CompareExchange(ref _commandPolicy, owner, null) != null) throw new InvalidOperationException("A command policy is already registered or null.");
            return new ForgeRegistration(() => Interlocked.CompareExchange(ref _commandPolicy, null, owner));
        }
        public static IForgeNetworkContext Network { get; private set; }
        /// <summary>Gets a read-only snapshot of health-check registrations in registration order on the main thread.</summary>
        /// <remarks>The membership stays fixed for a retained snapshot. Reading it does not run any checks.</remarks>
        public static IReadOnlyList<ForgeHealthCheck> Checks => _checkSnapshot ??= Array.AsReadOnly(_checks.ToArray());

        /// <summary>Gets a read-only snapshot of inspection registrations in registration order on the main thread.</summary>
        /// <remarks>The membership stays fixed for a retained snapshot. Reading it does not invoke any inspection callbacks.</remarks>
        public static IReadOnlyList<ForgeInspection> Values => _inspectionSnapshot ??= Array.AsReadOnly(_values.ToArray());
        /// <summary>Registers a health check without running it. Call on the main thread and dispose when the owner stops.</summary>
        /// <param name="check">Caller-supplied ForgeHealthCheck input selecting the check for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable Register(ForgeHealthCheck check)
        {
            if (check == null || check.Run == null || string.IsNullOrWhiteSpace(check.Id) || _checks.Any(x => x.Owner == check.Owner && x.Id == check.Id)) throw new ArgumentException("Invalid or duplicate health check.");
            _checks.Add(check);
            _checkSnapshot = null;
            return new ForgeRegistration(() =>
            {
                _checks.Remove(check);
                _checkSnapshot = null;
            });
        }
        /// <summary>Registers a read-only value on the main thread without polling until a consumer requests it.</summary>
        /// <param name="value">The ForgeInspection value checked or used by this operation; invalid inputs follow the owner&apos;s reported failure contract.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable Register(ForgeInspection value)
        {
            if (value == null || value.Read == null || string.IsNullOrWhiteSpace(value.Id) || _values.Any(x => x.Owner == value.Owner && x.Id == value.Id)) throw new ArgumentException("Invalid or duplicate inspection value.");
            _values.Add(value);
            _inspectionSnapshot = null;
            return new ForgeRegistration(() =>
            {
                _values.Remove(value);
                _inspectionSnapshot = null;
            });
        }
        /// <summary>Connects the selected game networking integration, without installing a networking framework.</summary>
        /// <param name="network">Caller-supplied IForgeNetworkContext input selecting the network for this operation.</param>
        /// <returns>The IDisposable result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static IDisposable RegisterNetwork(IForgeNetworkContext network)
        {
            if (network == null || Network != null) throw new InvalidOperationException("A network metrics/authority provider is already registered or null.");
            Network = network; return new ForgeRegistration(() => { if (ReferenceEquals(Network, network)) Network = null; });
        }
    }
    /// <summary>A disposable registration whose lifetime controls removal of an owned shared contribution.</summary>
    public sealed class ForgeRegistration : IDisposable
    {
        private Action _release;
        /// <summary>Creates a single-use registration cleanup token.</summary>
        public ForgeRegistration(Action release) { _release = release; }
        /// <summary>Withdraws exactly this registration once.</summary>
        public void Dispose() { Interlocked.Exchange(ref _release, null)?.Invoke(); }
    }
}
