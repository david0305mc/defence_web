using System;

namespace DefenceWeb.Simulation
{
    // Experimental roles: 0 original, 1 shaman, 2 wolf, 3 shield, 4 slime, 5 offspring.
    public sealed partial class Kingdom
    {
        private readonly float[] _splitX = new float[GameConfig.Capacity * 2];
        private readonly float[] _splitZ = new float[GameConfig.Capacity * 2];
        private readonly float[] _splitHp = new float[GameConfig.Capacity * 2];
        private int _splitRead, _splitReserved;
        public int PendingSplits { get; private set; }

        private void ConfigureRole(int i, byte role)
        {
            var u = Units;
            u.Role[i] = role;
            u.Charge[i] = u.ChargeX[i] = u.ChargeZ[i] = u.HealX[i] = u.HealZ[i] = 0;
            u.HealedAt[i] = -100;
            if (role == 0) return;
            u.MaxHp[i] = GameConfig.EnemyRoles[role].Hp * WaveConfig.HpScale;
            u.Hp[i] = u.MaxHp[i];
            u.SpecialCooldown[i] = role == 1 ? 1.5 : role == 2 ? 2 : 0;
            if (role == 4) _splitReserved += 2;
        }

        private double ShieldDamage(int i, double amount, int sourceId, double? x, double? z)
        {
            var u = Units;
            if (u.Role[i] != 3) return amount;
            if (!x.HasValue || !z.HasValue)
            {
                var b = Lookup(sourceId);
                if (b == null) return amount;
                x = CenterX(b); z = CenterZ(b);
            }
            double dx = x.Value - u.X[i], dz = z.Value - u.Z[i], length = JsMath.Hypot(dx, dz);
            return length > 1e-6 && (dx * Math.Sin(u.Facing[i]) + dz * Math.Cos(u.Facing[i])) / length >= GameConfig.ShieldMonster.FrontDot
                ? amount * GameConfig.ShieldMonster.FrontDamage : amount;
        }

        private void QueueSplit(int i)
        {
            var u = Units;
            if (u.Role[i] != 4) return;
            for (int child = 0; child < 2; child++)
            {
                int q = (_splitRead + PendingSplits) % _splitX.Length;
                double offset=(child==0?-1:1)*GameConfig.SlimeMonster.ChildSpread,x=u.X[i]+offset,z=u.Z[i];
                if(!ClearChargeSegment(u.X[i],u.Z[i],x,z)){x=u.X[i];z=u.Z[i]+offset;if(!ClearChargeSegment(u.X[i],u.Z[i],x,z))z=u.Z[i];}
                _splitX[q] = (float)x; _splitZ[q] = (float)z;
                _splitHp[q] = (float)(u.MaxHp[i] * GameConfig.SlimeMonster.ChildHealth);
                PendingSplits++;
            }
        }

        public void FlushSplits()
        {
            var u = Units;
            while (PendingSplits > 0 && Free.Count > 0)
            {
                int q = _splitRead, i = Free[Free.Count - 1];
                if (!Spawn(false, false, false, 12, WaveConfig.Fronts[0], 5)) break;
                u.X[i] = _splitX[q]; u.Z[i] = _splitZ[q];
                u.MaxHp[i] = _splitHp[q]; u.Hp[i] = u.MaxHp[i];
                _splitRead = (q + 1) % _splitX.Length;
                PendingSplits--; _splitReserved--;
            }
        }

        private void HealAllies(int i)
        {
            var u = Units;
            int count = 0;
            Nearby(u.X[i], u.Z[i], GameConfig.ShamanMonster.Radius, j =>
            {
                if (count >= GameConfig.ShamanMonster.Targets || j == i || u.Role[j] == 1 || u.Hp[j] >= u.MaxHp[j] || Time - u.HealedAt[j] < GameConfig.ShamanMonster.Lockout) return;
                u.Hp[j] = Math.Min(u.MaxHp[j], u.Hp[j] + Math.Min(GameConfig.ShamanMonster.Heal, u.MaxHp[j] * GameConfig.ShamanMonster.Fraction));
                u.HealedAt[j] = Time; u.HealX[j] = u.X[i]; u.HealZ[j] = u.Z[i]; count++;
            });
        }

