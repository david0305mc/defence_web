using System;

namespace DefenceWeb.Presentation
{
    // Plain C# data: the presentation assembly remains independent of Unity.
    [Serializable]
    public sealed class HeroMotionTuning
    {
        public double RecoverySeconds = .18, TurnRadiansPerSecond = 7;
        public double MoveSharpness = 18, TurnSharpness = 14, WalkSharpness = 16;
        public double Scale = 1.45, GuardianScale = 1.5;
        public void Validate()
        {
            RecoverySeconds = TuningValue.Clamp(RecoverySeconds, .01, 1, .18);
            TurnRadiansPerSecond = TuningValue.Clamp(TurnRadiansPerSecond, .1, 30, 7);
            MoveSharpness = TuningValue.Clamp(MoveSharpness, 1, 60, 18);
            TurnSharpness = TuningValue.Clamp(TurnSharpness, 1, 60, 14);
            WalkSharpness = TuningValue.Clamp(WalkSharpness, 1, 60, 16);
            Scale = TuningValue.Clamp(Scale, .5, 3, 1.45);
            GuardianScale = TuningValue.Clamp(GuardianScale, 1, 2, 1.5);
        }
    }
    [Serializable]
    public sealed class FeedbackTuning
    {
        public double BarSeconds = 2.5, TrailSeconds = .3, MergeSeconds = .16, NumberSeconds = .85;
        public void Validate()
        {
            BarSeconds = TuningValue.Clamp(BarSeconds, .1, 10, 2.5);
            TrailSeconds = TuningValue.Clamp(TrailSeconds, .01, 2, .3);
            NumberSeconds = TuningValue.Clamp(NumberSeconds, .1, 3, .85);
            MergeSeconds = TuningValue.Clamp(MergeSeconds, 0, NumberSeconds, .16);
        }
    }
    internal static class TuningValue
    {
        public static double Clamp(double v, double min, double max, double fallback) =>
            Math.Max(min, Math.Min(max, double.IsNaN(v) || double.IsInfinity(v) ? fallback : v));
    }
}
