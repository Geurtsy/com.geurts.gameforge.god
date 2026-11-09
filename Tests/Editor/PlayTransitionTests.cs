// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises Play Transition behavior with isolated inputs and owned fixture cleanup.</summary>
    public sealed class PlayTransitionTests
    {
        /// <summary>Asserts repeated Play Transitions Without Domain Reload Keep One Running God using isolated fixture state.</summary>
        /// <returns>The yielded validation routine; enumerate it to perform and observe the isolated workflow.</returns>
        [UnityTest]
        public IEnumerator RepeatedPlayTransitionsWithoutDomainReloadKeepOneRunningGod()
        {
            BrickHost.Initialize();
            // Keep optional providers opaque to God: discover their actual registrations without a compile reference.
            var providers = BrickHost.Current.Registrations.Where(item => item.Brick.Id != BrickHost.GodId)
                .Select(item => (Id: item.Brick.Id, Status: item.Status, Assembly: item.Brick.GetType().Assembly)).ToArray();
            VerifyProviders(providers);
            TestContext.WriteLine("Discovered optional providers: " + string.Join(", ", providers.Select(item => item.Id)));
            bool enabled = EditorSettings.enterPlayModeOptionsEnabled;
            var options = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    yield return new EnterPlayMode(expectDomainReload: false);
                    Assert.That(BrickHost.Current, Is.Not.Null);
                    Assert.That(BrickHost.Current.Registrations.Count(item => item.Brick.Id == BrickHost.GodId), Is.EqualTo(1));
                    Assert.That(BrickHost.Current.Find(BrickHost.GodId).Status, Is.EqualTo(BRICK_STATUS.RUNNING));
                    VerifyProviders(providers);
                    yield return new ExitPlayMode();
                    yield return null;
                    Assert.That(BrickHost.Current.Find(BrickHost.GodId).Status, Is.EqualTo(BRICK_STATUS.RUNNING));
                    VerifyProviders(providers);
                }
            }
            finally { EditorSettings.enterPlayModeOptions = options; EditorSettings.enterPlayModeOptionsEnabled = enabled; }
        }

        /// <summary>Checks that current-context discovery retains each optional provider's single registration and saved state.</summary>
        /// <param name="providers">Optional provider identities and states observed before repeated Play Mode transitions.</param>
        private static void VerifyProviders((string Id, BRICK_STATUS Status, System.Reflection.Assembly Assembly)[] providers)
        {
            var assemblies = UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies();
            foreach (var provider in providers)
            {
                Assert.That(assemblies.Contains(provider.Assembly), Is.True, provider.Id + " assembly must be in Unity's current context");
                Assert.That(BrickHost.Current.Registrations.Count(item => item.Brick.Id == provider.Id), Is.EqualTo(1), provider.Id);
                Assert.That(BrickHost.Current.Find(provider.Id).Status, Is.EqualTo(provider.Status), provider.Id);
            }
        }
    }
}
