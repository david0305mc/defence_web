using System;
using System.Linq;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    /// <summary>웹 kingdom/tests/simulation.test.js 포팅.</summary>
    [TestFixture]
    public class SimulationTests
    {
        [Test]
        public void WeightedNavigationQueueReturnsMinimumCosts()
        {
            var q = new MinHeap();
            double[] values = { 8, 2, 15, 1, 9, 3 };
            for (int i = 0; i < values.Length; i++) q.Push(i, values[i]);
            var popped = Enumerable.Range(0, 6).Select(_ => q.Pop().Cost).ToArray();
            CollectionAssert.AreEqual(new double[] { 1, 2, 3, 8, 9, 15 }, popped);
        }

        [Test]
        public void InvalidPlacementAndInsufficientFundsAreAtomic()
        {
            var s = Game();
            string before = BuildingsText(s);
            var res = s.Resources;
            Assert.IsNotNull(s.Build(BuildingType.Archer, 11, 11).Error);
            Assert.AreEqual(res, s.Resources);
            Assert.AreEqual(before, BuildingsText(s));
            s.Resources.Gold = 0;
            var p = EmptyCell(s);
            Assert.IsNotNull(s.Build(BuildingType.Archer, p.x, p.z).Error);
            Assert.AreEqual(before, BuildingsText(s));
            Assert.AreEqual(res.Wood, s.Resources.Wood);
        }

        [Test]
        public void MovingIsFreeAndPreservesIdentityLevelAndHealth()
        {
            var s = Game();
            var b = s.Buildings.First(v => v.Type == BuildingType.Archer);
            b.Level = 2;
            b.Hp = 123;
            var p = EmptyCell(s);
            var res = s.Resources;
            Assert.AreEqual(b.Id, s.Occupancy[b.Z * GameConfig.Size + b.X]);
            Assert.IsNull(s.Move(b.Id, p.x, p.z, 1).Error);
            Assert.AreEqual(2, b.Level);
            Assert.AreEqual(123, b.Hp);
            Assert.AreEqual(res, s.Resources);
            Assert.AreEqual(b.Id, s.Occupancy[p.z * GameConfig.Size + p.x]);
        }

        [Test]
        public void NewBuildingMovementUpgradeAndDemolitionAreBlockedInCombat()
        {
            var s = Game();
            var p = EmptyCell(s);
            var b = s.Buildings[1];
            s.StartWave();
            var resources = s.Resources;
            Assert.IsNotNull(s.Build(BuildingType.Archer, p.x, p.z).Error);
            Assert.IsNotNull(s.Move(b.Id, p.x, p.z, 0).Error);
            Assert.IsNotNull(s.Upgrade(b.Id).Error);
            Assert.IsNotNull(s.Demolish(b.Id).Error);
            Assert.AreEqual(resources, s.Resources);
        }

        [Test]
        public void RepairInCombatIsSupportedAndHealthIsCapped()
        {
            var s = Game();
            var b = s.Buildings[1];
            b.Hp = 10;
            s.StartWave();
            Assert.IsNull(s.Repair(b.Id).Error);
            Assert.AreEqual(b.MaxHp, b.Hp);
            var res = s.Resources;
            Assert.IsNotNull(s.Repair(b.Id).Error);
            Assert.AreEqual(res, s.Resources);
        }

        [Test]
        public void ProductionAndRecoveryIncomeAccrueWithoutAWorkerSimulation()
        {
            var s = Game();
            s.Running = true;
            s.Auto = false;
            var before = s.Resources;
            for (int i = 0; i < 30; i++) s.Tick(GameConfig.Tick);
            Assert.AreEqual(2.55, s.Resources.Gold - before.Gold, .001);
            Assert.AreEqual(2.2, s.Resources.Wood - before.Wood, .001);
            Assert.AreEqual(1.62, s.Resources.Stone - before.Stone, .001);
        }

        [Test]
        public void BossWaitsForManualStartWhileOrdinaryWavesAutoStart()
        {
            var s = Game();
            s.Running = true;
            s.Preparation = .01;
            s.Tick(GameConfig.Tick);
            Assert.AreEqual(GameState.Battle, s.State);
            var b = Game();
            b.Wave = 5;
            b.Running = true;
            b.Preparation = .01;
            b.Tick(GameConfig.Tick);
            Assert.AreEqual(GameState.Preparation, b.State);
            Assert.IsTrue(b.StartWave());
        }

        [Test]
        public void SealedKeepIsReachableBySiegeButLiveBuildingsCannotBeTraversed()
        {
            var s = Game();
            s.Buildings.RemoveAll(b => b.Type != BuildingType.Keep);
            for (int x = 10; x <= 14; x++)
            {
                s.Add(BuildingType.Wall, x, 10);
                s.Add(BuildingType.Wall, x, 14);
            }
            for (int z = 11; z <= 13; z++)
            {
                s.Add(BuildingType.Wall, 10, z);
                s.Add(BuildingType.Wall, 14, z);
            }
            s.RebuildOccupancy();
            s.UpdateField();
            Assert.IsTrue(JsMath.IsFinite(s.Field[12]));
            s.Running = true;
            s.Auto = false;
            s.StartWave();
            s.Spawned = s.WaveConfig.Count;
            s.Spawn();
            var u = s.Units;
            int active = FirstActive(s);
            u.X[active] = 12;
            u.Z[active] = 7;
            bool attacked = false;
            for (int t = 0; t < 900 && s.State == GameState.Battle; t++)
            {
                s.Tick(GameConfig.Tick);
                for (int j = 0; j < GameConfig.Capacity; j++)
                {
                    if (u.Active[j] != 0)
                        Assert.AreEqual(0, s.Occupancy[JsMath.RoundToInt(u.Z[j]) * GameConfig.Size + JsMath.RoundToInt(u.X[j])], "enemy entered a live building");
                }
                if (s.Buildings.Any(b => b.Type == BuildingType.Wall && b.Hp < b.MaxHp)) attacked = true;
            }
            Assert.IsTrue(attacked, "enemy should attack sealed wall");
        }

        [Test]
        public void DestroyedBuildingClearsOccupancyAndFieldCanBeRebuilt()
        {
            var s = Game();
            var b = s.Buildings.First(v => v.Type == BuildingType.Wall);
            s.DamageBuilding(b, 99999);
            Assert.AreEqual(0, s.Occupancy[b.Z * GameConfig.Size + b.X]);
            Assert.IsTrue(s.Dirty);
            s.UpdateField();
            Assert.IsFalse(s.Dirty);
            Assert.AreEqual(0, s.ById(b.Id).Hp);
        }

        [Test]
        public void AreaDamageRewardsDeathOnceAndStaleSlotsAreIdentifiable()
        {
            var s = Game();
            s.Spawn();
            int i = FirstActive(s);
            uint generation = s.Units.Generation[i];
            double gold = s.Resources.Gold;
            s.DamageUnit(i, 99999);
            s.DamageUnit(i, 99999);
            Assert.AreEqual(gold + GameConfig.Monster.Gold, s.Resources.Gold);
            Assert.AreEqual(1, s.Kills);
            s.Spawn();
            Assert.AreEqual(generation + 1, s.Units.Generation[i]);
        }

        [Test]
        public void MeteorAffectsAllTargetsInRadiusAndObservesCooldown()
        {
            var s = Game();
            s.StartWave();
            for (int j = 0; j < 20; j++)
            {
                s.Spawn();
                int i = Enumerable.Range(0, GameConfig.Capacity).First(k => s.Units.Active[k] != 0 && s.Units.X[k] != 12);
                s.Units.X[i] = 12;
                s.Units.Z[i] = 5;
            }
            Assert.AreEqual(20, s.Alive);
            Assert.IsNull(s.Skill(KingdomSkill.Meteor, 12, 5).Error);
            Assert.AreEqual(0, s.Alive);
            Assert.AreEqual(20, s.Kills);
            Assert.IsNotNull(s.Skill(KingdomSkill.Meteor, 12, 5).Error);
        }

        [Test]
        public void SpatialSearchCoversAFullyCrowdedBucketWithoutTruncation()
        {
            var s = Game();
            for (int n = 0; n < 500; n++)
            {
                s.Spawn();
                int i = LastSpawned(s);
                s.Units.X[i] = 12;
                s.Units.Z[i] = 5;
            }
            s.IndexUnits();
            int count = 0;
            s.Nearby(12, 5, 1, _ => count++);
            Assert.AreEqual(500, count);
        }

        [Test]
        public void VictoryRewardAndProgressionSettleOnce()
        {
            var s = Game();
            s.StartWave();
            double before = s.Resources.Gold;
            s.Finish(true);
            s.Finish(true);
            Assert.AreEqual(before + s.WaveConfig.Reward, s.Resources.Gold);
            var loaded = Load(s.Serialize());
            Assert.AreEqual(2, loaded.Wave);
            Assert.Less(loaded.Resources.Gold - before - s.WaveConfig.Reward, .1);
            s.Continue();
            Assert.AreEqual(2, s.Wave);
            s.Continue();
            Assert.AreEqual(2, s.Wave);
        }

        [Test]
        public void DefeatPreservesKingdomAndRestoresKeepForRetry()
        {
            var s = Game();
            int count = s.Buildings.Count;
            s.StartWave();
            s.Keep.Hp = 0;
            s.Finish(false);
            s.Continue();
            Assert.AreEqual(1, s.Wave);
            Assert.AreEqual(count, s.Buildings.Count);
            Assert.AreEqual(s.Keep.MaxHp, s.Keep.Hp);
            Assert.AreEqual(GameState.Preparation, s.State);
            Assert.GreaterOrEqual(s.Resources.Gold, 60);
        }

        [Test]
        public void SaveRoundtripAndDamagedSaveRejection()
        {
            var s = Game();
            var p = EmptyCell(s);
            s.Build(BuildingType.Archer, p.x, p.z);
            var save = s.Serialize();
            var r = Load(save);
            Assert.AreEqual(s.Buildings.Count, r.Buildings.Count);
            Assert.AreEqual(s.Keep.Id, r.Keep.Id);
            Assert.AreEqual(s.NextId - 1, r.Occupancy[p.z * GameConfig.Size + p.x]);
            var badWave = save.Clone();
            badWave.wave = 99;
            Assert.Throws<SaveFormatException>(() => Load(badWave));
            var badResources = save.Clone();
            badResources.resources = new SaveResources { gold = -3, wood = 0, stone = 0 };
            Assert.Throws<SaveFormatException>(() => Load(badResources));
            var dup = save.Clone();
            dup.buildings.Add(dup.buildings[0].Clone());
            Assert.Throws<SaveFormatException>(() => Load(dup));
        }

        [Test]
        public void OfflineSettlementIsCappedAndDoesNotRepeatAfterCommitting()
        {
            var s = Game();
            var save = s.Serialize();
            save.lastSavedAt -= 24 * 3600 * 1000;
            var restored = Load(save);
            Assert.AreEqual(2.2 * GameConfig.OfflineCap, restored.Resources.Gold - save.resources.gold.Value, .001);
            var committed = restored.Serialize();
            var again = Load(committed);
            Assert.Less(again.Resources.Gold - committed.resources.gold.Value, .1);
        }

        [Test]
        public void APreparedFirstWaveResolvesWithoutNaNPositionsOrDoubleRewards()
        {
            var s = Game(RandomSources.Seeded(1));
            Assert.IsNotNull(s.Build(BuildingType.Cannon, 12, 5).Building);
            s.Running = true;
            s.StartWave();
            for (int t = 0; t < 12000 && s.State == GameState.Battle; t++) s.Tick(GameConfig.Tick);
            Assert.AreEqual(GameState.Result, s.State);
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                Assert.IsTrue(JsMath.IsFinite(s.Units.X[i]));
                Assert.IsTrue(JsMath.IsFinite(s.Units.Z[i]));
            }
            Assert.IsTrue(s.Result.Win);
            Assert.AreEqual(s.WaveConfig.Count, s.WaveKills);
        }
    }
}
