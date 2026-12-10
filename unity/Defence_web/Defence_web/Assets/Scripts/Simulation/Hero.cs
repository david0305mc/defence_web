using System;

namespace DefenceWeb.Simulation
{
    /// <summary>영웅 스킬 대상. 웹의 p 객체 {target, generation, x, z}.</summary>
    public struct HeroSkillParams
    {
        public int? Target;
        public uint? Generation;
        public double? X;
        public double? Z;

        public static HeroSkillParams Enemy(int target, uint generation) => new HeroSkillParams { Target = target, Generation = generation };

        public static HeroSkillParams Point(double x, double z) => new HeroSkillParams { X = x, Z = z };
    }

    /// <summary>스킬 사용 연출 기록. 화면이 읽는 값이며 전투 결과에 쓰지 않는다.</summary>
    public sealed class HeroSkillCast
    {
        public double At = -1e6;
        public int Serial;
        public double X;
        public double Z;
        public double EndX;
        public double EndZ;
        public double Facing;
        public int Target = -1;
        public uint Generation;
        public bool Wall;
        public int Count;
        public readonly Float32Buffer Points = new Float32Buffer(10);
    }

    public sealed class HeroZone
    {
        public double Remaining;
        public double X;
        public double Z;
    }

    /// <summary>선택 가능한 영웅(카룬·세온·리아). 웹 hero.js.</summary>
    public sealed class Hero
    {
        private const int N = GameConfig.Size;
        private static readonly HeroSkill[] SkillKeys = { HeroSkill.Q, HeroSkill.W, HeroSkill.E, HeroSkill.R };

        /// <summary>웹 hero.js 모듈 상단의 H(카룬 기본 설정). 일부 규칙은 영웅과 무관하게 이 값을 쓴다.</summary>
        private static HeroDef Base => GameConfig.Hero;

        private readonly Kingdom _sim;

        public readonly HeroId Id;
        public readonly bool Enabled;
        public HeroDef Def => GameConfig.HeroRoster[Id];

        public double WTime;
        public double ETime;
        public int ComboTarget = -1;
        public uint ComboGeneration;
        public int ComboHits;
        public double LastShot = -1e6;
        public double ShotX;
        public double ShotZ;
        public double ShotStartX;
        public double ShotStartZ;
        public bool AutoSkills;
        public double AutoTimer;
        private readonly int[] _zoneCandidates;

        public int Stacks;
        public double Hp;
        public double MaxHp;
        public double X = 12;
        public double Z = 10;
        public double GoalX = 12;
        public double GoalZ = 10;
        public double Facing;
        public bool Moving;
        public bool Marching;
        public bool Blocked;
        public int Target = -1;
        public uint TargetGeneration;
        public double Attack;
        public double Windup;
        public double QReady;
        public double RTime;
        public double Revive;
        public double LastAttack = -1e6;
        public double LastHit = -1e6;
        public double DeathAt = -1e6;
        public double LastEmpowered = -1e6;
        public double LastStackAt = -1e6;
        public int LastStackGain;
        public int WTarget = -1;
        public uint WGeneration;
        public double ImpactX;
        public double ImpactZ;

        /// <summary>QWER 재사용 대기시간. 인덱스는 HeroSkill.</summary>
        public readonly double[] Cooldowns = new double[4];
        public readonly HeroZone Zone = new HeroZone();
        public readonly short[] Field = new short[N * N];
        private readonly short[] _scratch = new short[N * N];
        private readonly short[] _queue = new short[N * N];
        private int _revision = -1;
        public int FieldBuilds;
        public double PathUntil;
        public readonly int[] BlockIds;
        public readonly uint[] BlockGenerations;

        // 연출용 스냅샷: 오래된 타격에 살아 있는 대상 슬롯을 남기지 않는다.
        public double AttackFacing;
        public double AttackWindup;
        public double LastImpact = -1e6;
        public double LastProc = -1e6;
        public double ProcX;
        public double ProcZ;
        public readonly HeroSkillCast[] SkillCasts = new HeroSkillCast[4];

        public Hero(Kingdom sim, HeroId selected = HeroId.Guardian, int stacks = 0, bool enabled = true, bool autoSkills = true)
        {
            Id = selected;
            var h = Def;
            _sim = sim;
            Enabled = enabled;
            Stacks = stacks;
            AutoSkills = autoSkills;
            _zoneCandidates = new int[h.Auto.ZoneCandidates];
            MaxHp = h.Hp;
            for (int i = 0; i < Field.Length; i++) Field[i] = -1;
            BlockIds = new int[h.BlockCount];
            for (int i = 0; i < BlockIds.Length; i++) BlockIds[i] = -1;
            BlockGenerations = new uint[h.BlockCount];
            AttackWindup = h.Windup;
            for (int i = 0; i < SkillCasts.Length; i++) SkillCasts[i] = new HeroSkillCast();
            if (enabled) Respawn();
        }

        public HeroSkill[] Skills => SkillKeys;

