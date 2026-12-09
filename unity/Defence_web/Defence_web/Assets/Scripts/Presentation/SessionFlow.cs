using System;
namespace DefenceWeb.Presentation
{
    /// <summary>Intro and application focus gates are independent of the player's pause preference.</summary>
    public sealed class SessionFlow
    {
        private double _introSeconds = 10;
        public double IntroSeconds
        {
            get => _introSeconds;
            set
            {
                bool complete = IntroComplete;
                _introSeconds = TuningValue.Clamp(value, 1, 30, 10);
                if (complete) IntroElapsed = _introSeconds;
            }
        }
        public double IntroProgress => Math.Min(1, IntroElapsed / IntroSeconds);
        public double IntroElapsed {get;private set;}
        public bool IntroComplete => IntroElapsed>=IntroSeconds;
        public bool Started {get;private set;}
        public bool Focused {get;private set;}=true;
        public bool Backgrounded {get;private set;}
        public bool Available => Focused&&!Backgrounded;
        public int Shot => Math.Min(2,(int)(IntroElapsed/(IntroSeconds/3)));
        public bool CanPlay(bool paused) => Started&&Available&&!paused;
        public void Advance(double dt){if(Available&&!IntroComplete&&!double.IsNaN(dt)&&!double.IsInfinity(dt)&&dt>0)IntroElapsed=Math.Min(IntroSeconds,IntroElapsed+dt);}
        public void Skip(){IntroElapsed=IntroSeconds;}
        public void Begin(){if(IntroComplete)Started=true;}
        public void SetFocus(bool focus){Focused=focus;}
        public void SetBackground(bool background){Backgrounded=background;}
    }
}
