using System;
using System.Collections.Generic;

namespace DefenceWeb.Simulation
{
    public sealed class Soldier
    {
        public int Slot;
        public int BarracksId;
        public int Generation;
        public double Hp;
        public double MaxHp;
        public double X;
        public double Z;
        public double Facing;
        public bool Moving;
        public bool Marching = true;
        public bool Blocked;
        public int Target = -1;
        public uint TargetGeneration;
        public double Cooldown;
        public double Windup;
        public double LastAttack = -1e6;
        public double LastHit = -1e6;
        public double DeathAt = -1e6;
    }

    public struct InfantryStatus
    {
        public int Alive;
        public int Total;
        public int Blocked;
        /// <summary>다음 보충까지 남은 시간. 보충할 병사가 없으면 무한대.</summary>
        public double Next;
    }

    /// <summary>병영 보병: 집결지로 이동해 적을 막고 공격한다. 웹 infantry.js.</summary>
    public sealed class Infantry
    {
        private const int N = GameConfig.Size;
        private static InfantryDef K => GameConfig.Infantry;
        private static readonly int[,] Dirs = WalkField.Dirs;

        private sealed class Squad
        {
            public int Id;
            public double Remaining;
            public bool Initialized;
        }

        private readonly Kingdom _sim;
        private int _revision = -1;
        private double _rallyX = -1;
        private double _rallyZ = -1;
        public double PathUntil;
        public int FieldBuilds;

        public readonly short[] Field = new short[N * N];
        private readonly short[] _scratch = new short[N * N];
        private readonly short[] _queue = new short[N * N];

        /// <summary>적 슬롯을 맡은 병사 슬롯. -1이면 없음.</summary>
        public readonly short[] Owner = new short[GameConfig.Capacity];
        public readonly uint[] EnemyGeneration = new uint[GameConfig.Capacity];

        private readonly List<Squad> _squads = new List<Squad>();
        public readonly Soldier[] Soldiers;

        private static int Cell(double x, double z) => JsMath.RoundToInt(z) * N + JsMath.RoundToInt(x);

        public Infantry(Kingdom sim)
        {
            _sim = sim;
            for (int i = 0; i < Owner.Length; i++) Owner[i] = -1;
            Soldiers = new Soldier[K.Capacity];
            for (int slot = 0; slot < Soldiers.Length; slot++)
                Soldiers[slot] = new Soldier { Slot = slot, MaxHp = K.Hp };
            NormalizeRally();
            EnsureField();
            Sync();
        }

        private bool Empty(double x, double z) => WalkField.Walkable(_sim, x, z);

        private void NormalizeRally()
        {
            var r = _sim.Rally;
            double x = JsMath.Round(r.X), z = JsMath.Round(r.Z);
            if (!Empty(x, z))
            {
                double best = double.PositiveInfinity;
                for (int i = 0; i < N * N; i++)
                {
                    if (_sim.Occupancy[i] != 0) continue;
                    double dx = i % N - r.X, dz = i / N - r.Z;
                    double d = dx * dx + dz * dz;
                    if (d < best)
                    {
                        best = d;
                        x = i % N;
                        z = i / N;
                    }
                }
            }
            _sim.Rally = new RallyPoint(x, z);
        }

        private void Fill(short[] field, double x, double z) => WalkField.Fill(_sim, field, _queue, x, z);

        private void EnsureField()
        {
            var r = _sim.Rally;
            if (_revision == _sim.OccupancyRevision && _rallyX == r.X && _rallyZ == r.Z) return;
            Fill(Field, r.X, r.Z);
            _revision = _sim.OccupancyRevision;
            _rallyX = r.X;
            _rallyZ = r.Z;
            FieldBuilds++;
        }

        /// <summary>병영 둘레의 변 인접 칸 중 집결지에 가장 가까운 출구 칸.</summary>
        private int Exit(Building b, short[] field = null)
        {
            field ??= Field;
            int best = -1;
            double cost = double.PositiveInfinity;
            int size = GameConfig.Buildings[BuildingType.Barracks].Size;
            for (int z = b.Z - 1; z <= b.Z + size; z++)
            {
                for (int x = b.X - 1; x <= b.X + size; x++)
                {
                    if (x != b.X - 1 && x != b.X + size && z != b.Z - 1 && z != b.Z + size) continue;
                    // 대각선 모서리는 벽을 가로지를 수 있으므로 변 인접 칸만 쓴다.
                    if ((x < b.X || x >= b.X + size) && (z < b.Z || z >= b.Z + size)) continue;
                    int i = z * N + x;
                    if (Empty(x, z) && field[i] >= 0 && field[i] < cost)
                    {
                        cost = field[i];
                        best = i;
                    }
                }
            }
            return best;
        }

