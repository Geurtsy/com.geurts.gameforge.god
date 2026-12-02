// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Linq;
using System.Xml.Linq;
using Geurts.GameForge.God.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Compilation;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Brick Player Preservation behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class BrickPlayerPreservationTests
    {
        /// <summary>Asserts root Generation Is Deterministic And Does Not Construct Bricks using isolated fixture state.</summary>
        [Test] public void RootGenerationIsDeterministicAndDoesNotConstructBricks()
        {
            _constructed = 0;
            Type[] actual = TypeCache.GetTypesWithAttribute<BrickAttribute>().Where(type => !type.IsAbstract && !type.ContainsGenericParameters && typeof(IBrick).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) != null).ToArray();
            Type[] types = actual.Concat(actual).Concat(new[] { typeof(Unattributed), (Type)null }).ToArray();
            string[] assemblies = types.Where(type => type != null).Select(type => type.Assembly.GetName().Name).ToArray();
            var registry = BrickHost.Current;
            string xml = BrickPlayerPreservation.BuildXml(types, assemblies);
            Assert.That(xml, Is.EqualTo(BrickPlayerPreservation.BuildXml(types.Reverse(), assemblies.Reverse())));
            var document = XElement.Parse(xml);
            Assert.That(document.Descendants("type").Count(), Is.EqualTo(actual.Length));
            Assert.That(document.Descendants("type").All(type => (string)type.Attribute("preserve") == "all"), Is.True);
            Assert.That(xml, Does.Not.Contain(typeof(Unattributed).FullName.Replace('+', '/')));
            Assert.That(_constructed, Is.Zero); Assert.That(BrickHost.Current, Is.SameAs(registry));
        }

        /// <summary>Asserts unattributed Abstract Generic And Unconstructible Types Are Excluded using isolated fixture state.</summary>
        [Test] public void UnattributedAbstractGenericAndUnconstructibleTypesAreExcluded()
        {
            Type[] types = { typeof(Unattributed), typeof(Abstract), typeof(Generic<>), typeof(ArgumentsRequired), typeof(NotBrick), typeof(string) };
            var xml = XElement.Parse(BrickPlayerPreservation.BuildXml(types, types.Select(type => type.Assembly.GetName().Name)));
            Assert.That(xml.Descendants("type"), Is.Empty);
        }

        /// <summary>Asserts current Player Assembly Inventory Excludes Test And Editor Roots using isolated fixture state.</summary>
        [Test] public void CurrentPlayerAssemblyInventoryExcludesTestAndEditorRoots()
        {
            string[] names = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies).Select(assembly => assembly.name).ToArray();
            Assert.That(names, Does.Not.Contain(typeof(BrickPlayerPreservationTests).Assembly.GetName().Name));
            Assert.That(names, Does.Not.Contain(typeof(BrickPlayerPreservation).Assembly.GetName().Name));
            var xml = XElement.Parse(BrickPlayerPreservation.BuildXml(TypeCache.GetTypesWithAttribute<BrickAttribute>(), names));
            Assert.That(xml.Descendants("assembly").All(assembly => names.Contains((string)assembly.Attribute("fullname"))), Is.True);
            Assert.That(xml.ToString(), Does.Not.Contain(typeof(Unattributed).FullName.Replace('+', '/')));
            // The actual no-direct-reference player fixture includes SaveLoad; God-only installs remain valid.
            foreach (var type in TypeCache.GetTypesWithAttribute<BrickAttribute>().Where(type => type.FullName?.EndsWith("SaveLoadBrick", StringComparison.Ordinal) == true && names.Contains(type.Assembly.GetName().Name)))
                Assert.That(xml.ToString(), Does.Contain(type.FullName.Replace('+', '/')));
        }

        /// <summary>Asserts removed Assembly Cannot Remain An Automatic Discovery Root using isolated fixture state.</summary>
        [Test] public void RemovedAssemblyCannotRemainAnAutomaticDiscoveryRoot()
        {
            Assert.That(XElement.Parse(BrickPlayerPreservation.BuildXml(TypeCache.GetTypesWithAttribute<BrickAttribute>(), Array.Empty<string>())).Elements(), Is.Empty);
            Assert.Throws<ArgumentNullException>(() => BrickPlayerPreservation.BuildXml(null, Array.Empty<string>()));
            Assert.Throws<ArgumentNullException>(() => BrickPlayerPreservation.BuildXml(Array.Empty<Type>(), null));
        }

        private static int _constructed;
        /// <summary>Provides a minimal brick used by player preservation type-discovery fixtures.</summary>
        private class Base : IBrick
        {
            public string Id => "game.validation"; public string DisplayName => "Validation"; public string Version => "1.0.0";
            public string[] Dependencies => Array.Empty<string>();
            /// <summary>Implements startup without side effects for preservation fixtures.</summary>
            /// <param name="context">The unused brick context supplied by the host.</param>
            public void Start(BrickContext context) { }
            /// <summary>Implements shutdown without side effects for preservation fixtures.</summary>
            public void Stop() { }
        }
        /// <summary>Supplies a concrete brick without a preservation annotation.</summary>
        private sealed class Unattributed : Base {
            /// <summary>Records construction so the preservation tests can detect instance creation.</summary>
            public Unattributed() { _constructed++; } }
        /// <summary>Supplies an abstract brick that preservation discovery should omit.</summary>
        private abstract class Abstract : Base { }
        /// <summary>Supplies an open generic brick that is ineligible for player construction.</summary>
        /// <typeparam name="T">The deliberately unbound type parameter.</typeparam>
        private sealed class Generic<T> : Base {
            /// <summary>Provides a public constructor on the open generic fixture.</summary>
            public Generic() { } }
        /// <summary>Supplies a concrete brick that cannot be constructed by a default constructor.</summary>
        private sealed class ArgumentsRequired : Base {
            /// <summary>Requires an argument so preservation discovery can test constructor eligibility.</summary>
            /// <param name="value">The intentionally unused required argument.</param>
            public ArgumentsRequired(int value) { } }
        /// <summary>Supplies a constructible fixture without the brick interface.</summary>
        private sealed class NotBrick {
            /// <summary>Makes the non-brick fixture constructible so interface eligibility can be checked separately.</summary>
            public NotBrick() { } }
    }
}