        public HeroSkillTarget SkillTarget(HeroSkill key)
        {
            if (Id == HeroId.Guardian) return key == HeroSkill.W ? HeroSkillTarget.Enemy : key == HeroSkill.E ? HeroSkillTarget.Point : HeroSkillTarget.Self;
            return Id == HeroId.Ranger && key == HeroSkill.E ? HeroSkillTarget.Enemy : HeroSkillTarget.Self;
        }

        public double SkillRemaining(HeroSkill key) =>
            key == HeroSkill.Q ? QReady : key == HeroSkill.R ? RTime : key == HeroSkill.W ? WTime : ETime;

        private HeroSkillCast RecordCast(HeroSkill key, HeroSkillParams p)
        {
            var v = SkillCasts[(int)key];
            var u = _sim.Units;
            int i = SkillTarget(key) == HeroSkillTarget.Enemy ? p.Target ?? -1 : key == HeroSkill.Q && TargetValid() ? Target : -1;
            v.At = _sim.Time;
            v.Serial++;
            v.X = X;
            v.Z = Z;
            v.EndX = i >= 0 ? u.X[i] : p.X ?? X;
            v.EndZ = i >= 0 ? u.Z[i] : p.Z ?? Z;
            v.Facing = i >= 0 || SkillTarget(key) == HeroSkillTarget.Point ? Math.Atan2(v.EndX - X, v.EndZ - Z) : Facing;
            v.Target = i;
            v.Generation = i >= 0 ? u.Generation[i] : 0;
            v.Wall = false;
            v.Count = 0;
            return v;
        }

        private void ResetPresentation()
        {
            LastAttack = LastImpact = LastProc = LastShot = LastEmpowered = -1e6;
            foreach (var c in SkillCasts) c.At = -1e6;
        }

        /// <summary>본부 옆 출전 칸. 고정 카메라(+X/+Z 방향)에서 잘 보이는 앞쪽을 고른다. 없으면 -1.</summary>
        public int Home()
        {
            var k = _sim.Keep;
            if (k == null || k.Hp <= 0) return -1;
            int size = GameConfig.Buildings[BuildingType.Keep].Size;
            int frontX = k.X + size - 1, frontZ = k.Z + size;
            int best = -1;
            double distance = double.PositiveInfinity;
            for (int z = k.Z - 1; z <= k.Z + size; z++)
            {
                for (int x = k.X - 1; x <= k.X + size; x++)
                {
                    if ((x < k.X || x >= k.X + size) && (z < k.Z || z >= k.Z + size)) continue;
                    if (x >= k.X && x < k.X + size && z >= k.Z && z < k.Z + size) continue;
                    double d = (x - frontX) * (x - frontX) + (z - frontZ) * (z - frontZ);
                    if (WalkField.Walkable(_sim, x, z) && d < distance)
                    {
                        best = z * N + x;
                        distance = d;
                    }
                }
            }
            return best;
        }

        public bool Respawn()
        {
            var h = Def;
            int i = Home();
            if (i < 0)
            {
                Blocked = true;
                return false;
            }
            X = GoalX = i % N;
            Z = GoalZ = i / N;
            Hp = MaxHp = h.Hp;
            ResetPresentation();
            ComboTarget = -1;
            ComboHits = 0;
            Revive = 0;
            RTime = 0;
            WTime = 0;
            ETime = 0;
            QReady = 0;
            Moving = Marching = Blocked = false;
            Target = -1;
            Windup = 0;
            Attack = 0;
            _revision = -1;
            EnsureField();
            return true;
        }

        private void EnsureField()
        {
            if (_revision == _sim.OccupancyRevision) return;
            WalkField.Fill(_sim, Field, _queue, GoalX, GoalZ);
            _revision = _sim.OccupancyRevision;
            FieldBuilds++;
        }

        private static int Cell(double x, double z) => JsMath.RoundToInt(z) * N + JsMath.RoundToInt(x);

        public string MoveError(double x, double z)
        {
            if (!Enabled || Hp <= 0) return "영웅이 부활 중입니다";
            if (!(_sim.State == GameState.Preparation || _sim.State == GameState.Battle)) return "결과를 확인한 뒤 이동하세요";
            if (!WalkField.Walkable(_sim, x, z)) return "영웅은 빈 땅으로 이동할 수 있어요";
            WalkField.Fill(_sim, _scratch, _queue, x, z);
            return _scratch[Cell(X, Z)] < 0 ? "벽으로 막혀 갈 수 없는 곳이에요" : null;
        }

        public CommandResult MoveTo(double x, double z)
        {
            string error = MoveError(x, z);
            if (error != null) return CommandResult.Fail(error);
            if (Id == HeroId.Duelist) WTime = 0;
            GoalX = x;
            GoalZ = z;
            Array.Copy(_scratch, Field, Field.Length);
            FieldBuilds++;
            _revision = _sim.OccupancyRevision;
            Marching = true;
            Target = -1;
            Windup = 0;
            LastAttack = -1e6;
            for (int i = 0; i < BlockIds.Length; i++) BlockIds[i] = -1;
            PathUntil = _sim.Time + 3;
            return CommandResult.Success;
        }

