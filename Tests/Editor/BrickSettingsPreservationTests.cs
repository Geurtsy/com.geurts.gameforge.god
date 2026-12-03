// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System;
using System.IO;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Geurts.GameForge.God.Tests
{
    /// <summary>Exercises damaged, newer and partially recognized configuration through the real store while preserving isolated file bytes.</summary>
    public sealed class BrickSettingsPreservationTests
    {
        private string _root, _path;
        private BrickSettingsStore _store;
        private const string Id = "com.geurts.gameforge.settingsfixture";
        /// <summary>Exercises known primitive, nested object, list and owner admission behavior.</summary>
        [Serializable] private sealed class Value : IValidatedBrickSettings
        {
            public int count = 2;
            public bool flag = false;
            public Child child = new Child();
            public List<Child> children = new List<Child>();
            /// <summary>Rejects negative counts through the same owner hook used for installed bricks.</summary>
            /// <returns>The admission error, or null when the count is supported.</returns>
            public string ValidateSettings() => count < 0 ? "count cannot be negative." : null;
        }
        /// <summary>Represents a nested element with one field known to the installed schema.</summary>
        [Serializable] private sealed class Child { public int known = 1; }

        /// <summary>Creates an independent settings directory without changing the project store.</summary>
        [SetUp] public void Setup() { _root = Path.Combine(Path.GetTempPath(), "ForgeSettingsPreservation_" + Guid.NewGuid().ToString("N")); _store = new BrickSettingsStore(_root); _path = Path.Combine(_root, Id + ".json"); }
        /// <summary>Removes only this test's temporary ownership directory.</summary>
        [TearDown] public void Cleanup() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
        /// <summary>Seeds the fixture with an owned envelope and optional additional envelope members.</summary>
        /// <param name="payload">The saved payload to exercise through the store.</param>
        /// <param name="extra">Additional raw envelope text, including its leading comma.</param>
        private void Saved(string payload, string extra = "") { Directory.CreateDirectory(_root); string document = JsonUtility.ToJson(new BrickSettingsRecord { id = Id, json = payload }); File.WriteAllText(_path, document.Insert(document.Length - 1, extra)); }

        /// <summary>Rejects structurally damaged or unsupported saved payloads at every mutation boundary and retains unrelated valid module use.</summary>
        /// <param name="payload">The intentionally incompatible payload written only into the test's owned file.</param>
        [TestCase("not JSON")]
        [TestCase("{\"count\":")]
        [TestCase("{\"count\":1,}")]
        [TestCase("{\"count\":1,\"count\":2}")]
        [TestCase("{\"co\\u0075nt\":1,\"count\":2}")]
        [TestCase("{\"count\":\"bad\"}")]
        [TestCase("{\"count\":1.5}")]
        [TestCase("{\"count\":2147483648}")]
        [TestCase("{\"count\":-1}")]
        [TestCase("{\"flag\":\"false\"}")]
        [TestCase("{\"child\":[]}")]
        [TestCase("{\"children\":{}}")]
        [TestCase("{\"formatVersion\":2}")]
        [TestCase("{\"formatVersion\":\"1\"}")]
        public void InvalidSavedPayloadBlocksLoadAndSaveWithOriginalBytes(string payload)
        {
            Saved(payload); byte[] before = File.ReadAllBytes(_path);
            var error = Assert.Throws<InvalidDataException>(() => _store.Load<Value>(Id)); Assert.That(error.Message, Does.Contain(_path));
            Assert.Throws<InvalidDataException>(() => _store.Save(Id, new Value()));
            Assert.Throws<InvalidDataException>(() => _store.SaveJson(Id, "{}"));
            Assert.Throws<InvalidDataException>(() => _store.SetEnabled(Id, false));
            Assert.That(File.ReadAllBytes(_path), Is.EqualTo(before));
            const string other = "com.geurts.gameforge.otherfixture"; _store.Save(other, new Value { count = 8 }); Assert.That(_store.Load<Value>(other).count, Is.EqualTo(8));
        }

        /// <summary>Rejects incompatible envelope versions, member types and ambiguous duplicate identities before writes.</summary>
        /// <param name="document">The intentionally invalid envelope, with the test package identity substituted for OWNER.</param>
        [TestCase("{\"id\":\"OWNER\",\"enabled\":true,\"json\":\"{}\",\"formatVersion\":2}")]
        [TestCase("{\"id\":\"OWNER\",\"enabled\":\"false\",\"json\":\"{}\"}")]
        [TestCase("{\"id\":\"OWNER\",\"json\":\"{}\"}")]
        [TestCase("{\"id\":\"wrong\",\"enabled\":true,\"json\":\"{}\"}")]
        [TestCase("{\"id\":\"OWNER\",\"id\":\"OWNER\",\"enabled\":true,\"json\":\"{}\"}")]
        [TestCase("{\"id\":\"OWNER\",\"enabled\":true,\"json\":{}}")]
        public void InvalidEnvelopeCannotBeReplacedWithDefaults(string document)
        {
            Directory.CreateDirectory(_root); File.WriteAllText(_path, document.Replace("OWNER", Id)); byte[] before = File.ReadAllBytes(_path);
            Assert.Throws<InvalidDataException>(() => _store.Read(Id)); Assert.Throws<InvalidDataException>(() => _store.Save(Id, new Value())); Assert.That(File.ReadAllBytes(_path), Is.EqualTo(before));
        }

        /// <summary>Retains unrecognized envelope and nested payload data through a supported typed write and an enabled-state change.</summary>
        [Test] public void UnknownSupportedDataSurvivesSaveAndToggle()
        {
            Saved("{\"count\":2,\"child\":{\"known\":1,\"future\":{\"token\":\"retained\"}},\"futureRoot\":[1,2]}", ",\"futureEnvelope\":{\"opaque\":true}");
            var value = _store.Load<Value>(Id); value.count = 9; _store.Save(Id, value); _store.SetEnabled(Id, false);
            var saved = _store.Read(Id); Assert.That(saved.enabled, Is.False); Assert.That(saved.json, Does.Contain("\"futureRoot\":[1,2]")); Assert.That(saved.json, Does.Contain("\"future\":{\"token\":\"retained\"}")); Assert.That(File.ReadAllText(_path), Does.Contain("\"futureEnvelope\":{\"opaque\":true}")); Assert.That(_store.Load<Value>(Id).count, Is.EqualTo(9));
        }

        /// <summary>Retains both plain and escaped payload tokens through the saved settings envelope.</summary>
        [Test] public void SettingsReadPreservesEscapedPayloadAndPlainText()
        {
            const string payload = "{\"plain\":\"reef\",\"escaped\":\"pre\\u0066ix\\n\\\\\\\"suffix\",\"child\":{\"future\":\"\\uD83C\\uDF0A\"}}";
            Saved(payload);
            byte[] original = File.ReadAllBytes(_path);
            Assert.That(_store.Read(Id).json, Is.EqualTo(payload));
            Assert.That(File.ReadAllBytes(_path), Is.EqualTo(original));
        }

        /// <summary>Blocks collection edits that would drop or attach unknown element fields to a different authored entry.</summary>
        [Test] public void UnknownCollectionFieldsBlockUnsafeReplacementAndReorder()
        {
            Saved("{\"children\":[{\"known\":1,\"future\":true},{\"known\":2}]}"); byte[] before = File.ReadAllBytes(_path);
            var value = _store.Load<Value>(Id); value.children.Reverse(); Assert.Throws<InvalidDataException>(() => _store.Save(Id, value)); Assert.That(File.ReadAllBytes(_path), Is.EqualTo(before));
            value = _store.Load<Value>(Id); value.children.Clear(); Assert.Throws<InvalidDataException>(() => _store.Save(Id, value)); Assert.That(File.ReadAllBytes(_path), Is.EqualTo(before));
        }

        /// <summary>Checks an installed owner's saved values before any first load, including disabled-state toggles and raw payload writes.</summary>
        [Test] public void OwnerValidationBlocksWritesBeforeFirstTypedLoad()
        {
            Saved("{\"count\":-1}"); byte[] before = File.ReadAllBytes(_path);
            _store.RegisterValidation(Id, BrickSettingsStore.ValidateJson<Value>);
            Assert.Throws<InvalidDataException>(() => _store.Read(Id)); Assert.Throws<InvalidDataException>(() => _store.SetEnabled(Id, false)); Assert.Throws<InvalidDataException>(() => _store.SaveJson(Id, "{}")); Assert.That(File.ReadAllBytes(_path), Is.EqualTo(before));
        }

        /// <summary>Allows a known optional field to be removed while retaining foreign fields and refusing unsafe nested removal.</summary>
        [Test] public void RawTypedSaveRemovesOnlyUnderstoodFields()
        {
            Saved("{\"count\":2,\"flag\":false,\"child\":{\"known\":1},\"children\":[]," +
                "\"futureRoot\":true,\"futureList\":[1,2],\"futureObject\":{\"value\":3},\"futureNull\":null}");
            _store.SaveJson<Value>(Id, "{\"flag\":true}");
            Assert.That(_store.Read(Id).json, Is.EqualTo("{\"flag\":true,\"futureRoot\":true," +
                "\"futureList\":[1,2],\"futureObject\":{\"value\":3},\"futureNull\":null}"));
            Saved("{\"child\":{\"known\":1,\"future\":true}}"); byte[] before = File.ReadAllBytes(_path);
            Assert.Throws<InvalidDataException>(() => _store.SaveJson<Value>(Id, "{}")); Assert.That(File.ReadAllBytes(_path), Is.EqualTo(before));
        }

        /// <summary>Reads missing defaults without creating storage and accepts only a complete version-1 object for explicit saves.</summary>
        [Test] public void MissingDefaultsAreReadOnlyAndSaveJsonIsStrict()
        {
            Assert.That(_store.Load<Value>(Id).count, Is.EqualTo(2)); Assert.That(Directory.Exists(_root), Is.False);
            Assert.Throws<InvalidDataException>(() => _store.SaveJson(Id, "{garbage")); Assert.That(Directory.Exists(_root), Is.False);
            _store.SaveJson(Id, "{\"formatVersion\":1,\"count\":4}"); Assert.That(_store.Load<Value>(Id).count, Is.EqualTo(4));
        }

        /// <summary>Retries a brief Windows reader lock while retaining the original snapshot and unknown payload fields.</summary>
        [Test] public void BriefReaderLockAllowsAtomicPromotionAfterRelease()
        {
            Saved("{\"count\":2,\"future\":true}");
            var reader = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var started = new System.Threading.ManualResetEventSlim();
            var release = System.Threading.Tasks.Task.Run(() => { started.Set(); System.Threading.Thread.Sleep(30); reader.Dispose(); });
            try { Assert.That(started.Wait(2000), Is.True); _store.Save(Id, new Value { count = 3 }); }
            finally { reader.Dispose(); Assert.That(release.Wait(2000), Is.True); }
            Assert.That(_store.Load<Value>(Id).count, Is.EqualTo(3));
            Assert.That(_store.Read(Id).json, Does.Contain("\"future\":true"));
            Assert.That(Directory.GetFiles(_root, "*.tmp"), Is.Empty);
        }
    }
}
