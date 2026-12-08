using System.Collections.Generic;
using System.Linq;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    /// <summary>웹 kingdom/tests/fusion.test.js 포팅(저장소 백업 동작은 2단계 저장 계층에서 다룬다).</summary>
    [TestFixture]
    public class FusionTests
    {
        private static (Kingdom s, Building a, Building b) Setup(BuildingType type = BuildingType.Archer)
        {
            var s = Game(RandomSources.Constant(.5), hero: false);
            s.Buildings.RemoveAll(v => v.Type != BuildingType.Keep);
            s.Resources = new ResourceSet(10000, 10000, 10000);
            s.Auto = false;
            var a = s.Add(type, 10, 8);
            var b = s.Add(type, 14, 8);
            s.RebuildOccupancy();
            return (s, a, b);
        }

        private static (Kingdom s, Building a) Rank3(BuildingType type, string branch)
        {
            var (s, a, b) = Setup(type);
            var c = s.Add(type, 8, 9);
            var d = s.Add(type, 16, 9);
            s.RebuildOccupancy();
            Assert.IsNull(s.Fuse(a.Id, b.Id).Error);
            Assert.IsNull(s.Fuse(c.Id, d.Id).Error);
            Assert.IsNull(s.Fuse(a.Id, c.Id, branch).Error);
            return (s, a);
        }

        private sealed class Battle
        {
            public Kingdom S;
            public Building A;
            public int[] Ids;
            public double[] Damage;
        }

        private static Battle RunBattle(BuildingType type, string branch, (double x, double z)[] positions)
        {
            var (s, a) = Rank3(type, branch);
            s.Running = true;
            s.StartWave();
            s.Spawned = s.WaveConfig.Count;
            s.SpawnTimer = 999;
            var ids = positions.Select(p =>
            {
                s.Spawn();
                int i = LastSpawned(s);
                s.Units.X[i] = p.x;
                s.Units.Z[i] = p.z;
                s.Units.Hp[i] = s.Units.MaxHp[i] = 10000;
                return i;
            }).ToArray();
            s.Tick(0);
            return new Battle { S = s, A = a, Ids = ids, Damage = ids.Select(i => 10000 - s.Units.Hp[i]).ToArray() };
        }

        [Test]
        public void FusionPreviewIsReadOnlyCommitKeepsSourceIdentityAndFreesMaterialOccupancy()
        {
            var (s, a, b) = Setup();
            string before = Snapshot(s);
            int count = s.Buildings.Count;
            var p = s.GetFusionPreview(a.Id, b.Id);
            Assert.AreEqual(before, Snapshot(s));
            Assert.AreEqual(2, p.Result.Rank);
            Assert.Less(p.Stats.Damage, 2 * GameConfig.Buildings[BuildingType.Archer].Damage);
            Assert.IsNull(s.Fuse(a.Id, b.Id).Error);
            Assert.AreEqual(count - 1, s.Buildings.Count);
            Assert.AreSame(a, s.ById(a.Id));
            Assert.AreEqual(10, a.X);
            Assert.AreEqual(8, a.Z);
            Assert.AreEqual(0, s.Occupancy[8 * GameConfig.Size + 14]);
            Assert.AreEqual(a.Id, s.Occupancy[8 * GameConfig.Size + 10]);
            Assert.IsTrue(s.Dirty);
            string after = Snapshot(s);
            Assert.IsNotNull(s.Fuse(a.Id, b.Id).Error);
            Assert.AreEqual(after, Snapshot(s));
        }

        [Test]
        public void FusionPreservesHigherUpgradeLevelInEitherDirectionAndRefundsOnlyDuplicatedInvestment()
        {
            foreach (bool reverse in new[] { false, true })
            {
                var (s, a, b) = Setup(BuildingType.Cannon);
                s.Upgrade(a.Id);
                s.Upgrade(a.Id);
                s.Upgrade(b.Id);
                var resources = s.Resources;
                var refund = TowerRules.UpgradeInvestment(BuildingType.Cannon, 2);
                var r = s.Fuse(reverse ? b.Id : a.Id, reverse ? a.Id : b.Id);
                Assert.AreEqual(3, r.Building.Level);
                Assert.AreEqual(2, r.Building.Rank);
                foreach (var k in ResourceSet.All) Assert.AreEqual(resources[k] + refund[k], s.Resources[k]);
                double health = r.Building.MaxHp;
                s.Upgrade(r.Building.Id);
                Assert.AreEqual(2, r.Building.Rank);
                Assert.Greater(r.Building.MaxHp, health);
                Assert.AreEqual(TowerRules.MaxHealth(r.Building), r.Building.MaxHp);
            }
        }

        [Test]
        public void FusionCarriesDamageProportionAndDoesNotRepairForFree()
        {
            var (s, a, b) = Setup();
            a.Hp = a.MaxHp / 4;
            b.Hp = b.MaxHp / 2;
            s.Fuse(a.Id, b.Id);
            Assert.AreEqual(JsMath.Round(a.MaxHp * .375), a.Hp);
            s.Repair(a.Id);
            Assert.AreEqual(a.MaxHp, a.Hp);
        }

        [Test]
        public void InvalidRecipesRuinsWrongRanksAndCombatAttemptsAreAtomic()
        {
            foreach (string invalid in new[] { "same", "missing", "type", "ruin", "rank", "combat", "earlyBranch" })
            {
                var (s, a, b) = Setup();
                int id = b.Id;
                string branch = null;
                if (invalid == "same") id = a.Id;
                if (invalid == "missing") id = 999;
                if (invalid == "type") b.Type = BuildingType.Frost;
                if (invalid == "ruin") b.Hp = 0;
                if (invalid == "rank") b.Rank = 2;
                if (invalid == "combat") s.StartWave();
                if (invalid == "earlyBranch") branch = "rapid";
                string before = Snapshot(s);
                var occupancy = OccupancyCopy(s);
                Assert.IsNotNull(s.Fuse(a.Id, id, branch).Error, invalid);
                Assert.AreEqual(before, Snapshot(s));
                CollectionAssert.AreEqual(occupancy, OccupancyCopy(s));
            }
            var (w, wa, wb) = Setup(BuildingType.Wall);
            Assert.IsNotNull(w.Fuse(wa.Id, wb.Id).Error);
        }

        [Test]
        public void FinalFusionRequiresAnExplicitValidSpecializationAndMaxRankCannotMerge()
        {
            var (s, a, b) = Setup();
            a.Rank = b.Rank = 2;
            a.MaxHp = a.Hp = TowerRules.MaxHealth(a);
            b.MaxHp = b.Hp = TowerRules.MaxHealth(b);
            foreach (string branch in new[] { null, "invalid", "toString", "__proto__" })
            {
                string before = Snapshot(s);
                Assert.IsNotNull(s.Fuse(a.Id, b.Id, branch).Error);
                Assert.AreEqual(before, Snapshot(s));
            }
            Assert.IsNull(s.Fuse(a.Id, b.Id, "pierce").Error);
            Assert.AreEqual(3, a.Rank);
            Assert.AreEqual(Specialization.Pierce, a.Specialization);
            var c = s.Add(BuildingType.Archer, 14, 8);
            c.Rank = 3;
            c.Specialization = Specialization.Rapid;
            string snapshot = Snapshot(s);
            Assert.IsNotNull(s.Fuse(a.Id, c.Id, "rapid").Error);
            Assert.AreEqual(snapshot, Snapshot(s));
        }

        [Test]
        public void AllSixSpecializationsSurviveSaveLoadMoveDefeatAndCombatRepair()
        {
            foreach (var pair in GameConfig.Branches)
            {
                foreach (var spec in pair.Value.Keys)
                {
                    var (s, a) = Rank3(pair.Key, spec.Id());
                    s.Upgrade(a.Id);
                    s.Move(a.Id, 9, 9, 1);
                    a.Hp = 10;
                    var loaded = Load(s.Serialize(), hero: true);
                    var b = loaded.ById(a.Id);
                    Assert.AreEqual(3, b.Rank);
                    Assert.AreEqual(spec, b.Specialization);
                    Assert.AreEqual(2, b.Level);
                    Assert.AreEqual(9, b.X);
                    Assert.AreEqual(1, b.Rotation);
                    Assert.AreEqual(10, b.Hp);
                    loaded.StartWave();
                    loaded.Repair(b.Id);
                    Assert.AreEqual(b.MaxHp, b.Hp);
                    loaded.Finish(false);
                    loaded.Continue();
                    Assert.AreEqual(spec, b.Specialization);
                    Assert.AreEqual(3, b.Rank);
                }
            }
        }

        [Test]
        public void LegacyV1SavesMigrateToRank1AndMalformedV2SavesAreRejected()
        {
            var (s, a, _) = Setup();
            s.Upgrade(a.Id);
            var old = s.Serialize();
            old.saveVersion = 1;
            foreach (var b in old.buildings)
            {
                b.rank = null;
                b.specialization = null;
            }
            var loaded = Load(old);
            Assert.AreEqual(1, loaded.ById(a.Id).Rank);
            Assert.AreEqual(2, loaded.ById(a.Id).Level);
            Assert.AreEqual(6, loaded.Serialize().saveVersion);
            var valid = loaded.Serialize();
            var patches = new List<System.Action<SaveBuilding>>
            {
                v => v.rank = 4,
                v => { v.rank = 2; v.specialization = "rapid"; },
                v => { v.rank = 3; v.specialization = null; },
                v => { v.rank = 3; v.specialization = "toString"; },
                v => v.maxHp = 999999,
            };
            foreach (var patch in patches)
            {
                var invalid = valid.Clone();
                patch(invalid.buildings[1]);
                Assert.Throws<SaveFormatException>(() => Load(invalid));
            }
        }

        [Test]
        public void FusionRefundCannotOverflowResourcesAndConsumedMaterialsCannotRefundTwiceAfterReload()
        {
            var (s, a, b) = Setup();
            s.Upgrade(a.Id);
            s.Upgrade(b.Id);
            s.Resources.Gold = JsMath.MaxSafeInteger;
            string before = Snapshot(s);
            Assert.IsNotNull(s.Fuse(a.Id, b.Id).Error);
            Assert.AreEqual(before, Snapshot(s));
            s.Resources.Gold = 1000;
            s.Fuse(a.Id, b.Id);
            var loaded = Load(s.Serialize());
            before = Snapshot(loaded);
            Assert.IsNotNull(loaded.Fuse(a.Id, b.Id).Error);
            Assert.AreEqual(before, Snapshot(loaded));
        }

        [Test]
        public void DemolitionRefundsTheBaseConstructionInvestmentOfAllFusedMaterialsOnce()
        {
            var (s, a) = Rank3(BuildingType.Cannon, "blast");
            double gold = s.Resources.Gold;
            s.Demolish(a.Id);
            Assert.AreEqual(GameConfig.Buildings[BuildingType.Cannon].Cost.Gold * 4 * .5, s.Resources.Gold - gold);
            string after = Snapshot(s);
            Assert.IsNotNull(s.Demolish(a.Id).Error);
            Assert.AreEqual(after, Snapshot(s));
        }

        [Test]
        public void RapidArcherFiresSoonerWhilePiercingHitsAtMostThreeAlignedTargets()
        {
            var pos = new[] { (10.0, 7.0), (10, 6), (10, 5), (10, 4), (12, 6) };
            var p = RunBattle(BuildingType.Archer, "pierce", pos);
            var r = RunBattle(BuildingType.Archer, "rapid", pos);
            Assert.AreEqual(3, p.Damage.Count(v => v > 0));
            Assert.AreEqual(0, p.Damage[4]);
            Assert.AreEqual(1, r.Damage.Count(v => v > 0));
            Assert.Less(r.A.Cooldown, p.A.Cooldown);
            r.S.Events.Clear();
            p.S.Events.Clear();
            double elapsed = r.A.Cooldown + .001;
            r.S.Tick(elapsed);
            p.S.Tick(elapsed);
            Assert.AreEqual(1, r.S.Events.Count(e => e.Type == SimEventType.Shot && e.BuildingId == r.A.Id));
            Assert.AreEqual(0, p.S.Events.Count(e => e.Type == SimEventType.Shot && e.BuildingId == p.A.Id));
        }

        [Test]
        public void BlastCannonReachesAWiderGroupFocusedCannonTradesSplashForSingleTargetDamage()
        {
            var pos = new[] { (10.0, 7.0), (8, 7) };
            var blast = RunBattle(BuildingType.Cannon, "blast", pos);
            var focus = RunBattle(BuildingType.Cannon, "focus", pos);
            Assert.IsTrue(blast.Damage.All(v => v > 0));
            Assert.Greater(focus.Damage[0], blast.Damage[0]);
            Assert.AreEqual(0, focus.Damage[1]);
        }

        [Test]
        public void BlizzardSlowsAGroupWhileDeepFrostStronglySlowsOneTargetAndResetsReusedSlots()
        {
            var pos = new[] { (10.0, 7.0), (8, 7) };
            var wide = RunBattle(BuildingType.Frost, "blizzard", pos);
            var deep = RunBattle(BuildingType.Frost, "deep", pos);
            Assert.IsTrue(wide.Ids.All(i => wide.S.Units.Slow[i] > 0));
            Assert.AreEqual(0, deep.S.Units.Slow[deep.Ids[1]]);
            Assert.Less(deep.S.Units.SlowFactor[deep.Ids[0]], wide.S.Units.SlowFactor[wide.Ids[0]]);
            int i0 = deep.Ids[0];
            deep.S.DamageUnit(i0, 999999);
            deep.S.Spawn();
            Assert.AreEqual(0, deep.S.Units.Slow[i0]);
            Assert.AreEqual(1, deep.S.Units.SlowFactor[i0]);
        }

        [Test]
        public void WeakerFrostCannotExtendAStrongerSlowAndCachedStatsRefreshAfterUpgrades()
        {
            var battle = RunBattle(BuildingType.Frost, "deep", new[] { (10.0, 7.0) });
            var s = battle.S;
            int i = battle.Ids[0];
            s.Units.Slow[i] = .1;
            var basic = s.Add(BuildingType.Frost, 9, 8);
            basic.Cooldown = 0;
            battle.A.Cooldown = 100;
            s.Tick(0);
            Assert.Less(s.Units.Slow[i], .11);
            Assert.Less(s.Units.SlowFactor[i], .2);
            var (t, b) = Rank3(BuildingType.Archer, "rapid");
            double before = t.CombatStats(b).Damage;
            t.Upgrade(b.Id);
            Assert.Greater(t.CombatStats(b).Damage, before);
        }

        [Test]
        public void EqualFrostStrengthRefreshesDurationDespiteFloat32Rounding()
        {
            var battle = RunBattle(BuildingType.Frost, "blizzard", new[] { (10.0, 7.0) });
            var s = battle.S;
            int i = battle.Ids[0];
            s.Units.Slow[i] = .1;
            battle.A.Cooldown = 0;
            s.Tick(0);
            Assert.AreEqual((float)GameConfig.Buildings[BuildingType.Frost].SlowDuration, (float)s.Units.Slow[i]);
        }
    }
}