        private bool Step(double x, double z, double dt)
        {
            var h = Def;
            double dx = x - X, dz = z - Z;
            double d = JsMath.Hypot(dx, dz);
            if (d < .025) return true;
            double step = Math.Min(d, h.Speed * (RTime > 0 ? h.R.MoveSpeed ?? 1 : 1) * dt);
            double nx = X + dx / d * step, nz = Z + dz / d * step;
            if (!WalkField.ClearSegment(_sim, X, Z, nx, nz))
            {
                Blocked = true;
                return false;
            }
            X = nx;
            Z = nz;
            Facing = Math.Atan2(dx, dz);
            Moving = true;
            return step >= d - .025;
        }

        private void Route(double dt)
        {
            int i = Cell(X, Z);
            int distance = Field[i];
            if (distance < 0)
            {
                Blocked = true;
                return;
            }
            int x = i % N, z = i / N;
            int next = i;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + WalkField.Dirs[k, 0], nz = z + WalkField.Dirs[k, 1];
                int j = nz * N + nx;
                if (WalkField.Walkable(_sim, nx, nz) && Field[j] >= 0 && Field[j] < Field[next]) next = j;
            }
            bool straight = (next % N == x && Math.Abs(X - x) < .03) || (next / N == z && Math.Abs(Z - z) < .03);
            bool centered = Math.Abs(X - x) < .03 && Math.Abs(Z - z) < .03;
            int goal = straight || centered ? next : i;
            if (Step(goal % N, goal / N, dt) && distance == 0) Marching = false;
        }

        public string SkillError(HeroSkill key, HeroSkillParams p = default)
        {
            var h = Def;
            if (!Enabled || Hp <= 0) return "영웅이 부활 중입니다";
            if (_sim.State != GameState.Battle) return "영웅 스킬은 전투 중에 사용할 수 있어요";
            if (Cooldowns[(int)key] > 1e-6) return "스킬이 아직 준비 중이에요";
            if (SkillRemaining(key) > 0) return "이미 스킬 효과가 적용 중입니다";
            var u = _sim.Units;
            if (Id != HeroId.Guardian && key == HeroSkill.Q
                && (!TargetValid() || JsMath.Hypot(u.X[Target] - X, u.Z[Target] - Z) > Reach()))
                return "공격 거리 안에 적이 필요해요";
            var target = SkillTarget(key);
            if (target == HeroSkillTarget.Enemy)
            {
                if (!p.Target.HasValue) return "살아 있는 적을 선택해 주세요";
                int i = p.Target.Value;
                if (i < 0 || i >= GameConfig.Capacity || u.Active[i] == 0 || !p.Generation.HasValue || u.Generation[i] != p.Generation.Value)
                    return "살아 있는 적을 선택해 주세요";
                if (JsMath.Hypot(u.X[i] - X, u.Z[i] - Z) > h.Skill(key).Range) return "적이 " + key + " 사거리 밖에 있어요";
                if (Id == HeroId.Ranger && !WalkField.ClearSegment(_sim, X, Z, u.X[i], u.Z[i])) return "벽 너머의 적에게는 사용할 수 없어요";
            }
            if (target == HeroSkillTarget.Point)
            {
                if (!p.X.HasValue || !p.Z.HasValue || !JsMath.IsFinite(p.X.Value) || !JsMath.IsFinite(p.Z.Value)
                    || p.X.Value < 0 || p.Z.Value < 0 || p.X.Value >= N || p.Z.Value >= N)
                    return "지도 안을 선택해 주세요";
                if (JsMath.Hypot(p.X.Value - X, p.Z.Value - Z) > h.Skill(key).Range) return "E 사거리 안의 지점을 선택하세요";
            }
            return null;
        }

        public CommandResult Cast(HeroSkill key, HeroSkillParams p = default)
        {
            if (Id != HeroId.Guardian) return CastSpecial(key, p);
            string error = SkillError(key, p);
            if (error != null) return CommandResult.Fail(error);
            var s = _sim;
            var u = s.Units;
            var h = Base;
            Cooldowns[(int)key] = h.Skill(key).Cooldown;
            RecordCast(key, p);
            if (key == HeroSkill.Q)
            {
                QReady = h.Q.Duration;
                Attack = 0;
            }
            if (key == HeroSkill.W)
            {
                u.Wither[p.Target.Value] = h.W.Duration;
                WTarget = p.Target.Value;
                WGeneration = p.Generation.Value;
            }
            if (key == HeroSkill.E)
            {
                Zone.X = p.X.Value;
                Zone.Z = p.Z.Value;
                Zone.Remaining = h.E.Duration;
                s.IndexUnits();
                s.Nearby(p.X.Value, p.Z.Value, h.E.Radius, i => s.DamageUnit(i, h.E.Impact));
            }
            if (key == HeroSkill.R)
            {
                RTime = h.R.Duration;
                MaxHp = h.Hp + h.R.Health;
                Hp += h.R.Health;
            }
            return CommandResult.Success;
        }

