using System.Linq;
using DefenceWeb.Presentation;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    /// <summary>웹 kingdom/tests/damage-feedback.test.js·combat-effects.test.js의 화면 무관 부분.</summary>
    [TestFixture]
    public class DamageFeedbackTests
    {
        private static (Kingdom s, int i) Enemy()
        {
            var s = Game();
            s.Spawn();
            int i = FirstActive(s);
            s.Units.Hp[i] = s.Units.MaxHp[i] = 100;
            return (s, i);
        }

        [Test]
        public void DamageFeedRecordsActualLossIncludingLethalHitsOnceAndIsNotSaved()
        {
            var (s, i) = Enemy();
            s.DamageUnit(i, 20);
            s.DamageUnit(i, 999);
            s.DamageUnit(i, 99);
            Assert.AreEqual(2, s.DamageFeed.Count);
            Assert.AreEqual(20, s.DamageFeed.Items[0].Amount);
            Assert.AreEqual(80, s.DamageFeed.Items[1].Amount);
            Assert.AreEqual(0, s.DamageFeed.Items[1].Hp);
            Assert.AreEqual(1, s.Kills);
        }

        [Test]
        public void DamageNumbersMergePerEnemyWithinAFixedWindowThenCreateANewTotal()
        {
            var (s, i) = Enemy();
            var m = new DamageFeedback();
            s.DamageUnit(i, 10);
            m.Update(s, 0);
            s.Time = .1;
            s.DamageUnit(i, 15);
            m.Update(s, .1);
            Assert.AreEqual(1, m.ActiveNumbers);
            Assert.AreEqual(25, m.Numbers.First(n => n.Active).Amount);
            s.Time = .18;
            s.DamageUnit(i, 5);
            m.Update(s, .18);
            Assert.AreEqual(2, m.ActiveNumbers);
            m.Update(s, 2);
            Assert.AreEqual(0, m.ActiveNumbers);
        }

        [Test]
        public void HealthTrailCatchesUpInPointThreeSecondsAndBarsDisappearWithoutNewHits()
        {
            var (s, i) = Enemy();
            var m = new DamageFeedback();
            s.DamageUnit(i, 25);
            m.Update(s, 0);
            var b = m.Bars.First(v => v.Active);
            Assert.AreEqual(.75, b.Ratio);
            Assert.AreEqual(1, DamageFeedback.TrailRatio(b, 0));
            Assert.AreEqual(.875, DamageFeedback.TrailRatio(b, .15), 1e-12);
            Assert.AreEqual(.75, DamageFeedback.TrailRatio(b, .3));
            s.Time = .15;
            s.DamageUnit(i, 25);
            m.Update(s, .15);
            Assert.AreEqual(.875, b.TrailFrom, 1e-12);
            Assert.AreEqual(.5, b.Ratio);
            m.Update(s, 3);
            Assert.AreEqual(0, m.ActiveBars);
        }

        [Test]
        public void DeathAndImmediateSlotReuseCannotTransferBarsOrMergeDamageToANewEnemy()
        {
            var (s, i) = Enemy();
            var m = new DamageFeedback();
            uint oldGeneration = s.Units.Generation[i];
            s.DamageUnit(i, 100);
            s.Spawn();
            Assert.AreEqual(1, s.Units.Active[i]);
            s.DamageUnit(i, 1);
            m.Update(s, 0);
            var numbers = m.Numbers.Where(n => n.Active).ToList();
            Assert.AreEqual(2, numbers.Count);
            Assert.IsTrue(numbers.Any(n => n.Generation == oldGeneration && n.Amount == 100));
            Assert.IsTrue(m.Bars.Where(b => b.Active).All(b => b.Generation == s.Units.Generation[i]));
            s.DamageUnit(i, 9999);
            m.Update(s, .1);
            Assert.AreEqual(0, m.ActiveBars);
        }

        [Test]
        public void NumberToggleClearsExistingLabelsDrainsMutedHitsAndKeepsHealthFeedback()
        {
            var (s, i) = Enemy();
            var m = new DamageFeedback();
            s.DamageUnit(i, 10);
            m.Update(s, 0);
            m.SetNumbersEnabled(false);
            Assert.AreEqual(0, m.ActiveNumbers);
            s.DamageUnit(i, 10);
            m.Update(s, .1);
            Assert.AreEqual(0, s.DamageFeed.Count);
            Assert.AreEqual(1, m.ActiveBars);
            Assert.AreEqual(0, m.ActiveNumbers);
            m.SetNumbersEnabled(true);
            m.Update(s, .2);
            Assert.AreEqual(0, m.ActiveNumbers);
            s.Time = .3;
            s.DamageUnit(i, 10);
            m.Update(s, .3);
            Assert.AreEqual(10, m.Numbers.First(n => n.Active).Amount);
        }

        [Test]
        public void MassAreaDamageAndUndrainedFeedStayBoundedWithoutChangingBattleResults()
        {
            var a = new BattleFixture(BattleFixture.Scenario.Splash, 42);
            var b = new BattleFixture(BattleFixture.Scenario.Splash, 42);
            var m = new DamageFeedback();
            for (int i = 0; i < 500; i++)
            {
                a.Sim.DamageUnit(i, 1);
                b.Sim.DamageUnit(i, 1);
            }
            m.Update(a.Sim, 0);
            Assert.AreEqual(DamageFeedback.BarCapacity, m.ActiveBars);
            Assert.AreEqual(DamageFeedback.NumberCapacity, m.ActiveNumbers);
            Assert.AreEqual(500 - DamageFeedback.NumberCapacity, m.OmittedNumbers);
            for (int tick = 0; tick < 300; tick++)
            {
                a.Tick();
                b.Tick();
                a.Sim.Events.Clear();
                b.Sim.Events.Clear();
                if (tick % 2 == 0) m.Update(a.Sim, tick * GameConfig.Tick);
            }
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                Assert.AreEqual(b.Sim.Units.Active[i], a.Sim.Units.Active[i]);
                Assert.AreEqual(b.Sim.Units.X[i], a.Sim.Units.X[i]);
                Assert.AreEqual(b.Sim.Units.Hp[i], a.Sim.Units.Hp[i]);
            }
            Assert.AreEqual(b.Sim.Resources, a.Sim.Resources);
            Assert.AreEqual(b.Sim.Kills, a.Sim.Kills);
            var feed = new DamageFeed(2);
            for (int j = 0; j < 5; j++) feed.Record(a.Sim.Units, 0, 1, 10, 0);
            Assert.AreEqual(2, feed.Count);
            Assert.AreEqual(3, feed.Dropped);
            m.Clear();
            Assert.AreEqual(0, m.ActiveBars);
            Assert.AreEqual(0, m.ActiveNumbers);
        }

        [Test]
        public void HitFlashFadesAndCannonRecoilReturnsToRest()
        {
            Assert.AreEqual(1, CombatTiming.HitStrength(1, 1));
            Assert.AreEqual(.5, CombatTiming.HitStrength(1.09, 1), 1e-9);
            Assert.AreEqual(0, CombatTiming.HitStrength(1.2, 1));
            Assert.AreEqual(0, CombatTiming.RecoilDistance(-.01));
            Assert.AreEqual(.22 * (1 - .045 / CombatTiming.RecoilSeconds), CombatTiming.RecoilDistance(.045), 1e-9);
            Assert.AreEqual(0, CombatTiming.RecoilDistance(CombatTiming.RecoilSeconds));
        }
    }
}
