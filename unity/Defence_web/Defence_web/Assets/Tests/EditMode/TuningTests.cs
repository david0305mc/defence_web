using System;
using DefenceWeb.Presentation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;

namespace DefenceWeb.Tests
{
    [TestFixture]
    public class TuningTests
    {
        [Test] public void CustomRecoveryAndTurnSpeedChangeOnlyThePose()
        {
            var s = Game(); var h = s.Hero;
            h.Facing = 0; h.AttackFacing = 0; h.LastAttack = 10; h.AttackWindup = .2;
            var options = new HeroMotionTuning { RecoverySeconds = .6, TurnRadiansPerSecond = 2 };
            var pose = new HeroPose(options); pose.Update(h, 10, 0); h.Facing = Math.PI;
            var before = Snapshot(s);
            pose.Update(h, 10.7, .05); Assert.AreEqual(0, pose.Facing, 1e-9);
            pose.Update(h, 10.9, .05); Assert.IsTrue(pose.Facing > 0 && pose.Facing <= .1);
            Assert.AreEqual(before, Snapshot(s));
        }
        [Test] public void CustomFeedbackLifetimesExpireIndependently()
        {
            var s = Game(); s.Spawn(); int i = FirstActive(s); s.Units.Hp[i] = s.Units.MaxHp[i] = 100;
            var model = new DamageFeedback(new FeedbackTuning { BarSeconds = 4, NumberSeconds = .2 });
            s.DamageUnit(i, 10); model.Update(s, 0);
            model.Update(s, .3); Assert.AreEqual(0, model.ActiveNumbers); Assert.AreEqual(1, model.ActiveBars);
            model.Update(s, 3); Assert.AreEqual(1, model.ActiveBars);
            model.Update(s, 4.1); Assert.AreEqual(0, model.ActiveBars);
        }
        [Test] public void CustomIntroUsesSameDurationForProgressShotsAndSkip()
        {
            var f = new SessionFlow { IntroSeconds = 6 };
            f.Advance(3); Assert.AreEqual(.5, f.IntroProgress); Assert.AreEqual(1, f.Shot);
            f.SetBackground(true); f.Advance(10); Assert.AreEqual(3, f.IntroElapsed);
            f.Skip(); f.Begin(); Assert.IsTrue(f.IntroComplete); Assert.IsTrue(f.Started);
            Assert.AreEqual(6, f.IntroElapsed);
            f.IntroSeconds = 20; Assert.IsTrue(f.IntroComplete); Assert.AreEqual(1, f.IntroProgress);
        }
        [Test] public void InvalidTuningCannotIntroduceNonFiniteMotionOrZeroDurations()
        {
            var hero = new HeroMotionTuning { RecoverySeconds = 0, TurnRadiansPerSecond = double.NaN, Scale = double.PositiveInfinity };
            hero.Validate(); Assert.IsTrue(hero.RecoverySeconds > 0); Assert.AreEqual(7, hero.TurnRadiansPerSecond); Assert.AreEqual(1.45, hero.Scale);
            var feedback = new FeedbackTuning { NumberSeconds = -1, MergeSeconds = 100, TrailSeconds = double.NaN };
            feedback.Validate(); Assert.IsTrue(feedback.NumberSeconds > 0); Assert.IsTrue(feedback.MergeSeconds <= feedback.NumberSeconds);
            Assert.AreEqual(.3, feedback.TrailSeconds);
        }
    }
}