        /// <summary>좌표 근처의 적을 고른다(화면 터치용).</summary>
        public HeroSkillParams TargetAt(double x, double z)
        {
            var s = _sim;
            var u = s.Units;
            int target = -1;
            double best = 1.3 * 1.3;
            s.IndexUnits();
            s.Nearby(x, z, 1.3, i =>
            {
                double dx = u.X[i] - x, dz = u.Z[i] - z;
                double d = dx * dx + dz * dz;
                if (d < best)
                {
                    best = d;
                    target = i;
                }
            });
            return new HeroSkillParams { Target = target, Generation = target >= 0 ? u.Generation[target] : 0 };
        }

        public CommandResult AttackOrder(HeroSkillParams p)
        {
            var h = Def;
            var u = _sim.Units;
            if (!Enabled || Hp <= 0 || _sim.State != GameState.Battle) return CommandResult.Fail("전투 중 살아 있는 영웅에게 명령하세요");
            int i = p.Target ?? -1;
            if (i < 0 || i >= GameConfig.Capacity || u.Active[i] == 0 || !p.Generation.HasValue || u.Generation[i] != p.Generation.Value)
                return CommandResult.Fail("대상이 사라졌어요");
            if (JsMath.Hypot(u.X[i] - X, u.Z[i] - Z) > h.Leash || !WalkField.ClearSegment(_sim, X, Z, u.X[i], u.Z[i]))
                return CommandResult.Fail("영웅을 적 가까이 이동시킨 뒤 선택하세요");
            if (Id == HeroId.Duelist) WTime = 0;
            GoalX = JsMath.Round(X);
            GoalZ = JsMath.Round(Z);
            _revision = -1;
            Target = i;
            TargetGeneration = p.Generation.Value;
            Marching = false;
            Windup = 0;
            return CommandResult.Success;
        }

        /// <summary>카룬 E 장판 안의 적이 받는 피해 배율.</summary>
        public double DamageMultiplier(double x, double z) =>
            Enabled && Zone.Remaining > 0 && JsMath.Hypot(x - Zone.X, z - Zone.Z) <= Base.E.Radius ? 1 + Base.E.Vulnerability : 1;

        public double Reach()
        {
            var h = Def;
            return h.Reach + (RTime > 0 ? h.R.ReachBonus ?? 0 : 0);
        }

        public bool TargetValid()
        {
            var h = Def;
            var u = _sim.Units;
            int i = Target;
            return i >= 0 && u.Active[i] != 0 && u.Generation[i] == TargetGeneration
                && JsMath.Hypot(u.X[i] - GoalX, u.Z[i] - GoalZ) <= h.Leash
                && WalkField.ClearSegment(_sim, X, Z, u.X[i], u.Z[i]);
        }

        public void Acquire()
        {
            var h = Def;
            var s = _sim;
            var u = s.Units;
            int target = -1;
            double best = double.PositiveInfinity;
            s.Nearby(X, Z, h.Leash, i =>
            {
                if (JsMath.Hypot(u.X[i] - GoalX, u.Z[i] - GoalZ) > h.Leash || !WalkField.ClearSegment(s, X, Z, u.X[i], u.Z[i])) return;
                double dx = u.X[i] - X, dz = u.Z[i] - Z;
                double d = dx * dx + dz * dz;
                double score = Id == HeroId.Ranger
                    ? d - (u.Boss[i] != 0 ? 300 : u.Siege[i] != 0 ? 200 : u.Ranged[i] != 0 ? 100 : 0)
                    : QReady > 0 ? u.Hp[i] + d * .01 : d;
                if (score < best)
                {
                    best = score;
                    target = i;
                }
            });
            Target = target;
            TargetGeneration = target >= 0 ? u.Generation[target] : 0;
        }

        private void EndR()
        {
            RTime = 0;
            if (Id != HeroId.Guardian) return;
            MaxHp = Base.Hp;
            if (Hp > 0) Hp = Math.Max(1, Math.Min(Base.Hp, Hp - Base.R.Health));
        }

        public CommandResult SetAutoSkills(bool enabled)
        {
            AutoSkills = enabled;
            AutoTimer = 0;
            return CommandResult.Success;
        }

        private double QKillThreshold(int i)
        {
            var u = _sim.Units;
            return (Base.Damage + Base.Q.Bonus + Stacks) * DamageMultiplier(u.X[i], u.Z[i]);
        }

