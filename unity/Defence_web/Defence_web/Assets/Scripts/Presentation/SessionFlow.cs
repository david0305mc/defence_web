using System;
namespace DefenceWeb.Presentation
{
    /// <summary>Intro and application focus gates are independent of the player's pause preference.</summary>
    public sealed class SessionFlow
    {
        public double IntroElapsed {get;private set;}
        public bool IntroComplete => IntroElapsed>=10;
        public bool Started {get;private set;}
        public bool Focused {get;private set;}=true;
        public bool Backgrounded {get;private set;}
        public bool Available => Focused&&!Backgrounded;
        public int Shot => Math.Min(2,(int)(IntroElapsed/(10.0/3)));
        public bool CanPlay(bool paused) => Started&&Available&&!paused;
        public void Advance(double dt){if(Available&&!IntroComplete&&!double.IsNaN(dt)&&!double.IsInfinity(dt)&&dt>0)IntroElapsed=Math.Min(10,IntroElapsed+dt);}
        public void Skip(){IntroElapsed=10;}
        public void Begin(){if(IntroComplete)Started=true;}
        public void SetFocus(bool focus){Focused=focus;}
        public void SetBackground(bool background){Backgrounded=background;}
    }
}
