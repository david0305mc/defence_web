using System;
using System.Collections.Generic;
using System.Linq;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    /// <summary>웹 kingdom/tests/wave-pressure.test.js 포팅.</summary>
    [TestFixture]
    public class WavePressureTests
    {
        [Test]
        public void AllWaveGroupsHaveThreeOrFourMembersNearbyLanesOrdinaryLeadersAndExactRoleQuotas()
        {
            foreach (var w in GameConfig.Waves)
            {
                var plan = WaveSpawns.Plan(w, RandomSources.Seeded(42));
                Assert.AreEqual(w.Count + (w.Boss ? 1 : 0), plan.Count);
                Assert.AreEqual(w.SiegeCount, plan.Count(p => p.Siege));
                Assert.AreEqual(w.RangedCount, plan.Count(p => p.Ranged));
                Assert.AreEqual(w.Boss ? 1 : 0, plan.Count(p => p.Boss));
                for (int k = 0; k < plan.Count; k++)
                {
                    var p = plan[k];
                    Assert.IsTrue(JsMath.IsFinite(p.Lane) && p.Lane >= 6 && p.Lane <= 18);
                    Assert.IsFalse(p.Siege && p.Ranged);
                    if (p.Boss) continue;
                    Assert.IsTrue(p.Size == 3 || p.Size == 4);
                    if (p.Member == 0) Assert.IsTrue(!p.Siege && !p.Ranged);
                    var next = k + 1 < plan.Count ? plan[k + 1] : null;
                    double expected = p.Member == p.Size - 1 ? w.GroupGap
                        : w.StaggerRanged && next != null && next.Ranged ? GameConfig.SpawnGroup.RangedDelay
                        : GameConfig.SpawnGroup.MemberInterval;
                    Assert.AreEqual(expected, p.Delay);
                    var group = plan.Where(v => v.Group == p.Group).ToList();
                    Assert.AreEqual(p.Size, group.Count);
                    Assert.LessOrEqual(group.Max(v => v.Lane) - group.Min(v => v.Lane), 1.651);
                    if (p.Siege) Assert.AreEqual(1, p.Member);
                }
            }
        }

        [Test]
        public void RealSchedulerUsesTightBurstsAndLongerGapsOnAllThreeEntryDirections()
        {
            foreach (int wave in new[] { 1, 4, 5 })
            {
                var s = Game(RandomSources.Constant(.5));
                s.Wave = wave;
                s.Running = true;
                s.StartWave();
                var recorded = new List<(double time, double x, double z)>();
                s.SpawnHook = (boss, siege, ranged, lane, front) =>
                {
                    int i = s.Free[s.Free.Count - 1];
                    bool ok = s.SpawnCore(boss, siege, ranged, lane, front);
                    if (ok) recorded.Add((s.Time, s.Units.X[i], s.Units.Z[i]));
                    return ok;
                };
                for (int tick = 0; tick < 200 && recorded.Count < 5; tick++) s.Tick(GameConfig.Tick);
                Assert.AreEqual(5, recorded.Count);
                for (int i = 1; i < recorded.Count; i++)
                    Assert.LessOrEqual(Math.Abs(recorded[i].time - recorded[i - 1].time - s.WaveSpawns[i - 1].Delay), GameConfig.Tick + .00001);
                bool north = s.Direction == "북쪽";
                foreach (var p in recorded) Assert.AreEqual(s.Direction == "동쪽" ? 23 : 1, north ? p.z : p.x);
                var values = recorded.Take(4).Select(p => north ? p.x : p.z).ToList();
                Assert.Less(values.Max() - values.Min(), 1.66);
            }
        }

        [Test]
        public void FullEnemyPoolDoesNotConsumeASpawnOrAccumulateACatchUpFlood()
        {
            var s = Game();
            s.Running = true;
            s.StartWave();
            s.Free.Clear();
            for (int t = 0; t < 90; t++) s.Tick(GameConfig.Tick);
            Assert.AreEqual(0, s.Spawned);
            Assert.AreEqual(0, s.SpawnTimer);
            s.Free.AddRange(new[] { 0, 1, 2, 3 });
            s.Tick(GameConfig.Tick);
            Assert.AreEqual(1, s.Spawned);
            Assert.AreEqual(1, s.Alive);
            Assert.Greater(s.SpawnTimer, 0);
        }

        [Test]
        public void RetryAndSavedInterruptionRestartTheGroupPlanWithoutSavingRuntimeSpawnState()
        {
            var s = Game(RandomSources.Constant(.5));
            s.Running = true;
            s.StartWave();
            for (int t = 0; t < 30; t++) s.Tick(GameConfig.Tick);
            Assert.Greater(s.Spawned, 1);
            var save = s.Serialize();
            var restored = Load(save);
            Assert.AreEqual(GameState.Preparation, restored.State);
            restored.StartWave();
            Assert.AreEqual(0, restored.Spawned);
            Assert.AreEqual(20, restored.WaveSpawns.Count);
            s.Finish(false);
            s.Continue();
            s.StartWave();
            Assert.AreEqual(0, s.SpawnTimer);
            Assert.AreEqual(0, s.Spawned);
            Assert.AreEqual(0, s.Alive);
        }

        [Test]
        public void OrdinaryStrengthIncreasesWhileSpecialHpSpeedDamageAndRewardsStayUnchanged()
        {
            var s = Game();
            s.Wave = 1;
            var cases = new[] { (false, false, false, 120.0, 1.55), (false, true, false, 180, .81), (false, false, true, 48, 1.1475), (true, false, false, 960, .918) };
            foreach (var (boss, siege, ranged, hp, speed) in cases)
            {
                int i = s.Free[s.Free.Count - 1];
                s.Spawn(boss, siege, ranged);
                Assert.AreEqual(hp, s.Units.MaxHp[i], .001);
                double baseSpeed = boss || siege || ranged ? GameConfig.SpecialMonsterBase.Speed : GameConfig.Monster.Speed;
                Assert.AreEqual(speed, baseSpeed * (boss ? .68 : siege ? .6 : ranged ? .85 : 1), .00001);
            }
            Assert.AreEqual(15, GameConfig.Monster.Damage);
            Assert.AreEqual(4, GameConfig.Monster.Gold);
        }

        private static (double damage, bool alive, double time) Duel(bool support)
        {
            var s = Game(RandomSources.Constant(.5));
            s.Buildings.RemoveAll(b => b.Type != BuildingType.Keep);
            var a = s.Add(BuildingType.Archer, 12, 7);
            a.Cooldown = 0;
            if (support) s.Add(BuildingType.Archer, 11, 7).Cooldown = 0;
            s.RebuildOccupancy();
            s.Running = true;
            s.StartWave();
            s.SpawnTimer = double.PositiveInfinity;
            s.Spawned = s.WaveConfig.Count;
            int i = s.Free[s.Free.Count - 1];
            s.Spawn();
            s.Units.X[i] = 12;
            s.Units.Z[i] = 1;
            for (int t = 0; t < 300 && s.Units.Active[i] != 0; t++) s.Tick(GameConfig.Tick);
            return (a.MaxHp - a.Hp, s.Units.Active[i] != 0, s.Time);
        }

        [Test]
        public void OrdinaryEnemyReachesALoneArcherButOverlappingArchersStopIt()
        {
            var solo = Duel(false);
            var supported = Duel(true);
            Assert.GreaterOrEqual(solo.damage, GameConfig.Monster.Damage);
            Assert.IsFalse(solo.alive);
            Assert.AreEqual(0, supported.damage);
            Assert.IsFalse(supported.alive);
            Assert.Less(supported.time, solo.time);
        }
    }

    /// <summary>웹 kingdom/tests/retaliation.test.js 포팅.</summary>
    [TestFixture]
    public class RetaliationTests
    {
        private static Kingdom Arena()
        {
            var s = Game(RandomSources.Constant(.5));
            s.Buildings.RemoveAll(b => b.Type != BuildingType.Keep);
            s.Territory = 10;
            s.Resources = new ResourceSet(10000, 10000, 10000);
            s.RebuildOccupancy();
            return s;
        }

        private static (Kingdom s, Building b, int i) Battle()
        {
            var s = Arena();
            var b = s.Add(BuildingType.Archer, 5, 5);
            s.RebuildOccupancy();
            s.Running = true;
            s.StartWave();
            s.SpawnTimer = double.PositiveInfinity;
            s.Spawned = s.WaveConfig.Count;
            int i = s.Free[s.Free.Count - 1];
            s.Spawn();
            s.Units.X[i] = 8;
            s.Units.Z[i] = 4;
            s.Units.Hp[i] = s.Units.MaxHp[i] = 10000;
            b.Cooldown = 100;
            return (s, b, i);
        }

        private static void Advance(Kingdom s, double seconds)
        {
            for (double t = 0; t < seconds; t += GameConfig.Tick)
            {
                s.Tick(GameConfig.Tick);
                s.Events.Clear();
            }
        }

        [Test]
        public void AllEntranceBordersAndMultiCellFootprintsRejectConstructionAtomically()
        {
            var s = Arena();
            var cases = new[] { (BuildingType.Archer, 2, 12), (BuildingType.Wall, 22, 12), (BuildingType.Archer, 12, 2), (BuildingType.Archer, 12, 22), (BuildingType.Mine, 21, 5), (BuildingType.Mine, 5, 21) };
            foreach (var (type, x, z) in cases)
            {
                var resources = s.Resources;
                var occupancy = OccupancyCopy(s);
                int count = s.Buildings.Count;
                StringAssert.Contains("진입로", s.Build(type, x, z).Error);
                Assert.AreEqual(resources, s.Resources);
                CollectionAssert.AreEqual(occupancy, OccupancyCopy(s));
                Assert.AreEqual(count, s.Buildings.Count);
            }
            foreach (var (x, z) in new[] { (3, 3), (21, 3), (3, 21), (21, 21) }) Assert.IsNotNull(s.Build(BuildingType.Wall, x, z).Building);
            Assert.IsNotNull(s.Build(BuildingType.Mine, 20, 5).Building);
        }

        [Test]
        public void FailedMovementPreservesBuildingIdentityGrowthResourcesAndOccupancy()
        {
            var s = Arena();
            var b = s.Build(BuildingType.Archer, 5, 5).Building;
            s.Upgrade(b.Id);
            var before = (b.X, b.Z, b.Rotation, b.Level, b.Hp, b.MaxHp, b.Rank);
            var cells = OccupancyCopy(s);
            var resources = s.Resources;
            StringAssert.Contains("진입로", s.Move(b.Id, 2, 5, 1).Error);
            Assert.AreEqual(before, (b.X, b.Z, b.Rotation, b.Level, b.Hp, b.MaxHp, b.Rank));
            CollectionAssert.AreEqual(cells, OccupancyCopy(s));
            Assert.AreEqual(resources, s.Resources);
        }

        [Test]
        public void LegacyBorderBuildingsSurviveV1V2LoadRepairUpgradeFusionAndFreeMoveOut()
        {
            var original = Arena();
            var a = original.Add(BuildingType.Archer, 2, 5);
            var m = original.Add(BuildingType.Archer, 3, 5);
            original.RebuildOccupancy();
            foreach (int version in new[] { 1, 2 })
            {
                var save = original.Serialize();
                save.saveVersion = version;
                var s = Load(save);
                var b = s.ById(a.Id);
                Assert.AreEqual(2, b.X);
                b.Hp = 10;
                Assert.IsNull(s.Repair(b.Id).Error);
                Assert.IsNull(s.Upgrade(b.Id).Error);
                Assert.IsNotNull(s.Fuse(b.Id, m.Id).Building);
                double hp = b.Hp;
                int rank = b.Rank, level = b.Level;
                var resources = s.Resources;
                Assert.IsNotNull(s.Move(b.Id, 5, 5, 0).Building);
                Assert.AreEqual(hp, b.Hp);
                Assert.AreEqual(rank, b.Rank);
                Assert.AreEqual(level, b.Level);
                Assert.AreEqual(resources, s.Resources);
                StringAssert.Contains("진입로", s.Move(b.Id, 2, 5, 0).Error);
            }
        }

        [Test]
        public void ActualTowerHitProvokesOrdinaryEnemyAndItReachesAndDamagesTheSideTower()
        {
            var (s, b, i) = Battle();
            b.Cooldown = 0;
            s.Tick(GameConfig.Tick);
            Assert.AreEqual(b.Id, s.Units.RetaliateTarget[i]);
            b.Cooldown = 100;
            Advance(s, 5);
            Assert.Less(b.Hp, b.MaxHp);
            Assert.AreEqual(s.Keep.MaxHp, s.Keep.Hp);
            Assert.AreEqual(0, s.Occupancy[JsMath.RoundToInt(s.Units.Z[i]) * GameConfig.Size + JsMath.RoundToInt(s.Units.X[i])]);
        }

        [Test]
        public void AttackerLockCannotBeRefreshedOrSwitchedTimeoutAndCooldownResumeKeepAdvance()
        {
            var (s, b, i) = Battle();
            var other = s.Add(BuildingType.Cannon, 7, 5);
            other.Cooldown = 100;
            s.RebuildOccupancy();
            s.DamageUnit(i, 1, b.Id);
            double until = s.Units.RetaliateUntil[i];
            s.Time = 2;
            s.DamageUnit(i, 1, other.Id);
            s.DamageUnit(i, 1, b.Id);
            Assert.AreEqual(b.Id, s.Units.RetaliateTarget[i]);
            Assert.AreEqual(until, s.Units.RetaliateUntil[i]);
            s.Time = until;
            s.Tick(GameConfig.Tick);
            Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
            s.DamageUnit(i, 1, b.Id);
            Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
            s.Time = s.Units.RetaliateReadyAt[i];
            s.DamageUnit(i, 1, other.Id);
            Assert.AreEqual(other.Id, s.Units.RetaliateTarget[i]);
        }

        [Test]
        public void SealedOrDestroyedTargetAbandonsRetaliationWithoutCrossingBuildings()
        {
            var (s, b, i) = Battle();
            foreach (var (x, z) in new[] { (4, 5), (6, 5), (5, 4), (5, 6) }) s.Add(BuildingType.Wall, x, z);
            s.RebuildOccupancy();
            s.DamageUnit(i, 1, b.Id);
            s.Tick(GameConfig.Tick);
            Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
            for (int tick = 0; tick < 180; tick++)
            {
                s.Tick(GameConfig.Tick);
                Assert.AreEqual(0, s.Occupancy[JsMath.RoundToInt(s.Units.Z[i]) * GameConfig.Size + JsMath.RoundToInt(s.Units.X[i])]);
            }
            var other = Battle();
            other.s.DamageUnit(other.i, 1, other.b.Id);
            other.s.DamageBuilding(other.b, other.b.Hp);
            other.s.Tick(GameConfig.Tick);
            Assert.AreEqual(0, other.s.Units.RetaliateTarget[other.i]);
        }

        [Test]
        public void SkillsBarracksDistantHitsAndSpecialRolesDoNotProvokeRecycledSlotsReset()
        {
            var (s, b, i) = Battle();
            s.DamageUnit(i, 1);
            Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
            var barracks = s.Add(BuildingType.Barracks, 7, 6);
            s.RebuildOccupancy();
            s.DamageUnit(i, 1, barracks.Id);
            Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
            s.Units.X[i] = 20;
            s.DamageUnit(i, 1, b.Id);
            Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
            s.Units.X[i] = 8;
            foreach (var role in new[] { s.Units.Boss, s.Units.Siege, s.Units.Ranged })
            {
                role[i] = 1;
                s.DamageUnit(i, 1, b.Id);
                Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
                role[i] = 0;
            }
            s.DamageUnit(i, 1, b.Id);
            Assert.AreEqual(b.Id, s.Units.RetaliateTarget[i]);
            s.DamageUnit(i, 100000);
            s.Spawn();
            Assert.AreEqual(0, s.Units.RetaliateTarget[i]);
            Assert.AreEqual(0, s.Units.RetaliateUntil[i]);
            Assert.AreEqual(0, s.Units.RetaliateReadyAt[i]);
        }

        [Test]
        public void SharedFieldsReuseOccupancyRevisionsEnforceRebuildBudgetAndNeverUseStaleRoutes()
        {
            var routes = new RetaliationRoutes(25, GameConfig.Retaliation);
            var occupancy = new int[625];
            occupancy[130] = 1;
            occupancy[140] = 2;
            routes.BeginTick();
            var route = routes.Get(1, 5, 5, 1, occupancy, 1);
            for (int i = 0; i < 2000; i++) Assert.AreSame(route, routes.Get(1, 5, 5, 1, occupancy, 1));
            Assert.AreEqual(1, routes.BuildCount);
            routes.Get(2, 15, 5, 1, occupancy, 1);
            occupancy[129] = 3;
            Assert.IsNull(routes.Get(1, 5, 5, 1, occupancy, 2));
            routes.BeginTick();
            var fresh = routes.Get(1, 5, 5, 1, occupancy, 2);
            Assert.AreEqual(-1, fresh.Distance[129]);
            Assert.AreEqual(3, routes.BuildCount);
        }
    }

    /// <summary>웹 kingdom/tests/enemy-attacks.test.js 포팅.</summary>
    [TestFixture]
    public class EnemyAttackTests
    {
        private static (Kingdom s, Building b, int i) Arena(BuildingType type = BuildingType.Wall, bool siege = false, bool boss = false)
        {
            var s = Game(RandomSources.Constant(.5));
            s.Buildings.RemoveAll(v => v.Type != BuildingType.Keep);
            var b = type == BuildingType.Keep ? s.Keep : s.Add(type, 12, 8);
            s.RebuildOccupancy();
            s.UpdateField();
            s.Running = true;
            s.Auto = false;
            s.StartWave();
            s.SpawnTimer = double.PositiveInfinity;
            s.Spawned = s.WaveConfig.Count;
            s.Spawn(boss, siege);
            int i = FirstActive(s);
            s.Units.X[i] = b.X;
            s.Units.Z[i] = b.Z - 1;
            // 경로가 빈틈을 선호하더라도 접촉면을 강제한다.
            s.Directions[(b.Z - 1) * GameConfig.Size + b.X] = b.Z * GameConfig.Size + b.X;
            return (s, b, i);
        }

        [Test]
        public void OrdinaryEnemyStopsFacesAndStrikesABuildingAtItsAttackCadence()
        {
            var (s, b, i) = Arena();
            var u = s.Units;
            double hp = b.Hp, z = u.Z[i];
            s.Tick(GameConfig.Tick);
            Assert.AreEqual(GameConfig.Monster.Damage, hp - b.Hp);
            Assert.AreEqual(1, u.Attacking[i]);
            Assert.AreEqual(z, u.Z[i]);
            Assert.AreEqual(0, u.Facing[i]);
            Assert.Less(Math.Abs(u.LastAttack[i] - s.Time), 1e-6);
            Assert.AreEqual(s.Time, b.LastHit);
            for (int n = 0; n < 28; n++) s.Tick(GameConfig.Tick);
            Assert.AreEqual(GameConfig.Monster.Damage, hp - b.Hp);
            for (int n = 0; n < 4; n++) s.Tick(GameConfig.Tick);
            Assert.AreEqual(2 * GameConfig.Monster.Damage, hp - b.Hp);
        }

        [Test]
        public void SiegeWallBonusIsRestrictedToWallsBossKeepsItsOriginalDamage()
        {
            var cases = new[] { (BuildingType.Wall, true, false, 6.0), (BuildingType.Archer, true, false, 2), (BuildingType.Keep, true, false, 2), (BuildingType.Wall, false, true, 7) };
            foreach (var (type, siege, boss, mult) in cases)
            {
                var (s, b, i) = Arena(type, siege, boss);
                double hp = b.Hp;
                s.Tick(GameConfig.Tick);
                Assert.AreEqual(GameConfig.Monster.Damage * mult, hp - b.Hp);
                Assert.Less(Math.Abs(s.Units.Attack[i] - (siege ? GameConfig.SiegeMonster.AttackInterval : GameConfig.Monster.AttackInterval)), 1e-6);
            }
        }

        [Test]
        public void SiegeMovesSlowlyHasExtraHealthAndRemainsAffectedByFrost()
        {
            (double distance, double hp) Sample(bool siege, bool slow)
            {
                var (s, _, i) = Arena(BuildingType.Wall, siege);
                s.Units.X[i] = 12;
                s.Units.Z[i] = 2;
                if (slow)
                {
                    s.Units.Slow[i] = 2;
                    s.Units.SlowFactor[i] = .18;
                }
                double x = s.Units.X[i], z = s.Units.Z[i];
                s.Tick(GameConfig.Tick);
                return (JsMath.Hypot(s.Units.X[i] - x, s.Units.Z[i] - z), s.Units.MaxHp[i]);
            }
            var normal = Sample(false, false);
            var siegeSample = Sample(true, false);
            var slowed = Sample(true, true);
            Assert.Less(Math.Abs(siegeSample.distance / normal.distance - GameConfig.SpecialMonsterBase.Speed * .6 / GameConfig.Monster.Speed), .001);
            Assert.Less(Math.Abs(slowed.distance / siegeSample.distance - .18), .001);
            Assert.AreEqual(GameConfig.SpecialMonsterBase.Hp * 3, siegeSample.hp);
        }

        [Test]
        public void AllTwentyWavesReplaceExactlyTheAnnouncedCountBossesAreSeparate()
        {
            for (int wave = 1; wave <= GameConfig.MaxWaves; wave++)
            {
                var s = Game(RandomSources.Constant(.5));
                s.Wave = wave;
                s.Running = true;
                s.StartWave();
                int siege = 0, boss = 0, ordinary = 0;
                s.SpawnHook = (b, g, r, lane, front) =>
                {
                    if (b) boss++;
                    else if (g) siege++;
                    else ordinary++;
                    return s.SpawnCore(b, g, r, lane, front);
                };
                // 이동·공격·사망 없이 실제 출현 일정만 기록한다.
                for (int n = 0; n < 4000 && s.Spawned < s.WaveConfig.Count + (s.WaveConfig.Boss ? 1 : 0); n++)
                {
                    s.Tick(GameConfig.Tick);
                    Array.Clear(s.Units.Active, 0, s.Units.Active.Length);
                    s.Alive = 0;
                    s.Free = Enumerable.Range(0, GameConfig.Capacity).Select(k => GameConfig.Capacity - 1 - k).ToList();
                    s.Events.Clear();
                }
                Assert.AreEqual(s.WaveConfig.SiegeCount, siege);
                Assert.AreEqual(s.WaveConfig.Boss ? 1 : 0, boss);
                Assert.AreEqual(s.WaveConfig.Count, ordinary + siege);
                if (wave < 3) Assert.AreEqual(0, siege);
            }
        }

        [Test]
        public void SlotReuseResetsAttackPresentationAndSiegeIdentityRewardSettlesOnce()
        {
            var (s, b, i) = Arena(BuildingType.Wall, true);
            s.Tick(GameConfig.Tick);
            double gold = s.Resources.Gold;
            uint generation = s.Units.Generation[i];
            s.DamageUnit(i, 1e6);
            s.DamageUnit(i, 1e6);
            Assert.AreEqual(gold + GameConfig.Monster.Gold * 3, s.Resources.Gold);
            s.Spawn();
            Assert.AreEqual(generation + 1, s.Units.Generation[i]);
            Assert.AreEqual(0, s.Units.Siege[i]);
            Assert.AreEqual(0, s.Units.Attacking[i]);
            Assert.Less(s.Units.LastAttack[i], 0);
            Assert.AreEqual(0, s.Units.Attack[i]);
            var restored = Load(s.Serialize());
            Assert.AreEqual(b.Hp, restored.ById(b.Id).Hp);
            Assert.IsNull(restored.ById(b.Id).LastHit);
        }

        [Test]
        public void SiegeBreaksASealedWallThenAdvancesWithoutEnteringALiveFootprint()
        {
            var s = Game(RandomSources.Constant(.5));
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
            s.Running = true;
            s.StartWave();
            s.SpawnTimer = double.PositiveInfinity;
            s.Spawned = s.WaveConfig.Count;
            s.Spawn(false, true);
            int i = FirstActive(s);
            s.Units.X[i] = 12;
            s.Units.Z[i] = 8;
            for (int n = 0; n < 900; n++)
            {
                s.Tick(GameConfig.Tick);
                Assert.AreEqual(0, s.Occupancy[JsMath.RoundToInt(s.Units.Z[i]) * GameConfig.Size + JsMath.RoundToInt(s.Units.X[i])]);
            }
            Assert.IsTrue(s.Buildings.Any(b => b.Type == BuildingType.Wall && b.Hp == 0));
            Assert.Greater(s.Units.Z[i], 9.5);
            Assert.Less(s.Keep.Hp, s.Keep.MaxHp);
        }

        [Test]
        public void DestroyedStructuresStopTakingDamageRepairsClearCriticalHealthCondition()
        {
            var (s, b, _) = Arena();
            s.DamageBuilding(b, 1e6);
            int count = CountEvents(s, SimEventType.Ruin);
            s.Tick(GameConfig.Tick);
            s.DamageBuilding(b, 15);
            Assert.AreEqual(count, CountEvents(s, SimEventType.Ruin));
            Assert.AreEqual(0, b.Hp);
            StringAssert.Contains("준비", s.Repair(b.Id).Error);
            s.Finish(false);
            s.Continue();
            Assert.IsNull(s.Repair(b.Id).Error);
            Assert.AreEqual(b.MaxHp, b.Hp);
            Assert.AreEqual(b.Id, s.Occupancy[b.Z * GameConfig.Size + b.X]);
        }
    }
}
