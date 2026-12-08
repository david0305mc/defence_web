using System;
using System.Collections.Generic;
using System.Linq;
using DefenceWeb.Persistence;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    /// <summary>웹 save-store.js 테스트(intro-reset·fusion·infantry-limits의 저장 부분)와 JSON 호환 검사.</summary>
    [TestFixture]
    public class PersistenceTests
    {
        private sealed class TestStorage : IKeyValueStorage
        {
            public readonly Dictionary<string, string> Data = new Dictionary<string, string>();
            public Func<string, bool> FailWrite = _ => false;

            public string GetItem(string key) => Data.TryGetValue(key, out var v) ? v : null;

            public void SetItem(string key, string value)
            {
                if (FailWrite(key)) throw new InvalidOperationException("quota");
                Data[key] = value;
            }

            public void RemoveItem(string key) => Data.Remove(key);
        }

        /// <summary>wave 값을 진행도 표시로 쓰는 실제 저장 데이터.</summary>
        private static SaveData Progress(int wave)
        {
            var s = Game(hero: false);
            s.Wave = wave;
            return s.Serialize();
        }

        private static int ProgressOf(string json) => SaveCodec.FromJson(json).wave;

        private static (TestStorage storage, Func<SaveStore> make) Fixture()
        {
            var storage = new TestStorage();
            storage.Data[SaveStore.SaveKey] = SaveCodec.ToJson(Progress(12));
            storage.Data[SaveStore.BackupKey] = SaveCodec.ToJson(Progress(11));
            storage.Data[SaveStore.MigrationBackupKey] = "legacy";
            storage.Data["other-app"] = "keep";
            int sequence = 0;
            return (storage, () => new SaveStore(() => storage, revision: () => $"reset-{++sequence}"));
        }

        private static Dictionary<string, string> Copy(TestStorage s) => new Dictionary<string, string>(s.Data);

        private static void AssertSame(Dictionary<string, string> expected, TestStorage actual)
        {
            Assert.AreEqual(expected.Count, actual.Data.Count);
            foreach (var pair in expected) Assert.AreEqual(pair.Value, actual.GetItem(pair.Key), pair.Key);
        }

        [Test]
        public void SaveJsonMatchesWebFieldOrderAndRoundtrips()
        {
            var s = Game(RandomSources.Constant(.5));
            s.Resources = new ResourceSet(520.5, 420, 240.125);
            string json = SaveCodec.ToJson(s.Serialize());
            StringAssert.Contains("{\"saveVersion\":6,\"hero\":{\"selected\":\"guardian\",\"stacks\":0,\"autoSkills\":true},\"campaignComplete\":false,\"lastSavedAt\":1700000000000,\"resources\":{\"gold\":520.5,\"wood\":420,\"stone\":240.125},\"buildings\":[{\"id\":1,\"type\":\"keep\",\"x\":11,\"z\":11,\"rotation\":0,\"level\":1,\"hp\":2200,\"maxHp\":2200,\"rank\":1,\"specialization\":null,\"targetPriority\":\"keep\"}", json);
            Assert.IsTrue(json.EndsWith("\"wave\":1,\"territory\":7,\"rally\":{\"x\":12,\"z\":6},\"auto\":true,\"battleInterrupted\":false,\"pendingResult\":null}"), json);
            var loaded = Load(SaveCodec.FromJson(json));
            Assert.AreEqual(Snapshot(s), Snapshot(loaded));
        }

        [Test]
        public void MalformedJsonTypesAreRejectedLikeTheWebRestore()
        {
            string valid = SaveCodec.ToJson(Game().Serialize());
            foreach (var (from, to) in new[]
            {
                ("\"wave\":1", "\"wave\":1.5"),
                ("\"wave\":1", "\"wave\":\"1\""),
                ("\"x\":11", "\"x\":\"11\""),
                ("\"rank\":1", "\"rank\":1.5"),
                ("\"stacks\":0", "\"stacks\":-1"),
                ("\"saveVersion\":6", "\"saveVersion\":7"),
            })
            {
                string broken = ReplaceFirst(valid, from, to);
                Assert.Throws<SaveFormatException>(() => new Kingdom(SaveCodec.FromJson(broken)), to);
            }
            Assert.Throws<SaveFormatException>(() => SaveCodec.FromJson("{broken"));
        }

        private static string ReplaceFirst(string text, string from, string to)
        {
            int i = text.IndexOf(from, StringComparison.Ordinal);
            Assert.GreaterOrEqual(i, 0, from);
            return text.Substring(0, i) + to + text.Substring(i + from.Length);
        }

        [Test]
        public void MalformedPrimarySaveFallsBackToValidBackup()
        {
            var valid = Progress(3);
            var invalid = valid.Clone();
            invalid.buildings[0].maxHp = 999999;
            var storage = new TestStorage();
            storage.Data[SaveStore.SaveKey] = SaveCodec.ToJson(invalid);
            storage.Data[SaveStore.BackupKey] = SaveCodec.ToJson(valid);
            var store = new SaveStore(() => storage, validate: v => new Kingdom(v));
            var r = store.Load();
            Assert.IsTrue(r.Warning.Length > 0);
            Assert.AreEqual(3, r.Saved.wave);
        }

        [Test]
        public void SaveMovesThePreviousSaveToBackup()
        {
            var storage = new TestStorage();
            var store = new SaveStore(() => storage);
            store.Load();
            store.Save(() => Progress(1));
            store.Save(() => Progress(2));
            Assert.AreEqual(2, ProgressOf(storage.GetItem(SaveStore.SaveKey)));
            Assert.AreEqual(1, ProgressOf(storage.GetItem(SaveStore.BackupKey)));
        }

        [Test]
        public void ResetReplacesPrimaryAndBackupRemovesMigrationAndPreservesUnrelatedStorage()
        {
            var (data, make) = Fixture();
            var s = make();
            s.Load();
            Assert.IsFalse(s.Reset(() => Progress(1)).Value.CleanupPending);
            Assert.AreEqual(1, make().Load().Saved.wave);
            Assert.AreEqual(1, ProgressOf(data.GetItem(SaveStore.BackupKey)));
            Assert.IsNull(data.GetItem(SaveStore.MigrationBackupKey));
            Assert.AreEqual("keep", data.GetItem("other-app"));
            Assert.IsNull(s.MigrationBackup());
            s.PreserveMigration("{\"progress\":99}");
            Assert.IsNull(data.GetItem(SaveStore.MigrationBackupKey));
        }

        [Test]
        public void FailureBeforeResetCommitLeavesAllExistingProgressIntact()
        {
            var (data, make) = Fixture();
            var before = Copy(data);
            data.FailWrite = _ => true;
            Assert.Throws<InvalidOperationException>(() => make().Reset(() => Progress(1)));
            AssertSame(before, data);
            data.FailWrite = _ => false;
            Assert.AreEqual(12, make().Load().Saved.wave);
        }

        [Test]
        public void FailureAfterAtomicResetCannotResurrectOldPrimaryBackupOrMigration()
        {
            var (data, make) = Fixture();
            data.FailWrite = key => key != SaveStore.ResetKey;
            Assert.IsTrue(make().Reset(() => Progress(1)).Value.CleanupPending);
            Assert.AreEqual(12, ProgressOf(data.GetItem(SaveStore.SaveKey)));
            Assert.AreEqual(1, make().Load().Saved.wave);
            Assert.IsNull(make().MigrationBackup());
        }

        [Test]
        public void AnotherSessionWithThePreviousGenerationCannotSaveOverAReset()
        {
            var (data, make) = Fixture();
            var stale = make();
            var current = make();
            stale.Load();
            current.Load();
            current.Reset(() => Progress(1));
            var before = Copy(data);
            Assert.Throws<InvalidOperationException>(() => stale.Save(() => Progress(12)));
            Assert.Throws<InvalidOperationException>(() => stale.PreserveMigration("{}"));
            AssertSame(before, data);
        }

        [Test]
        public void NewSessionsContinueSavingAndRecoverOnlyCurrentGenerationBackups()
        {
            var (data, make) = Fixture();
            make().Reset(() => Progress(1));
            var s = make();
            s.Load();
            s.Save(() => Progress(2));
            s.Save(() => Progress(3));
            data.Data[SaveStore.SaveKey] = "broken";
            Assert.AreEqual(2, make().Load().Saved.wave);
            data.Data[SaveStore.BackupKey] = SaveCodec.ToJson(Progress(9));
            Assert.AreEqual(1, make().Load().Saved.wave);
        }

        [Test]
        public void ASecondResetInvalidatesSessionsFromTheFirstReset()
        {
            var (_, make) = Fixture();
            var s = make();
            s.Reset(() => Progress(1));
            var stale = make();
            stale.Load();
            s.Reset(() => Progress(1));
            Assert.Throws<InvalidOperationException>(() => stale.Save(() => Progress(2)));
        }

        [Test]
        public void CorruptResetMarkerRefusesToLoadOrOverwriteOldProgress()
        {
            var (data, make) = Fixture();
            data.Data[SaveStore.ResetKey] = "broken";
            var s = make();
            var r = s.Load();
            Assert.IsNull(r.Saved);
            StringAssert.Contains("초기화", r.Warning);
            Assert.Throws<Json.ParseException>(() => s.Save(() => Progress(1)));
            Assert.AreEqual(12, ProgressOf(data.GetItem(SaveStore.SaveKey)));
        }

        [Test]
        public void DisabledModeDoesNotAccessStorageOrSerializeAReset()
        {
            Func<IKeyValueStorage> fail = () => throw new InvalidOperationException("must not run");
            var s = new SaveStore(fail, revision: () => throw new InvalidOperationException("must not run"), enabled: false);
            Assert.IsNull(s.Reset(() => throw new InvalidOperationException("must not run")));
            Assert.IsFalse(s.Save(() => throw new InvalidOperationException("must not run")));
            Assert.IsNull(s.Load().Saved);
        }

        [Test]
        public void InvalidNewStateIsRejectedBeforeMutatingAnySave()
        {
            var (data, _) = Fixture();
            var before = Copy(data);
            var s = new SaveStore(() => data, validate: _ => throw new SaveFormatException("invalid"));
            Assert.Throws<SaveFormatException>(() => s.Reset(() => Progress(1)));
            AssertSame(before, data);
        }

        [Test]
        public void ResettingADevelopedKingdomRestoresAllNewGameDefaults()
        {
            var (data, _) = Fixture();
            var s = new SaveStore(() => data, validate: v => new Kingdom(v.Clone(), new KingdomOptions { NowMs = () => FixedNow }), revision: () => "new-kingdom");
            var developed = Game();
            developed.Wave = 8;
            developed.Resources.Gold = 9999;
            developed.Hero.Stacks = 100;
            developed.Hero.AutoSkills = false;
            s.Save(() => developed.Serialize());
            var fresh = Game();
            s.Reset(() => fresh.Serialize());
            var restored = Load(s.Load().Saved);
            Assert.AreEqual(Snapshot(fresh), Snapshot(restored));
            Assert.AreEqual(0, restored.Hero.Stacks);
        }
    }
}