        public string RallyError(double x, double z)
        {
            if (!Empty(x, z)) return "집결지는 지도 안의 빈 땅을 선택해 주세요";
            Fill(_scratch, x, z);
            bool any = false;
            foreach (var b in _sim.Buildings)
            {
                if (b.Type == BuildingType.Barracks && b.Hp > 0)
                {
                    any = true;
                    if (Exit(b, _scratch) < 0) return "병영에서 갈 수 없는 곳이에요. 성벽 안쪽이나 열린 길을 선택하세요";
                }
            }
            foreach (var a in Soldiers)
            {
                if (a.BarracksId != 0 && a.Hp > 0)
                {
                    any = true;
                    if (_scratch[Cell(a.X, a.Z)] < 0) return "현재 보병이 갈 수 없는 집결지예요";
                }
            }
            return any ? null : "먼저 병영을 건설하거나 복구해 주세요";
        }

        public CommandResult SetRally(double x, double z)
        {
            if (!(_sim.State == GameState.Preparation || _sim.State == GameState.Battle)) return CommandResult.Fail("전투 결과를 확인한 뒤 명령해 주세요");
            string error = RallyError(x, z);
            if (error != null) return CommandResult.Fail(error);
            _sim.Rally = new RallyPoint(x, z);
            _sim.Version++;
            EnsureField();
            PathUntil = _sim.Time + 3;
            foreach (var a in Soldiers)
            {
                Release(a);
                a.Marching = true;
            }
            return CommandResult.Success;
        }

        private void Release(Soldier a)
        {
            if (a.Target >= 0 && Owner[a.Target] == a.Slot) Owner[a.Target] = -1;
            a.Target = -1;
            a.Windup = 0;
        }

        private Squad FindSquad(int id)
        {
            foreach (var s in _squads)
                if (s.Id == id) return s;
            return null;
        }

        private void Sync()
        {
            var sim = _sim;
            for (int k = 0; k < _squads.Count; k++)
            {
                int id = _squads[k].Id;
                if (sim.Lookup(id)?.Type == BuildingType.Barracks) continue;
                _squads.RemoveAt(k);
                k--;
                foreach (var a in Soldiers)
                {
                    if (a.BarracksId != id) continue;
                    Release(a);
                    a.BarracksId = 0;
                    a.Hp = 0;
                }
            }
            foreach (var b in sim.Buildings)
            {
                if (b.Type != BuildingType.Barracks) continue;
                var squad = FindSquad(b.Id);
                if (squad == null)
                {
                    squad = new Squad { Id = b.Id, Remaining = K.ReinforceSeconds, Initialized = false };
                    _squads.Add(squad);
                    int left = K.PerBarracks;
                    foreach (var a in Soldiers)
                    {
                        if (a.BarracksId == 0 && left > 0)
                        {
                            a.BarracksId = b.Id;
                            a.Hp = 0;
                            a.DeathAt = -1e6;
                            left--;
                        }
                    }
                }
                if (!squad.Initialized && b.Hp > 0)
                {
                    int i = Exit(b);
                    if (i >= 0)
                    {
                        foreach (var a in Soldiers)
                            if (a.BarracksId == b.Id) Spawn(a, b, i);
                        squad.Initialized = true;
                    }
                }
                foreach (var a in Soldiers)
                {
                    if (a.BarracksId != b.Id) continue;
                    double max = K.Hp * (1 + (b.Level - 1) * K.HpPerLevel);
                    if (max != a.MaxHp)
                    {
                        a.Hp = a.Hp / a.MaxHp * max;
                        a.MaxHp = max;
                    }
                }
            }
        }

        private void Spawn(Soldier a, Building b, int i)
        {
            Release(a);
            a.Generation++;
            a.MaxHp = K.Hp * (1 + (b.Level - 1) * K.HpPerLevel);
            a.Hp = a.MaxHp;
            a.X = i % N;
            a.Z = i / N;
            a.Marching = true;
            a.Cooldown = 0;
            a.LastHit = -1e6;
            a.LastAttack = -1e6;
            a.DeathAt = -1e6;
            a.Blocked = false;
        }

        private bool ClearSegment(double x, double z, double tx, double tz) => WalkField.ClearSegment(_sim, x, z, tx, tz);

        private bool Move(Soldier a, double x, double z, double dt)
        {
            double dx = x - a.X, dz = z - a.Z;
            double length = JsMath.Hypot(dx, dz);
            if (length < .025) return true;
            double step = Math.Min(length, K.Speed * dt);
            double nx = a.X + dx / length * step, nz = a.Z + dz / length * step;
            if (!ClearSegment(a.X, a.Z, nx, nz))
            {
                a.Blocked = true;
                return false;
            }
            a.X = nx;
            a.Z = nz;
            a.Facing = Math.Atan2(dx, dz);
            a.Moving = true;
            return length <= step + .025;
        }

