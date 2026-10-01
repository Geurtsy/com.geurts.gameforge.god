// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Generic;

namespace Geurts.GameForge.God
{
    /// <summary>Optional menu selection metadata. Filtering views never changes the shared Settings transaction or validators.</summary>
    public interface IForgeSettingsCatalogue
    {
        IReadOnlyList<ForgeSettingDescriptor> DescribeSettings();
    }
}