        private void AutoCast(double dt)
        {
            if (!AutoSkills || Marching || Hp <= 0 || _sim.State != GameState.Battle) return;
            if (Id != HeroId.Guardian)
            {
                AutoSpecial(dt);
                return;
            }
            var h = Base;
            AutoTimer -= dt;
            if (AutoTimer > 0) return;
            AutoTimer = h.Auto.Interval;
            var s = _sim;
            var u = s.Units;
            double reach = Reach();
            int close = 0, boss = -1, special = -1, qTarget = -1, candidates = 0;
            double specialScore = double.NegativeInfinity, qHp = double.PositiveInfinity;
            s.Nearby(X, Z, h.E.Range, i =>
            {
                double d = JsMath.Hypot(u.X[i] - X, u.Z[i] - Z);
                if (d <= h.R.Radius) close++;
                if (d <= h.Leash)
                {
                    double score = (u.Boss[i] != 0 ? 3 : u.Siege[i] != 0 ? 2 : u.Ranged[i] != 0 ? 1 : 0) * 100 - d;
                    if (u.IsSpecial(i) && score > specialScore)
                    {
                        special = i;
                        specialScore = score;
                    }
                    if (u.Boss[i] != 0) boss = i;
                }
                if (d <= reach && u.Hp[i] < qHp && u.Hp[i] <= QKillThreshold(i) && WalkField.ClearSegment(s, X, Z, u.X[i], u.Z[i]))
                {
                    qTarget = i;
                    qHp = u.Hp[i];
                }
                if (candidates < h.Auto.ZoneCandidates) _zoneCandidates[candidates++] = i;
            });
            if (SkillError(HeroSkill.R) == null
                && (close >= h.Auto.Surrounded || (close > 0 && Hp / MaxHp <= h.Auto.LowHealth)
                    || (boss >= 0 && JsMath.Hypot(u.X[boss] - X, u.Z[boss] - Z) <= reach)))
                Cast(HeroSkill.R);
            if (SkillError(HeroSkill.Q) == null)
            {
                if (qTarget >= 0 && Windup == 0)
                {
                    Target = qTarget;
                    TargetGeneration = u.Generation[qTarget];
                    Cast(HeroSkill.Q);
                }
                else if (TargetValid() && JsMath.Hypot(u.X[Target] - X, u.Z[Target] - Z) <= Reach()
                    && (u.Boss[Target] != 0 || u.Hp[Target] <= QKillThreshold(Target)))
                    Cast(HeroSkill.Q);
            }
            int wi = special >= 0 ? special : TargetValid() ? Target : -1;
            if (wi >= 0)
            {
                var wp = HeroSkillParams.Enemy(wi, u.Generation[wi]);
                if (SkillError(HeroSkill.W, wp) == null) Cast(HeroSkill.W, wp);
            }
            if (Cooldowns[(int)HeroSkill.E] <= 0)
            {
                int best = -1, bestCount = 0;
                for (int j = 0; j < candidates; j++)
                {
                    int i = _zoneCandidates[j];
                    if (u.Active[i] == 0) continue;
                    int count = 0;
                    s.Nearby(u.X[i], u.Z[i], h.E.Radius, _ => count++);
                    if (count > bestCount)
                    {
                        best = i;
                        bestCount = count;
                    }
                }
                if (boss >= 0 && bestCount < h.Auto.Cluster) best = boss;
                bool reserveQ = QReady > 0 && TargetValid() && u.Hp[Target] <= QKillThreshold(Target);
                if (!reserveQ && best >= 0 && (bestCount >= h.Auto.Cluster || best == boss))
                    Cast(HeroSkill.E, HeroSkillParams.Point(u.X[best], u.Z[best]));
            }
        }

        private void AutoSpecial(double dt)
        {
            AutoTimer -= dt;
            if (AutoTimer > 0) return;
            var h = Def;
            AutoTimer = h.Auto.Interval;
            if (Id == HeroId.Duelist && WTime > 0) return;
            if (Id == HeroId.Duelist && Hp / MaxHp <= h.Auto.LowHealth && SkillError(HeroSkill.W) == null)
            {
                CastSpecial(HeroSkill.W);
                return;
            }
            if (!TargetValid()) return;
            var u = _sim.Units;
            int i = Target;
            double d = JsMath.Hypot(u.X[i] - X, u.Z[i] - Z);
            if (d > Reach()) return;
            int close = 0;
            _sim.Nearby(X, Z, h.Reach, _ => close++);
            if ((u.Boss[i] != 0 || u.Siege[i] != 0 || close >= h.Auto.Cluster || Hp / MaxHp <= h.Auto.LowHealth) && SkillError(HeroSkill.R) == null)
                CastSpecial(HeroSkill.R);
            var buff = Id == HeroId.Duelist ? HeroSkill.E : HeroSkill.W;
            if (SkillError(buff) == null) CastSpecial(buff);
            // 리아의 밀쳐내기는 가까운 위협에만 쓴다.
            if (Id == HeroId.Ranger && d <= 2)
            {
                var p = HeroSkillParams.Enemy(i, u.Generation[i]);
                if (SkillError(HeroSkill.E, p) == null) CastSpecial(HeroSkill.E, p);
            }
            if (SkillError(HeroSkill.Q) == null) CastSpecial(HeroSkill.Q);
        }