        private void Route(Soldier a, double dt)
        {
            int i = Cell(a.X, a.Z);
            int distance = Field[i];
            if (distance < 0)
            {
                a.Blocked = true;
                return;
            }
            int next = i, best = distance;
            int x = i % N, z = i / N;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + Dirs[k, 0], nz = z + Dirs[k, 1];
                int j = nz * N + nx;
                if (Empty(nx, nz) && Field[j] >= 0 && Field[j] < best)
                {
                    best = Field[j];
                    next = j;
                }
            }
            // 모서리를 대각선으로 지나지 않도록 현재 칸 중앙에서 방향을 바꾼다.
            bool centered = Math.Abs(a.X - x) < .03 && Math.Abs(a.Z - z) < .03;
            bool straight = next == i || ((next % N == x && Math.Abs(a.X - x) < .03) || (next / N == z && Math.Abs(a.Z - z) < .03));
            int goal = centered || straight ? next : i;
            double angle = a.Slot * 2.39996;
            double ox = distance == 0 ? Math.Cos(angle) * .33 : 0, oz = distance == 0 ? Math.Sin(angle) * .33 : 0;
            if (Move(a, goal % N + ox, goal / N + oz, dt) && distance == 0) a.Marching = false;
        }

        private bool TargetValid(Soldier a)
        {
            var u = _sim.Units;
            int i = a.Target;
            return i >= 0 && u.Active[i] != 0 && u.Generation[i] == a.TargetGeneration && Owner[i] == a.Slot
                && JsMath.Hypot(u.X[i] - _sim.Rally.X, u.Z[i] - _sim.Rally.Z) <= GameConfig.Buildings[BuildingType.Barracks].Range
                && ClearSegment(a.X, a.Z, u.X[i], u.Z[i]);
        }

        private void Acquire(Soldier a)
        {
            var s = _sim;
            var u = s.Units;
            double best = double.PositiveInfinity;
            int target = -1;
            s.Nearby(a.X, a.Z, K.Acquire, i =>
            {
                if (Owner[i] >= 0 && EnemyGeneration[i] == u.Generation[i])
                {
                    var other = Soldiers[Owner[i]];
                    if (other.Hp > 0 && other.Target == i) return;
                }
                double dx = u.X[i] - a.X, dz = u.Z[i] - a.Z;
                double d = dx * dx + dz * dz;
                if (d < best && JsMath.Hypot(u.X[i] - s.Rally.X, u.Z[i] - s.Rally.Z) <= GameConfig.Buildings[BuildingType.Barracks].Range
                    && ClearSegment(a.X, a.Z, u.X[i], u.Z[i]))
                {
                    best = d;
                    target = i;
                }
            });
            if (target >= 0)
            {
                a.Target = target;
                a.TargetGeneration = u.Generation[target];
                Owner[target] = (short)a.Slot;
                EnemyGeneration[target] = u.Generation[target];
            }
        }

        public void Tick(double dt)
        {
            EnsureField();
            Sync();
            var s = _sim;
            var u = s.Units;
            foreach (var squad in _squads)
            {
                var b = s.Lookup(squad.Id);
                if (b == null || b.Hp <= 0) continue;
                Soldier dead = null;
                foreach (var a in Soldiers)
                    if (a.BarracksId == squad.Id && a.Hp <= 0 && (dead == null || a.DeathAt < dead.DeathAt)) dead = a;
                if (dead != null && squad.Initialized)
                {
                    squad.Remaining = Math.Max(0, squad.Remaining - dt);
                    if (squad.Remaining <= 0)
                    {
                        int i = Exit(b);
                        if (i >= 0)
                        {
                            Spawn(dead, b, i);
                            squad.Remaining = K.ReinforceSeconds;
                        }
                    }
                }
                else squad.Remaining = K.ReinforceSeconds;
            }
            foreach (var a in Soldiers)
            {
                if (a.BarracksId == 0 || !(a.Hp > 0)) continue;
                a.Moving = false;
                a.Blocked = false;
                a.Cooldown = Math.Max(0, a.Cooldown - dt);
                if (s.State != GameState.Battle || a.Marching)
                {
                    Release(a);
                    Route(a, dt);
                    continue;
                }
                if (!TargetValid(a)) Release(a);
                if (a.Target < 0) Acquire(a);
                if (a.Target < 0)
                {
                    Route(a, dt);
                    continue;
                }
                int t = a.Target;
                double dist = JsMath.Hypot(u.X[t] - a.X, u.Z[t] - a.Z);
                a.Facing = Math.Atan2(u.X[t] - a.X, u.Z[t] - a.Z);
                if (dist > K.Reach)
                {
                    a.Windup = 0;
                    Move(a, u.X[t], u.Z[t], dt);
                    continue;
                }
                if (a.Windup > 0)
                {
                    a.Windup = Math.Max(0, a.Windup - dt);
                    if (a.Windup == 0)
                    {
                        var b = s.Lookup(a.BarracksId);
                        if (b != null) s.DamageUnit(t, s.CombatStats(b).Damage / K.PerBarracks, 0, a.X, a.Z);
                    }
                }
                else if (a.Cooldown <= 0)
                {
                    var b = s.Lookup(a.BarracksId);
                    a.Cooldown = s.CombatStats(b).Interval;
                    a.Windup = K.Windup;
                    a.LastAttack = s.Time;
                }
            }
        }

