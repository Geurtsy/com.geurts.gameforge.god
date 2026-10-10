// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;

namespace Geurts.GameForge.God
{
    /// <summary>Optional menu selection metadata. Filtering views never changes the shared Settings transaction or validators.</summary>
    public interface IForgeSettingsCatalogue
    {
        /// <summary>Returns the provider&apos;s current setting descriptors without applying player values.</summary>
        /// <returns>The IReadOnlyList&lt;ForgeSettingDescriptor&gt; result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        IReadOnlyList<ForgeSettingDescriptor> DescribeSettings();
    }
}