        public void Tick(double dt)
        {
            var h = Def;
            if (!Enabled) return;
            var s = _sim;
            var u = s.Units;
            foreach (var k in SkillKeys)
                Cooldowns[(int)k] = Math.Max(0, Cooldowns[(int)k] - dt * (k == HeroSkill.Q && RTime > 0 ? h.R.QRecovery : 1));
            QReady = Math.Max(0, QReady - dt);
            Attack = Math.Max(0, Attack - dt);
            Moving = false;
            Blocked = false;
            for (int b = 0; b < BlockIds.Length; b++) BlockIds[b] = -1;
            bool channel = Id == HeroId.Duelist && WTime > 0 && Hp > 0;
            if (channel && s.State == GameState.Battle) Hp = Math.Min(MaxHp, Hp + h.W.HealPerSecond * Math.Min(dt, WTime));
            WTime = Math.Max(0, WTime - dt);
            ETime = Math.Max(0, ETime - dt);
            if (Zone.Remaining > 0)
            {
                double elapsed = Math.Min(dt, Zone.Remaining);
                if (s.State == GameState.Battle) s.Nearby(Zone.X, Zone.Z, h.E.Radius, i => s.DamageUnit(i, h.E.Dps * elapsed));
                Zone.Remaining = Math.Max(0, Zone.Remaining - dt);
            }
            if (RTime > 0)
            {
                double elapsed = Math.Min(dt, RTime);
                if (Id == HeroId.Guardian && s.State == GameState.Battle) s.Nearby(X, Z, h.R.Radius, i => s.DamageUnit(i, h.R.Dps * elapsed));
                RTime = Math.Max(0, RTime - dt);
                if (RTime == 0) EndR();
            }
            if (Hp <= 0)
            {
                Revive = Math.Max(0, Revive - dt);
                if (Revive <= 0) Respawn();
                return;
            }
            if (channel)
            {
                Windup = 0;
                return;
            }
            EnsureField();
            if (s.State != GameState.Battle || Marching)
            {
                Target = -1;
                Windup = 0;
                Route(dt);
                return;
            }
            if (!TargetValid())
            {
                if (Windup > 0) LastAttack = -1e6;
                Target = -1;
                Windup = 0;
            }
            if (Target < 0) Acquire();
            AutoCast(dt);
            if (!TargetValid())
            {
                Target = -1;
                Windup = 0;
                Acquire();
            }
            if (Id == HeroId.Duelist && WTime > 0) return;
            if (Target >= 0)
            {
                int i = Target;
                double d = JsMath.Hypot(u.X[i] - X, u.Z[i] - Z);
                Facing = Math.Atan2(u.X[i] - X, u.Z[i] - Z);
                if (d > Reach())
                {
                    if (Windup > 0) LastAttack = -1e6;
                    Windup = 0;
                    Step(u.X[i], u.Z[i], dt);
                }
                else if (Windup > 0)
                {
                    Windup = Math.Max(0, Windup - dt);
                    if (Windup == 0) Hit(i);
                }
                else if (Attack <= 0)
                {
                    double speed = RTime > 0 ? h.R.AttackSpeed ?? 1 : 1;
                    Attack = h.Interval / speed;
                    Windup = AttackWindup = h.Windup / speed;
                    AttackFacing = Facing;
                    LastAttack = s.Time;
                }
            }
            else Route(dt);
            if (!Marching && h.BlockCount > 0)
            {
                int count = 0;
                var infantry = s.Infantry;
                s.Nearby(X, Z, Reach(), i =>
                {
                    if (count >= h.BlockCount || u.IsSpecial(i) || !WalkField.ClearSegment(s, X, Z, u.X[i], u.Z[i])) return;
                    int slot = infantry.Owner[i];
                    var soldier = slot >= 0 && slot < infantry.Soldiers.Length ? infantry.Soldiers[slot] : null;
                    if (soldier != null && soldier.Hp > 0 && soldier.Target == i && soldier.TargetGeneration == u.Generation[i]) return;
                    BlockIds[count] = i;
                    BlockGenerations[count++] = u.Generation[i];
                });
            }
        }

        private void Hit(int i)
        {
            var s = _sim;
            var u = s.Units;
            var h = Def;
            LastImpact = s.Time;
            ImpactX = u.X[i];
            ImpactZ = u.Z[i];
            if (Id == HeroId.Ranger)
            {
                if (ComboTarget != i || ComboGeneration != u.Generation[i])
                {
                    ComboTarget = i;
                    ComboGeneration = u.Generation[i];
                    ComboHits = 0;
                }
                ComboHits++;
                bool proc = ComboHits >= (WTime > 0 ? h.W.Hits : h.Passive.Hits);
                double bonus = proc
                    ? Math.Min(h.Passive.MaxBonus, h.Passive.Flat + u.MaxHp[i] * h.Passive.HealthFraction) * (WTime > 0 ? h.W.BonusMultiplier : 1)
                    : 0;
                s.DamageUnit(i, h.Damage + (RTime > 0 ? h.R.Bonus : 0) + bonus, 0, X, Z);
                RecordShot(i);
                if (proc)
                {
                    ComboHits = 0;
                    LastEmpowered = LastProc = s.Time;
                    ProcX = u.X[i];
                    ProcZ = u.Z[i];
                }
                return;
            }
            if (Id == HeroId.Duelist)
            {
                s.DamageUnit(i, h.Damage + (ETime > 0 ? h.E.Bonus : 0), 0, X, Z);
                return;
            }
            bool q = QReady > 0;
            double before = u.Hp[i];
            bool elite = u.IsSpecial(i) || u.Role[i] != 0;
            s.DamageUnit(i, h.Damage + (q ? h.Q.Bonus + Stacks : 0), 0, X, Z);
            double actual = Math.Min(before, Math.Max(0, before - u.Hp[i]));
            Hp = Math.Min(MaxHp, Hp + actual * h.Lifesteal);
            if (q)
            {
                QReady = 0;
                LastEmpowered = s.Time;
                ImpactX = u.X[i];
                ImpactZ = u.Z[i];
                if (u.Active[i] == 0)
                {
                    int gain = u.Role[i] == 5 ? 0 : elite ? h.Q.EliteStacks : h.Q.NormalStacks;
                    LastStackGain = Math.Min(gain, h.MaxStacks - Stacks);
                    Stacks += LastStackGain;
                    LastStackAt = s.Time;
                }
            }
        }

