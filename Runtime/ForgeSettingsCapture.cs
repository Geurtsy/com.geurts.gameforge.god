// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Threading;
using System.Threading.Tasks;

namespace Geurts.GameForge.God
{
    /// <summary>Optional owner-controlled input capture. It returns a proposal without changing a live binding.</summary>
    public interface IForgeSettingCapture
    {
        /// <summary>Captures one candidate on a working clone; cancellation returns no candidate and releases owned input.</summary>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task<ForgeSettingValue> CaptureAsync(CancellationToken cancellation);
    }
    /// <summary>Neutral UI entry point for staging a captured input proposal.</summary>
    public interface IForgeSettingsCapture
    {
        /// <summary>Returns whether the current provider supports capture for this identity.</summary>
        /// <param name="settingId">Stable identity of the setting to bind or edit.</param>
        /// <returns>The can capture result described above.</returns>
        bool CanCapture(string settingId);
        /// <summary>Captures and stages one candidate; no gameplay binding or current settings file changes.</summary>
        /// <param name="settingId">Stable identity of the setting to bind or edit.</param>
        /// <param name="cancellation">Cancellation requested by the operation owner.</param>
        /// <returns>An awaitable result completing after the documented operation.</returns>
        Task<string> CaptureAsync(string settingId, CancellationToken cancellation = default);
    }
}
