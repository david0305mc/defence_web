using System;
using DefenceWeb.Simulation;

namespace DefenceWeb.Presentation
{
    /// <summary>Read-only presentation state. Matches the web recovery/turn limits without delaying combat.</summary>
    public sealed class HeroPose
    {
        public const double Recovery = GameConfig.HeroPresentation.Recovery, TurnRate = GameConfig.HeroPresentation.TurnRate,
            DuelistQ = GameConfig.HeroPresentation.DuelistQ, RangerQ = GameConfig.HeroPresentation.RangerQ;
        public readonly HeroMotionTuning Settings;
        public HeroPose(HeroMotionTuning settings = null) { Settings = settings ?? new HeroMotionTuning(); Settings.Validate(); Scale = Settings.Scale; }
        public double X, Z, Facing, Time, Gait, Walk, Scale;
        private Hero _previous;
        private bool _dead;
        public static double Smooth(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }
        public static double Angle(double from, double to) => Math.Atan2(Math.Sin(to - from), Math.Cos(to - from));
        public bool Attacking(Hero h) => h.Hp > 0 && !h.Marching && Time >= h.LastAttack && Time - h.LastAttack < h.AttackWindup + Settings.RecoverySeconds;
        public void Update(Hero h, double simTime, double delta)
        {
            double dt = Math.Max(0, Math.Min(.1, delta));
            bool dead = h.Hp <= 0;
            if (_previous != h || _dead && !dead || JsMath.Hypot(h.X - X, h.Z - Z) > 3)
            { X = h.X; Z = h.Z; Facing = h.Facing; Time = simTime; Gait = Walk = 0; }
            _previous = h; _dead = dead;
            Time = Math.Max(simTime, Math.Min(simTime + GameConfig.Tick, Time + dt));
            double oldX = X, oldZ = Z, blend = 1 - Math.Exp(-Settings.MoveSharpness * dt);
            X += (h.X - X) * blend; Z += (h.Z - Z) * blend;
            double desired = Attacking(h) ? h.AttackFacing : h.Facing;
            double q = simTime - h.SkillCasts[0].At, e = simTime - h.SkillCasts[2].At;
            if (!dead && !h.Marching)
            {
                if (q >= 0 && q < (h.Id == HeroId.Ranger ? RangerQ : DuelistQ) && h.Id != HeroId.Guardian)
                    desired = h.SkillCasts[0].Facing;
                if (h.Id == HeroId.Ranger && e >= 0 && e < .4) desired = h.SkillCasts[2].Facing;
                if (h.Id == HeroId.Ranger && q >= 0 && q < RangerQ)
                { var c = h.SkillCasts[0]; double t = Smooth(q / .28); X = c.X + (c.EndX - c.X) * t; Z = c.Z + (c.EndZ - c.Z) * t; }
            }
            double turn = Angle(Facing, desired) * (1 - Math.Exp(-Settings.TurnSharpness * dt)), limit = Settings.TurnRadiansPerSecond * dt;
            Facing += Math.Max(-limit, Math.Min(limit, turn));
            Scale += (Settings.Scale * (h.Id == HeroId.Guardian && h.RTime > 0 ? Settings.GuardianScale : 1) - Scale) * (1 - Math.Exp(-12 * dt));
            Gait += JsMath.Hypot(X - oldX, Z - oldZ) * GameConfig.CellSize * 4;
            Walk += ((h.Moving && !dead ? 1 : 0) - Walk) * (1 - Math.Exp(-Settings.WalkSharpness * dt));
        }
    }
}