        private void RecordShot(int i)
        {
            LastShot = _sim.Time;
            ShotStartX = X;
            ShotStartZ = Z;
            ShotX = _sim.Units.X[i];
            ShotZ = _sim.Units.Z[i];
        }

        private CommandResult CastSpecial(HeroSkill key, HeroSkillParams p = default)
        {
            string error = SkillError(key, p);
            if (error != null) return CommandResult.Fail(error);
            var s = _sim;
            var u = s.Units;
            var h = Def;
            int i = Target;
            Cooldowns[(int)key] = h.Skill(key).Cooldown;
            var visual = RecordCast(key, p);
            if (Id == HeroId.Duelist) WTime = 0;
            if (key == HeroSkill.W)
            {
                WTime = h.W.Duration;
                if (Id == HeroId.Duelist)
                {
                    Marching = false;
                    Windup = 0;
                    LastAttack = -1e6;
                }
                return CommandResult.Success;
            }
            if (key == HeroSkill.R)
            {
                RTime = h.R.Duration;
                Attack = 0;
                return CommandResult.Success;
            }
            if (key == HeroSkill.E && Id == HeroId.Duelist)
            {
                ETime = h.E.Duration;
                return CommandResult.Success;
            }
            if (key == HeroSkill.E)
            {
                PushShot(p.Target.Value);
                return CommandResult.Success;
            }
            LastEmpowered = s.Time;
            ImpactX = X;
            ImpactZ = Z;
            if (Id == HeroId.Duelist)
            {
                // 선택한 대상을 먼저, 이어서 주변 대상을 같은 피해 경로로 처리한다.
                int count = 1;
                visual.Points[0] = u.X[i];
                visual.Points[1] = u.Z[i];
                s.DamageUnit(i, h.Q.Damage, 0, X, Z);
                s.Nearby(X, Z, h.Q.Radius, j =>
                {
                    if (j == i || count >= h.Q.MaxTargets || !WalkField.ClearSegment(s, X, Z, u.X[j], u.Z[j])) return;
                    visual.Points[count * 2] = u.X[j];
                    visual.Points[count * 2 + 1] = u.Z[j];
                    s.DamageUnit(j, h.Q.Damage, 0, X, Z);
                    count++;
                });
                visual.Count = count;
            }
            else
            {
                double dx = X - u.X[i], dz = Z - u.Z[i];
                double length = JsMath.Hypot(dx, dz);
                double nx = length > .001 ? dx / length : -Math.Sin(Facing);
                double nz = length > .001 ? dz / length : -Math.Cos(Facing);
                double x0 = X, z0 = Z;
                for (double d = .1; d <= h.Q.Distance + .001; d += .1)
                {
                    double px = x0 + nx * d, pz = z0 + nz * d;
                    if (!WalkField.ClearSegment(s, X, Z, px, pz)) break;
                    X = px;
                    Z = pz;
                }
                GoalX = JsMath.Round(X);
                GoalZ = JsMath.Round(Z);
                _revision = -1;
                Facing = Math.Atan2(u.X[i] - X, u.Z[i] - Z);
                RecordShot(i);
                s.DamageUnit(i, h.Q.Damage, 0, X, Z);
                visual.EndX = X;
                visual.EndZ = Z;
                ImpactX = u.X[i];
                ImpactZ = u.Z[i];
            }
            return CommandResult.Success;
        }

        private void PushShot(int i)
        {
            var s = _sim;
            var u = s.Units;
            var e = Def.E;
            RecordShot(i);
            s.DamageUnit(i, e.Damage, 0, X, Z);
            if (u.Active[i] == 0) return;
            if (u.Boss[i] != 0)
            {
                if (u.Slow[i] <= 0 || e.BossSlow <= u.SlowFactor[i])
                {
                    u.Slow[i] = Math.Max(u.Slow[i], e.BossSlowDuration);
                    u.SlowFactor[i] = e.BossSlow;
                }
                return;
            }
            double x = u.X[i], z = u.Z[i];
            double dx = x - X, dz = z - Z;
            double length = JsMath.Hypot(dx, dz);
            double nx = length > .001 ? dx / length : Math.Sin(Facing);
            double nz = length > .001 ? dz / length : Math.Cos(Facing);
            bool wall = false;
            for (double d = .1; d <= e.Distance + .001; d += .1)
            {
                double px = x + nx * d, pz = z + nz * d;
                if (!WalkField.ClearSegment(s, u.X[i], u.Z[i], px, pz))
                {
                    double cx = JsMath.Round(px), cz = JsMath.Round(pz);
                    wall = cx >= 0 && cz >= 0 && cx < N && cz < N && s.Occupancy[(int)cz * N + (int)cx] != 0;
                    break;
                }
                u.X[i] = px;
                u.Z[i] = pz;
            }
            var cast = SkillCasts[(int)HeroSkill.E];
            cast.EndX = u.X[i];
            cast.EndZ = u.Z[i];
            cast.Wall = wall;
            if (wall)
            {
                s.DamageUnit(i, e.WallDamage);
                if (u.Active[i] != 0)
                {
                    u.Stun[i] = Math.Max(u.Stun[i], e.Stun);
                    u.Cast[i] = 0;
                    u.CastTarget[i] = 0;
                    u.Attacking[i] = 0;
                }
            }
            LastEmpowered = s.Time;
            ImpactX = u.X[i];
            ImpactZ = u.Z[i];
            s.IndexUnits();
        }