        /// <summary>보병이 붙잡은 일반 적이면 true(이번 Tick 이동하지 않음).</summary>
        public bool Blocks(int i)
        {
            var u = _sim.Units;
            int slot = Owner[i];
            if (slot < 0 || EnemyGeneration[i] != u.Generation[i] || u.IsSpecial(i)) return false;
            var a = Soldiers[slot];
            if (!(a.Hp > 0) || a.Marching || a.Target != i || !TargetValid(a) || JsMath.Hypot(u.X[i] - a.X, u.Z[i] - a.Z) > K.Reach) return false;
            u.Attacking[i] = 1;
            u.Facing[i] = Math.Atan2(a.X - u.X[i], a.Z - u.Z[i]);
            return true;
        }

        public void Hurt(Soldier a, double damage)
        {
            if (a.Hp <= 0) return;
            a.Hp = Math.Max(0, a.Hp - damage);
            a.LastHit = _sim.Time;
            if (a.Hp <= 0)
            {
                a.DeathAt = _sim.Time;
                Release(a);
            }
        }

        public void ReceiveAttacks()
        {
            var s = _sim;
            var u = s.Units;
            foreach (var a in Soldiers)
            {
                if (a.BarracksId == 0 || !(a.Hp > 0)) continue;
                int target = -1;
                double best = double.PositiveInfinity;
                s.Nearby(a.X, a.Z, K.Reach, i =>
                {
                    double dx = u.X[i] - a.X, dz = u.Z[i] - a.Z;
                    double d = dx * dx + dz * dz;
                    if (u.Attack[i] <= 0 && u.Cast[i] <= 0 && u.Stun[i] <= 0 && d < best && ClearSegment(a.X, a.Z, u.X[i], u.Z[i]))
                    {
                        target = i;
                        best = d;
                    }
                });
                if (target < 0) continue;
                int t = target;
                Hurt(a, GameConfig.Monster.Damage * (u.Boss[t] != 0 ? 7 : u.Siege[t] != 0 ? GameConfig.SiegeMonster.DamageMultiplier : 1));
                u.Attack[t] = u.Siege[t] != 0 ? GameConfig.SiegeMonster.AttackInterval : GameConfig.Monster.AttackInterval;
                u.LastAttack[t] = s.Time;
                u.Attacking[t] = 1;
                u.Facing[t] = Math.Atan2(a.X - u.X[t], a.Z - u.Z[t]);
            }
        }

        public void Blast(double x, double z, double radius, double damage)
        {
            foreach (var a in Soldiers)
                if (a.BarracksId != 0 && a.Hp > 0 && JsMath.Hypot(a.X - x, a.Z - z) <= radius) Hurt(a, damage);
        }

        public void Preparation()
        {
            for (int i = 0; i < Owner.Length; i++) Owner[i] = -1;
            foreach (var a in Soldiers)
            {
                Release(a);
                if (a.Hp > 0) a.Hp = a.MaxHp;
                a.Marching = true;
            }
        }

        public InfantryStatus Status()
        {
            int alive = 0, total = 0, blocked = 0;
            foreach (var a in Soldiers)
            {
                if (a.BarracksId == 0) continue;
                total++;
                if (a.Hp > 0) alive++;
                if (a.Blocked) blocked++;
            }
            double next = double.PositiveInfinity;
            foreach (var squad in _squads)
            {
                if (!(_sim.Lookup(squad.Id)?.Hp > 0)) continue;
                foreach (var a in Soldiers)
                {
                    if (a.BarracksId == squad.Id && a.Hp <= 0)
                    {
                        next = Math.Min(next, squad.Remaining);
                        break;
                    }
                }
            }
            return new InfantryStatus { Alive = alive, Total = total, Blocked = blocked, Next = next };
        }
    }
}
