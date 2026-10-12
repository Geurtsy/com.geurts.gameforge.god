// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.Reflection;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Adds the shared row gap through Odin's supported layout attributes on Forge-owned fields only.</summary>
    internal sealed class ForgeAuthoringSpacing : OdinAttributeProcessor
    {
        /// <summary>Selects first-party Forge fields and properties; Unity, vendor and game-owned members retain their layouts.</summary>
        /// <param name="parentProperty">The parent property supplied by Odin.</param>
        /// <param name="member">The declaring member whose presentation is being built.</param>
        /// <returns>Whether this member belongs to a Forge authoring type.</returns>
        public override bool CanProcessChildMemberAttributes(InspectorProperty parentProperty, MemberInfo member)
        {
            string owner = member?.DeclaringType?.Namespace;
            string assembly = member?.DeclaringType?.Assembly.GetName().Name;
            return (member is FieldInfo || member is PropertyInfo) && owner != null && assembly != null &&
                assembly.StartsWith("Geurts.GameForge.", StringComparison.Ordinal) &&
                (owner == "Geurts.GameForge" || owner.StartsWith("Geurts.GameForge.", StringComparison.Ordinal));
        }

        /// <summary>Preserves existing spacing above a property and reserves at least the canonical gap below it.</summary>
        /// <param name="parentProperty">The parent property supplied by Odin.</param>
        /// <param name="member">The Forge-owned field or property.</param>
        /// <param name="attributes">Odin's presentation attributes; serialized values are never changed.</param>
        public override void ProcessChildMemberAttributes(InspectorProperty parentProperty, MemberInfo member, List<Attribute> attributes)
        {
            if (!CanProcessChildMemberAttributes(parentProperty, member)) return;
            for (int index = 0; index < attributes.Count; index++)
            {
                if (!(attributes[index] is PropertySpaceAttribute spacing)) continue;
                if (spacing.SpaceAfter < ForgeEditorTheme.RowGap)
                    attributes[index] = new PropertySpaceAttribute(spacing.SpaceBefore, ForgeEditorTheme.RowGap);
                return;
            }
            attributes.Add(new PropertySpaceAttribute(0, ForgeEditorTheme.RowGap));
        }
    }
}
