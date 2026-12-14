using System;
using System.Linq;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    [TestFixture] public class BossPatternTests
    {
        private static Kingdom Arena(int wave,out int i,out Building wall)
        {
            var s=Game(()=>.5,false);s.Wave=wave;s.Buildings.RemoveAll(b=>b.Type!=BuildingType.Keep);
            wall=s.Add(BuildingType.Wall,12,8);s.RebuildOccupancy();s.Running=true;s.Auto=false;s.StartWave();
            s.Spawned=s.WaveSpawns.Count;s.SpawnTimer=double.PositiveInfinity;i=s.Free[s.Free.Count-1];s.Spawn(true);
            s.Units.X[i]=12;s.Units.Z[i]=7;s.Units.SpecialCooldown[i]=0;return s;
        }
        private static void Tick(Kingdom s,int count){for(int n=0;n<count;n++)s.Tick(GameConfig.Tick);}
        [Test] public void EveryWaveHasDistinctTelegraphsAndResetsReusedSlots()
        {
            foreach(int wave in new[]{5,10,15,20})
            {
                var s=Arena(wave,out int i,out var wall);Assert.AreEqual(wave/5,s.Units.BossKind[i]);
                Assert.IsTrue(s.StartBossAttack(i,12,8,wall.Id));Assert.AreEqual(new[]{1,3,2,5}[wave/5-1],s.BossZoneCount(i,true));
                s.DamageUnit(i,1e6);s.Spawn();Assert.AreEqual(0,s.Units.BossKind[i]);Assert.AreEqual(0,s.Units.BossStage[i]);Assert.AreEqual(0,s.Units.BossTargets[i]);Assert.AreEqual(0,s.Units.BossX2[i]);Assert.AreEqual(0,s.Units.BossDX[i]);Assert.AreEqual(0,s.Units.Cast[i]);
            }
        }
        [Test] public void WaveTenAdvancesThreeImpactsAndLeavesSidePositionSafe()
        {
            var s=Arena(10,out int i,out var wall);var side=s.Add(BuildingType.Wall,15,8);s.RebuildOccupancy();s.StartBossAttack(i,12,8,wall.Id);
            Tick(s,47);Assert.AreEqual(wall.MaxHp,wall.Hp);Tick(s,45);var hits=s.Events.Where(e=>e.Type==SimEventType.Slam).ToArray();
            Assert.AreEqual(3,hits.Length);Assert.IsTrue(Math.Abs(hits[1].Z-hits[0].Z-1.8)<1e-6);Assert.IsTrue(Math.Abs(hits[2].Z-hits[1].Z-1.8)<1e-6);Assert.AreEqual(side.MaxHp,side.Hp);Assert.IsTrue(s.Units.SpecialCooldown[i]>0);
        }
        [Test] public void TwinBombardmentHitsOverlappingTargetsOnlyOnce()
        {
            var s=Arena(15,out int i,out var wall);var tower=s.Add(BuildingType.Archer,13,8);tower.Cooldown=100;s.RebuildOccupancy();s.StartBossAttack(i,12,8,wall.Id);
            Assert.AreEqual(13,s.BossZoneX(i,1));Tick(s,59);Assert.AreEqual(wall.MaxHp,wall.Hp);Tick(s,2);
            Assert.AreEqual(150,wall.MaxHp-wall.Hp);Assert.AreEqual(150,tower.MaxHp-tower.Hp);Assert.AreEqual(2,s.Events.Count(e=>e.Type==SimEventType.Slam));
        }
        [Test] public void FinalBossChangesCrossToDiagonalsAndDoesNotMultiplyKeepDamage()
        {
            var s=Arena(20,out int i,out var wall);s.StartBossAttack(i,12,12,s.Keep.Id);Assert.AreEqual(14.3,s.BossZoneX(i,1));Assert.AreEqual(12,s.BossZoneZ(i,1));
            Tick(s,59);Assert.AreEqual(s.Keep.MaxHp,s.Keep.Hp);Tick(s,2);Assert.AreEqual(100,s.Keep.MaxHp-s.Keep.Hp);Assert.AreEqual(1,s.Units.BossStage[i]);Assert.IsTrue(s.BossZoneX(i,1)>12&&s.BossZoneZ(i,1)>12);
            Tick(s,36);Assert.AreEqual(200,s.Keep.MaxHp-s.Keep.Hp);Assert.AreEqual(10,s.Events.Count(e=>e.Type==SimEventType.Slam));
        }
        [Test] public void DeathAndStunCancelFollowupBeats()
        {
            foreach(int wave in new[]{10,20})foreach(bool kill in new[]{false,true})
            {
                var s=Arena(wave,out int i,out var wall);s.StartBossAttack(i,12,8,wall.Id);Tick(s,(int)Math.Ceiling(s.BossDefinition(i).Windup/GameConfig.Tick)+1);
                int hits=s.Events.Count(e=>e.Type==SimEventType.Slam);if(kill)s.DamageUnit(i,1e6);else s.Units.Stun[i]=4;Tick(s,50);
                Assert.AreEqual(hits,s.Events.Count(e=>e.Type==SimEventType.Slam));
            }
        }
    }
}
