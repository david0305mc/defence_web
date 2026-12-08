using System;
using DefenceWeb.Presentation;
using DefenceWeb.Simulation;
using NUnit.Framework;
using static DefenceWeb.Tests.TestUtil;
namespace DefenceWeb.Tests
{
    [TestFixture]
    public class PresentationFlowTests
    {
        [Test] public void KillingStrikeRetainsFacingThenTurnsAtBoundedSpeed()
        {
            var s=Game();var h=s.Hero;h.Facing=0;h.LastAttack=10;h.AttackWindup=.2;h.AttackFacing=0;
            var p=new HeroPose();p.Update(h,10,0);h.Facing=Math.PI;
            p.Update(h,10.3,1.0/60);Assert.AreEqual(0,p.Facing,1e-9);
            p.Update(h,10.5,1.0/60);Assert.IsTrue(Math.Abs(p.Facing)>0&&Math.Abs(p.Facing)<=HeroPose.TurnRate/60+1e-9);
        }
        [Test] public void ManualMoveCancelsRecoveryAndShortestAngleCrossesWrap()
        {
            var s=Game();var h=s.Hero;h.Facing=Math.PI-.02;var p=new HeroPose();p.Update(h,0,0);h.Facing=-Math.PI+.02;h.Marching=true;h.LastAttack=0;h.AttackFacing=0;p.Update(h,.01,.01);
            Assert.IsTrue(HeroPose.Angle(Math.PI-.02,p.Facing)>0);Assert.IsTrue(Math.Abs(HeroPose.Angle(p.Facing,h.Facing))<.04);
        }
        [Test] public void RangerTumbleUsesRecordedEndpointWithoutChangingSimulation()
        {
            var s=Game();s.SelectHero(HeroId.Ranger);var h=s.Hero;var p=new HeroPose();var c=h.SkillCasts[0];c.At=0;c.X=h.X;c.Z=h.Z;c.EndX=h.X+1;c.EndZ=h.Z;h.X+=1;var before=Snapshot(s);
            p.Update(h,.14,.016);Assert.AreEqual(c.X+.5,p.X,1e-6);Assert.AreEqual(before,Snapshot(s));double angle=p.Facing;p.Update(h,.14,0);Assert.AreEqual(angle,p.Facing);
        }
        [Test] public void RespawnAndHeroSwitchResetPresentationPosition()
        {
            var s=Game();var p=new HeroPose();p.Update(s.Hero,0,0);s.SelectHero(HeroId.Duelist);s.Hero.X=8;p.Update(s.Hero,1,0);Assert.AreEqual(8,p.X);s.Hero.Hp=0;p.Update(s.Hero,2,.016);s.Hero.Hp=10;s.Hero.X=14;p.Update(s.Hero,3,0);Assert.AreEqual(14,p.X);
        }
        [Test] public void IntroPausesWhenBackgroundedAndRequiresStartAfterTenSeconds()
        {
            var f=new SessionFlow();f.Advance(3);f.SetBackground(true);f.Advance(40);Assert.AreEqual(3,f.IntroElapsed);f.Begin();Assert.IsFalse(f.Started);f.SetBackground(false);f.Advance(7);Assert.IsTrue(f.IntroComplete);Assert.IsFalse(f.CanPlay(false));f.Begin();Assert.IsTrue(f.CanPlay(false));
        }
        [Test] public void FocusAndPauseGatesRemainIndependentAfterResume()
        {
            var f=new SessionFlow();f.Skip();f.Begin();f.SetFocus(false);Assert.IsFalse(f.CanPlay(false));f.SetBackground(true);f.SetFocus(true);Assert.IsFalse(f.CanPlay(false));f.SetBackground(false);Assert.IsTrue(f.CanPlay(false));Assert.IsFalse(f.CanPlay(true));f.Advance(double.NaN);Assert.AreEqual(10,f.IntroElapsed);
        }
    }
}
