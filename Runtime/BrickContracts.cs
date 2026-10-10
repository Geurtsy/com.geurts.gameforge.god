// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;

namespace Geurts.GameForge.God
{
    /// <summary>Marks a parameterless brick implementation for discovery in the Editor and player.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class BrickAttribute : Attribute { }

    /// <summary>A brick owns its resources only between Start and Stop. Optional integrations use the context.</summary>
    public interface IBrick
    {
        string Id { get; }
        string DisplayName { get; }
        string Version { get; }
        string[] Dependencies { get; }
        /// <summary>Starts functionality and acquires owned resources.</summary>
        /// <param name="context">Owning lifecycle or contextual evidence supplied by the caller; unrelated ownership is preserved.</param>
        void Start(BrickContext context);
        /// <summary>Stops functionality and releases all acquired resources. Must tolerate a partial Start.</summary>
        void Stop();
    }

    public enum BRICK_STATUS { DISABLED, WAITING_FOR_DEPENDENCY, RUNNING, FAILED }

    /// <summary>Runtime registration and lifecycle status, independent of installation status.</summary>
    public sealed class BrickRegistration
    {
        public IBrick Brick { get; internal set; }
        public BRICK_STATUS Status { get; internal set; }
        public string Message { get; internal set; }
        /// <summary>Retained cleanup failure, independent of optional logging and enable/disable state.</summary>
        public string ShutdownFailure { get; internal set; }
        internal BrickContext Context;
    }

    /// <summary>Capabilities are explicitly owned and removed when their owning brick stops.</summary>
    public interface IBrickSettingsEditor
    {
        object Settings { get; }
        /// <summary>Persists the current settings object.</summary>
        void Save();
    }

    /// <summary>Optional owning configuration admission contract, available even while the module is disabled.</summary>
    public interface IBrickSettingsValidation
    {
        /// <summary>Rejects unsupported saved payloads without starting services, repairing fields or writing files.</summary>
        /// <param name="json">The complete supported object payload from this owner's settings envelope.</param>
        void ValidateSettingsJson(string json);
    }

    /// <summary>Optional shared logging contract. God remains fully functional when no Diagnostics provider is installed.</summary>
    public interface IGameForgeLogSink
    {
        /// <summary>Writes the explicitly selected owned value through this implementation&apos;s validation and storage boundary.</summary>
        /// <param name="message">Caller-supplied string input selecting the message for this operation.</param>
        /// <param name="severity">Caller-supplied GameForgeLogSeverity input selecting the severity for this operation.</param>
        void Write(string message, GameForgeLogSeverity severity);
    }

    public enum GameForgeLogSeverity { Info, Warning, Error }
}
