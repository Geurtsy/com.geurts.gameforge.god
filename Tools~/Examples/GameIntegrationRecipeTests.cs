// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.Collections.Generic;
using System.IO;
using Geurts.GameForge.God;
using NUnit.Framework;
namespace Geurts.GameForge.Examples.Tests
{
    /// <summary>Exercises optional-provider withdrawal and replacement through the production registry.</summary>
    public sealed class GodIntegrationRecipeTests
    {
        private interface IValue { }
        /// <summary>Supplies an optional capability through the same registry path as a real brick.</summary>
        private sealed class Provider : IBrick, IValue
        {
            public string Id => "com.geurts.gameforge.recipe";
            public string DisplayName => "Fixture";
            public string Version => "1.0.0";
            public string[] Dependencies => Array.Empty<string>();
            /// <summary>Publishes the fixture capability under its active brick context.</summary>
            /// <param name="context">The God-owned capability context for this fixture.</param>
            public void Start(BrickContext context) => context.Provide<IValue>(this);
            /// <summary>Ends the fixture lease without disposing borrowed consumer references directly.</summary>
            public void Stop() { }
        }
        /// <summary>Verifies the real consumer observes absence, enable, disable, replacement and final cleanup.</summary>
        [Test] public void CapabilityLifecycleReleasesBorrowedReferences()
        {
            string root = Path.Combine(Path.GetTempPath(), "ggf_recipe_" + Guid.NewGuid().ToString("N"));
            try
            {
                using var registry = new BrickRegistry(new BrickSettingsStore(root));
                var observed = new List<IValue>();
                var connection = new GameCapabilityConnection<IValue>(registry, observed.Add);
                Assert.That(observed[0], Is.Null);
                var provider = new Provider(); registry.Register(provider);
                Assert.That(observed[observed.Count - 1], Is.SameAs(provider));
                registry.SetEnabled(provider.Id, false); Assert.That(observed[observed.Count - 1], Is.Null);
                registry.SetEnabled(provider.Id, true); Assert.That(observed[observed.Count - 1], Is.SameAs(provider));
                connection.Dispose(); int count = observed.Count; connection.Dispose(); registry.Unregister(provider.Id);
                registry.Register(new Provider()); Assert.That(observed.Count, Is.EqualTo(count));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }
    }
}
