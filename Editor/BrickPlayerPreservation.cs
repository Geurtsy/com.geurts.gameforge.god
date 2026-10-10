// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.UnityLinker;

namespace Geurts.GameForge.God.Editor
{
    /// <summary>Preserves attributed player brick roots for God's discovery without constructing or starting another initializer.</summary>
    public sealed class BrickPlayerPreservation : IUnityLinkerProcessor
    {
        public int callbackOrder => 0;

        /// <summary>Generates build-only linker input beneath Library from the current player assembly inventory. No authored asset or consumer package changes.</summary>
        /// <param name="report">Caller-supplied BuildReport input selecting the report for this operation.</param>
        /// <param name="data">Caller-supplied UnityLinkerBuildPipelineData input selecting the data for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            string xml = BuildXml(TypeCache.GetTypesWithAttribute<BrickAttribute>(),
                CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies).Select(assembly => assembly.name));
            string path = Path.GetFullPath("Library/GeurtsGameForge/God/BrickRoots.link.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, xml.Replace("\r\n", "\n").Replace("\n", "\r\n") + "\r\n", new System.Text.UTF8Encoding(false));
            return path;
        }

        /// <summary>Pure deterministic root generation. Only concrete attributed IBrick types with public default constructors in current player assemblies apply.</summary>
        /// <param name="types">Caller-supplied IEnumerable&lt;Type&gt; input selecting the types for this operation.</param>
        /// <param name="playerAssemblies">Caller-supplied IEnumerable&lt;string&gt; input selecting the player assemblies for this operation.</param>
        /// <returns>The string result of the operation described above; absence and failures retain this owner&apos;s documented contract.</returns>
        public static string BuildXml(IEnumerable<Type> types, IEnumerable<string> playerAssemblies)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            if (playerAssemblies == null) throw new ArgumentNullException(nameof(playerAssemblies));
            var assemblies = new HashSet<string>(playerAssemblies, StringComparer.Ordinal);
            var roots = types.Where(type => type != null && !type.IsAbstract && !type.ContainsGenericParameters &&
                typeof(IBrick).IsAssignableFrom(type) && type.IsDefined(typeof(BrickAttribute), false) &&
                type.GetConstructor(Type.EmptyTypes) != null && !string.IsNullOrEmpty(type.FullName) &&
                assemblies.Contains(type.Assembly.GetName().Name)).Distinct();
            return new XElement("linker", roots.GroupBy(type => type.Assembly.GetName().Name)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new XElement("assembly", new XAttribute("fullname", group.Key),
                    group.OrderBy(type => type.FullName, StringComparer.Ordinal)
                        .Select(type => new XElement("type", new XAttribute("fullname", type.FullName.Replace('+', '/')),
                            new XAttribute("preserve", "all")))))).ToString();
        }
    }
}
