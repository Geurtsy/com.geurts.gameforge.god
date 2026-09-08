// IMPORTANT: This script must comply with GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeDocumentation/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.TestTools;

namespace Geurts.GameForge.God.Tests
{
    public sealed class PlayTransitionTests
    {
        [UnityTest]
        public IEnumerator RepeatedPlayTransitionsWithoutDomainReloadKeepOneRunningGod()
        {
            bool enabled = EditorSettings.enterPlayModeOptionsEnabled;
            var options = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    yield return new EnterPlayMode();
                    Assert.That(BrickHost.Current, Is.Not.Null);
                    Assert.That(BrickHost.Current.Registrations.Count(item => item.Brick.Id == BrickHost.GodId), Is.EqualTo(1));
                    Assert.That(BrickHost.Current.Find(BrickHost.GodId).Status, Is.EqualTo(BRICK_STATUS.RUNNING));
                    yield return new ExitPlayMode();
                    yield return null;
                    Assert.That(BrickHost.Current.Find(BrickHost.GodId).Status, Is.EqualTo(BRICK_STATUS.RUNNING));
                }
            }
            finally { EditorSettings.enterPlayModeOptions = options; EditorSettings.enterPlayModeOptionsEnabled = enabled; }
        }
    }
}
