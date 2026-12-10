using System;
using System.Linq;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    [TestFixture]
    public class EnemyRosterTests
    {
        private static Kingdom Arena()
        {
            var s=Game(()=>.5,false);s.Buildings.RemoveAll(b=>b.Type!=BuildingType.Keep);s.RebuildOccupancy();s.Running=true;s.StartWave();s.Spawned=s.WaveSpawns.Count;s.SpawnTimer=double.PositiveInfinity;return s;
        }
        private static int Spawn( Kingdom s, byte role, double x=3, double z=3)
        {
            int i=s.Free[s.Free.Count-1];Assert.IsTrue(s.Spawn(false,false,false,12,Front.North,role));s.Units.X[i]=x;s.Units.Z[i]=z;return i;
        }
        private static void Tick(Kingdom s,int count){for(int n=0;n<count;n++)s.Tick(GameConfig.Tick);}
        [Test] public void WaveRolesKeepTotalsAndDisjointQuotas()
        {
            foreach(var w in GameConfig.Waves){var plan=WaveSpawns.Plan(w,()=>.5);Assert.AreEqual(w.Count+(w.Boss?1:0),plan.Count);for(int role=1;role<=4;role++)Assert.AreEqual(w.Roles[role],plan.Count(p=>p.Role==role));Assert.IsTrue(plan.Where(p=>p.Role!=0).All(p=>!p.Siege&&!p.Ranged&&!p.Boss));}
        }
        [Test] public void CampaignTeachesRolesBeforeSplitFrontsAndRelaxesAfterBosses()
        {
            var waves=GameConfig.Waves;
            foreach(int role in new[] {1,2,3,4})
            {
                int i=Array.FindIndex(waves,w=>w.Roles[role]>0);
                Assert.AreEqual(1,waves[i].Fronts.Length);Assert.IsFalse(waves[i].Boss);
                Assert.AreEqual(waves[i-1].Fronts[0],waves[i].Fronts[0]);
                Assert.LessOrEqual(waves[i].Roles[role],2);
            }
            Assert.IsTrue(Array.FindIndex(waves,w=>w.Fronts.Length==2)>Array.FindIndex(waves,w=>w.Roles[4]>0));
            foreach(int i in new[] {5,10,15})
            {
                Assert.IsTrue(waves[i].GroupGap>waves[i-1].GroupGap);
                Assert.IsTrue(waves[i].SiegeCount<waves[i-1].SiegeCount);
                Assert.AreEqual(1,waves[i].Fronts.Length);
            }
        }
        [Test] public void ShamanWindupCapsTargetsAndPreventsStacking()
        {
            var s=Arena();var u=s.Units;int h=Spawn(s,1);u.SpecialCooldown[h]=0;
            var allies=Enumerable.Range(0,6).Select(n=>Spawn(s,0,3+n*.1,3.5)).ToArray();foreach(int i in allies)u.Hp[i]=20;
            int other=Spawn(s,1,3,4);u.Hp[other]=10;u.SpecialCooldown[other]=100;
            // Freeze locomotion without disabling casts, so all six targets stay in the test area.
            foreach(int i in allies){u.Slow[i]=10;u.SlowFactor[i]=0;}
            s.Tick(GameConfig.Tick);Assert.IsTrue(u.Cast[h]>0);Assert.IsTrue(allies.All(i=>u.Hp[i]==20));
            Tick(s,28);Assert.AreEqual(4,allies.Count(i=>u.Hp[i]>20));Assert.AreEqual(10,u.Hp[other]);Assert.IsTrue(allies.All(i=>u.Hp[i]<=38));
            var hp=allies.Select(i=>u.Hp[i]).ToArray();u.SpecialCooldown[other]=0;Tick(s,29);
            for(int n=0;n<allies.Length;n++)if(hp[n]>20)Assert.AreEqual(hp[n],u.Hp[allies[n]]);
        }
        [Test] public void DeadShamanCannotCompleteHeal()
        {
            var s=Arena();int h=Spawn(s,1),i=Spawn(s,0,3,3.5);s.Units.Hp[i]=40;s.Units.Cast[h]=.5;s.DamageUnit(h,999);Tick(s,25);Assert.AreEqual(40,s.Units.Hp[i]);
        }
        [Test] public void WolfTelegraphsAndSlows()
        {
            double Run(bool slow){var s=Arena();int i=Spawn(s,2);var u=s.Units;u.SpecialCooldown[i]=0;s.Tick(GameConfig.Tick);Assert.IsTrue(u.Cast[i]>0);double x=u.X[i],z=u.Z[i];Tick(s,24);Assert.AreEqual(x,u.X[i]);Assert.AreEqual(z,u.Z[i]);u.Slow[i]=slow?10:0;u.SlowFactor[i]=.45;Tick(s,24);return JsMath.Hypot(u.X[i]-x,u.Z[i]-z);}
            double fast=Run(false),slowed=Run(true);Assert.IsTrue(fast>2.9);Assert.IsTrue(slowed>1.2&&slowed<fast*.5);
        }
        [Test] public void WolfCannotCrossWallAndStunCancelsCast()
        {
            var s=Arena();int i=Spawn(s,2);var u=s.Units;s.Add(BuildingType.Wall,4,3);s.RebuildOccupancy();u.Charge[i]=.75;u.ChargeX[i]=1;s.Tick(.7);Assert.AreEqual(3,u.X[i]);Assert.AreEqual(0,u.Charge[i]);u.Cast[i]=.5;u.Stun[i]=1;s.Tick(GameConfig.Tick);Assert.AreEqual(0,u.Cast[i]);
        }
        [Test] public void InfantryBlocksChargingWolf()
        {
            var s=Arena();s.Add(BuildingType.Barracks,3,5);s.RebuildOccupancy();s.Infantry.Preparation();int i=Spawn(s,2,3,4);s.Units.Charge[i]=.75;s.Units.ChargeZ[i]=1;Tick(s,15);Assert.AreEqual(0,s.Units.Charge[i]);Assert.IsTrue(s.Units.Z[i]<5);
        }
        [Test] public void ShieldUsesAttackDirectionAndAreaBypasses()
        {
            var s=Arena();int i=Spawn(s,3);var u=s.Units;u.Facing[i]=0;u.Hp[i]=100;s.DamageUnit(i,10,0,3,5);Assert.AreEqual(96.5,u.Hp[i]);s.DamageUnit(i,10,0,5,3);Assert.AreEqual(86.5,u.Hp[i]);s.DamageUnit(i,10,0,3,1);Assert.AreEqual(76.5,u.Hp[i]);s.DamageUnit(i,10);Assert.AreEqual(66.5,u.Hp[i]);
        }
        [Test] public void SlimeSplitsAfterDamageAndPaysOnlyOnce()
        {
            var s=Arena();int i=Spawn(s,4);var u=s.Units;uint gen=u.Generation[i];double gold=s.Resources.Gold;s.DamageUnit(i,999);s.DamageUnit(i,999);Assert.AreEqual(2,s.PendingSplits);Assert.AreEqual(0,s.Alive);Assert.AreEqual(gold+8,s.Resources.Gold);s.Tick(GameConfig.Tick);Assert.AreEqual(GameState.Battle,s.State);Assert.AreEqual(2,s.Alive);Assert.IsTrue(u.Generation[i]>gen);Assert.AreEqual(5,u.Role[i]);Assert.AreEqual(33.75,u.MaxHp[i]);
            gold=s.Resources.Gold;for(int j=0;j<GameConfig.Capacity;j++)if(u.Active[j]!=0)s.DamageUnit(j,999);Assert.AreEqual(gold,s.Resources.Gold);Assert.AreEqual(0,s.PendingSplits);s.Tick(GameConfig.Tick);Assert.IsTrue(s.Result.Win);
        }
        [Test] public void PoolSaturationDefersChildrenSafely()
        {
            var s=Arena();int i=Spawn(s,4);while(s.Free.Count>0)Spawn(s,0);s.DamageUnit(i,999);s.FlushSplits();Assert.AreEqual(GameConfig.Capacity,s.Alive);Assert.AreEqual(1,s.PendingSplits);Assert.AreEqual(5,s.Units.Role[i]);s.DamageUnit(1,999);s.FlushSplits();Assert.AreEqual(0,s.PendingSplits);Assert.AreEqual(GameConfig.Capacity,s.Alive);
        }
        [Test] public void MeteorDoesNotHitChildrenFromSameAttackAndRetryClearsQueue()
        {
            var s=Arena();Spawn(s,4);s.IndexUnits();s.Skill(KingdomSkill.Meteor,3,3);Assert.AreEqual(0,s.Alive);Assert.AreEqual(2,s.PendingSplits);s.FlushSplits();Assert.AreEqual(2,s.Alive);foreach(int i in Enumerable.Range(0,GameConfig.Capacity).Where(i=>s.Units.Active[i]!=0))Assert.AreEqual(s.Units.MaxHp[i],s.Units.Hp[i]);int p=Spawn(s,4,4,4);s.DamageUnit(p,999);s.Finish(false);s.Continue();Assert.AreEqual(0,s.PendingSplits);
        }
        [Test] public void ReusedSlotClearsRoleChargeAndHeal()
        {
            var s=Arena();int i=Spawn(s,2);var u=s.Units;u.Cast[i]=1;u.Charge[i]=1;u.HealedAt[i]=0;s.DamageUnit(i,999);int j=Spawn(s,0);Assert.AreEqual(i,j);Assert.AreEqual(0,u.Role[j]);Assert.AreEqual(0,u.Cast[j]);Assert.AreEqual(0,u.Charge[j]);Assert.AreEqual(-100,u.HealedAt[j]);
        }
    }
}