        /// <summary>영웅이 붙잡은 적이면 true(이번 Tick 이동하지 않음).</summary>
        public bool Blocks(int i)
        {
            var h = Def;
            var u = _sim.Units;
            if (!Enabled || Hp <= 0 || Marching) return false;
            for (int j = 0; j < h.BlockCount; j++)
            {
                if (BlockIds[j] == i && BlockGenerations[j] == u.Generation[i] && JsMath.Hypot(u.X[i] - X, u.Z[i] - Z) <= Reach())
                {
                    u.Attacking[i] = 1;
                    u.Facing[i] = Math.Atan2(X - u.X[i], Z - u.Z[i]);
                    return true;
                }
            }
            return false;
        }

        public void Hurt(double damage)
        {
            var h = Def;
            if (!Enabled || Hp <= 0 || !JsMath.IsFinite(damage) || damage <= 0) return;
            double factor = Id == HeroId.Duelist && WTime > 0 ? 1 - h.W.DamageReduction
                : Id == HeroId.Guardian && RTime > 0 ? 1 - h.R.DamageReduction
                : 1;
            Hp = Math.Max(0, Hp - damage * factor);
            LastHit = _sim.Time;
            if (Hp == 0)
            {
                DeathAt = _sim.Time;
                Revive = h.ReviveSeconds;
                RTime = 0;
                WTime = 0;
                ETime = 0;
                ComboHits = 0;
                MaxHp = h.Hp;
                QReady = 0;
                Windup = 0;
                Target = -1;
                for (int b = 0; b < BlockIds.Length; b++) BlockIds[b] = -1;
            }
        }

        /// <summary>근처 적의 공격을 받는다. 반경은 웹과 같이 카룬 기본 사거리를 쓴다.</summary>
        public void ReceiveAttacks()
        {
            if (!Enabled || Hp <= 0) return;
            var s = _sim;
            var u = s.Units;
            var infantry = s.Infantry;
            s.Nearby(X, Z, Base.Reach, i =>
            {
                if (Hp <= 0 || u.Attack[i] > 0 || u.Cast[i] > 0 || u.Stun[i] > 0 || !WalkField.ClearSegment(s, X, Z, u.X[i], u.Z[i])) return;
                int slot = infantry.Owner[i];
                var a = slot >= 0 && slot < infantry.Soldiers.Length ? infantry.Soldiers[slot] : null;
                if (a != null && a.Hp > 0 && a.Target == i && a.TargetGeneration == u.Generation[i]
                    && JsMath.Hypot(a.X - u.X[i], a.Z - u.Z[i]) <= GameConfig.Infantry.Reach)
                    return;
                Hurt(GameConfig.Monster.Damage * (u.Boss[i] != 0 ? 7 : u.Siege[i] != 0 ? GameConfig.SiegeMonster.DamageMultiplier : 1));
                u.Attack[i] = u.Siege[i] != 0 ? GameConfig.SiegeMonster.AttackInterval : GameConfig.Monster.AttackInterval;
                u.LastAttack[i] = s.Time;
                u.Attacking[i] = 1;
                u.Facing[i] = Math.Atan2(X - u.X[i], Z - u.Z[i]);
            });
        }

        public void Preparation()
        {
            ResetPresentation();
            if (RTime > 0) EndR();
            Zone.Remaining = 0;
            WTime = 0;
            ETime = 0;
            ComboHits = 0;
            QReady = 0;
            Target = -1;
            Windup = 0;
            for (int b = 0; b < BlockIds.Length; b++) BlockIds[b] = -1;
            if (Hp > 0) Hp = MaxHp;
        }

        public bool Occupies(int x, int z) => Enabled && Hp > 0 && JsMath.Round(X) == x && JsMath.Round(Z) == z;

        /// <summary>쇠약의 낙인(카룬 W)으로 줄어든 이동·공격 속도 배율.</summary>
        public static double WitherFactor(EnemyUnits units, int i, bool moveFactor)
        {
            if (units.Wither[i] <= 0) return 1;
            var w = GameConfig.Hero.W;
            double progress = .35 + .65 * (1 - units.Wither[i] / w.Duration);
            double strength = units.Boss[i] != 0 ? w.BossStrength : 1;
            return 1 - (1 - (moveFactor ? w.MoveFactor : w.AttackFactor)) * progress * strength;
        }
    }
}