        private bool ClearChargeSegment(double x, double z, double px, double pz)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(JsMath.Hypot(px - x, pz - z) / .2));
            for (int n = 1; n <= steps; n++)
            {
                int cx = JsMath.RoundToInt(x + (px - x) * n / steps), cz = JsMath.RoundToInt(z + (pz - z) * n / steps);
                if (cx < 0 || cz < 0 || cx >= N || cz >= N || Occupancy[cz * N + cx] != 0) return false;
            }
            return true;
        }

        private bool TickEnemyRole(int i, double dt)
        {
            var u = Units; byte role = u.Role[i];
            if (role != 1 && role != 2) return false;
            u.SpecialCooldown[i] = Math.Max(0, u.SpecialCooldown[i] - dt);
            if (role == 1)
            {
                if (u.Cast[i] > 0)
                {
                    u.Attacking[i] = 1; u.Cast[i] = Math.Max(0, u.Cast[i] - dt);
                    if (u.Cast[i] <= 1e-6) { u.Cast[i] = 0; HealAllies(i); u.SpecialCooldown[i] = GameConfig.ShamanMonster.Cooldown; }
                    return true;
                }
                if (u.SpecialCooldown[i] <= 0)
                {
                    bool wounded = false;
                    Nearby(u.X[i], u.Z[i], GameConfig.ShamanMonster.Radius, j =>
                    {
                        if (j != i && u.Role[j] != 1 && u.Hp[j] < u.MaxHp[j] && Time - u.HealedAt[j] >= GameConfig.ShamanMonster.Lockout) wounded = true;
                    });
                    if (wounded) { u.Cast[i] = GameConfig.ShamanMonster.Windup; u.CastX[i] = u.X[i]; u.CastZ[i] = u.Z[i]; return true; }
                    u.SpecialCooldown[i] = .4;
                }
                return false;
            }
            if (u.Cast[i] > 0)
            {
                u.Cast[i] = Math.Max(0, u.Cast[i] - dt);
                if (u.Cast[i] <= 1e-6) { u.Cast[i] = 0; u.Charge[i] = GameConfig.WolfMonster.Duration; }
                return true;
            }
            if (u.Charge[i] > 0)
            {
                double factor = Math.Min(u.Slow[i] > 0 ? u.SlowFactor[i] : 1, Hero.WitherFactor(u, i, true));
                double step = GameConfig.WolfMonster.ChargeSpeed * factor * Math.Min(dt, u.Charge[i]);
                double px = u.X[i] + u.ChargeX[i] * step, pz = u.Z[i] + u.ChargeZ[i] * step;
                u.Charge[i] = Math.Max(0, u.Charge[i] - dt);
                if (ClearChargeSegment(u.X[i], u.Z[i], px, pz)) { u.X[i] = px; u.Z[i] = pz; } else u.Charge[i] = 0;
                if (u.Charge[i] <= 0) u.SpecialCooldown[i] = GameConfig.WolfMonster.Cooldown;
                return true;
            }
            if (u.SpecialCooldown[i] <= 0)
            {
                int cell = Math.Max(0, Math.Min(N * N - 1, JsMath.RoundToInt(u.Z[i]) * N + JsMath.RoundToInt(u.X[i]))), next = Directions[cell];
                if (next < 0) return false;
                double dx = next % N - u.X[i], dz = next / N - u.Z[i], length = JsMath.Hypot(dx, dz);
                if (length < .01) return false;
                u.ChargeX[i] = dx / length; u.ChargeZ[i] = dz / length; u.Facing[i] = Math.Atan2(dx, dz);
                u.CastX[i] = u.X[i] + u.ChargeX[i] * GameConfig.WolfMonster.Distance;
                u.CastZ[i] = u.Z[i] + u.ChargeZ[i] * GameConfig.WolfMonster.Distance;
                u.Cast[i] = GameConfig.WolfMonster.Windup; return true;
            }
            return false;
        }

        private void InterruptCharge(int i)
        {
            var u = Units;
            if (u.Role[i] == 2 && (u.Cast[i] > 0 || u.Charge[i] > 0)) { u.Cast[i] = u.Charge[i] = 0; u.SpecialCooldown[i] = GameConfig.WolfMonster.Cooldown; }
        }
    }
}
