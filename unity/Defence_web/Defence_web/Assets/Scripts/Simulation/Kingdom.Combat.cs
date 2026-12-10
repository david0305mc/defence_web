using System;

namespace DefenceWeb.Simulation
{
    public sealed partial class Kingdom
    {
        private int SelectTarget(Building b, double px, double pz, double range)
        {
            var u = Units;
            var priority = b.TargetPriority;
            int target = -1;
            double best = double.PositiveInfinity, tie = double.PositiveInfinity;
            Nearby(px, pz, range, i =>
            {
                double ddx = u.X[i] - px, ddz = u.Z[i] - pz;
                double distance = ddx * ddx + ddz * ddz;
                double score;
                if (priority == TargetPriority.Strongest) score = -u.Hp[i];
                else if (priority == TargetPriority.Ranged) score = u.Ranged[i] != 0 || u.Role[i] == 1 ? 0 : 1;
                else if (priority == TargetPriority.Nearest) score = distance;
                else
                {
                    double kx = u.X[i] - 12, kz = u.Z[i] - 12;
                    score = kx * kx + kz * kz;
                }
                if (score < best || (score == best && (distance < tie || (distance == tie && i < target))))
                {
                    target = i;
                    best = score;
                    tie = distance;
                }
            });
            return target;
        }

        /// <summary>점(x,z)과 건물 외곽 사이 거리의 제곱.</summary>
        public double BuildingDistanceSquared(Building b, double x, double z)
        {
            int size = b.Size;
            double dx = Math.Max(Math.Max(b.X - .5 - x, 0), x - (b.X + size - .5));
            double dz = Math.Max(Math.Max(b.Z - .5 - z, 0), z - (b.Z + size - .5));
            return dx * dx + dz * dz;
        }

        private Building RangedTarget(double x, double z)
        {
            double r = GameConfig.RangedMonster.Range;
            Building target = null;
            double best = r * r;
            // 적마다 모든 건물을 보지 않고 점유 격자 주변만 검사한다.
            int z0 = Math.Max(0, (int)Math.Floor(z - r)), z1 = Math.Min(N - 1, (int)Math.Ceiling(z + r));
            int x0 = Math.Max(0, (int)Math.Floor(x - r)), x1 = Math.Min(N - 1, (int)Math.Ceiling(x + r));
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    var b = Lookup(Occupancy[cz * N + cx]);
                    if (b == null || b.Hp <= 0) continue;
                    double distance = BuildingDistanceSquared(b, x, z);
                    if (distance < best || (distance == best && (target == null || b.Id < target.Id)))
                    {
                        target = b;
                        best = distance;
                    }
                }
            }
            return target;
        }

        private bool LaunchStone(int i, Building b)
        {
            Stone p = null;
            foreach (var s in Stones)
            {
                if (!s.Active) { p = s; break; }
            }
            if (p == null) return false;
            var u = Units;
            p.Active = true;
            p.Age = 0;
            p.Target = b.Id;
            p.FromX = u.X[i];
            p.FromZ = u.Z[i];
            p.X = u.CastX[i];
            p.Z = u.CastZ[i];
            PendingStones++;
            return true;
        }

        private void TickStones(double dt)
        {
            foreach (var p in Stones)
            {
                if (!p.Active) continue;
                p.Age += dt;
                if (p.Age + 1e-6 < GameConfig.RangedMonster.Flight) continue;
                p.Active = false;
                PendingStones--;
                var b = Lookup(p.Target);
                if (b != null && b.Hp > 0) DamageBuilding(b, GameConfig.RangedMonster.Damage);
                if (Events.Count < 140) Events.Add(new SimEvent { Type = SimEventType.StoneImpact, X = p.X, Z = p.Z });
            }
        }

        /// <summary>보스 내려찍기와 투석병 원거리 공격. true면 이번 Tick 이동하지 않는다.</summary>
        private bool TickSpecial(int i, double dt)
        {
            var u = Units;
            u.SpecialCooldown[i] = Math.Max(0, u.SpecialCooldown[i] - dt);
            u.ScanCooldown[i] = Math.Max(0, u.ScanCooldown[i] - dt);
            if (u.Ranged[i] != 0 && u.Cast[i] > 0 && !(Lookup(u.CastTarget[i])?.Hp > 0))
            {
                u.Cast[i] = 0;
                u.CastTarget[i] = 0;
                u.Attack[i] = GameConfig.RangedMonster.Interval;
            }
            if (u.Cast[i] > 0)
            {
                u.Attacking[i] = 1;
                u.Cast[i] = Math.Max(0, u.Cast[i] - dt);
                if (u.Cast[i] > 1e-6) return true;
                u.Cast[i] = 0;
                if (u.Ranged[i] != 0)
                {
                    var target = Lookup(u.CastTarget[i]);
                    if (target != null && target.Hp > 0 && !LaunchStone(i, target))
                    {
                        u.Cast[i] = GameConfig.Tick;
                        return true;
                    }
                    u.Attack[i] = GameConfig.RangedMonster.Interval;
                }
                else
                {
                    double cx = u.CastX[i], cz = u.CastZ[i];
                    Infantry?.Blast(cx, cz, GameConfig.BossSlam.Radius, GameConfig.BossSlam.Damage);
                    if (Hero != null && JsMath.Hypot(Hero.X - cx, Hero.Z - cz) <= GameConfig.BossSlam.Radius) Hero.Hurt(GameConfig.BossSlam.Damage);
                    double radius2 = GameConfig.BossSlam.Radius * GameConfig.BossSlam.Radius;
                    foreach (var b in Buildings)
                        if (b.Hp > 0 && BuildingDistanceSquared(b, cx, cz) <= radius2) DamageBuilding(b, GameConfig.BossSlam.Damage);
                    u.SpecialCooldown[i] = GameConfig.BossSlam.Cooldown;
                    u.Attack[i] = GameConfig.Monster.AttackInterval;
                    if (Events.Count < 140) Events.Add(new SimEvent { Type = SimEventType.Slam, X = cx, Z = cz });
                }
                u.LastAttack[i] = Time;
                return true;
            }
            if (u.Ranged[i] == 0) return false;
            var tb = Lookup(u.CastTarget[i]);
            double range2 = GameConfig.RangedMonster.Range * GameConfig.RangedMonster.Range;
            if (tb == null || tb.Hp <= 0 || BuildingDistanceSquared(tb, u.X[i], u.Z[i]) > range2)
            {
                tb = null;
                if (u.ScanCooldown[i] <= 0)
                {
                    tb = RangedTarget(u.X[i], u.Z[i]);
                    u.CastTarget[i] = tb?.Id ?? 0;
                    u.ScanCooldown[i] = GameConfig.RangedMonster.ScanInterval;
                }
            }
            if (tb == null) return false;
            int size = tb.Size;
            u.Attacking[i] = 1;
            u.Facing[i] = Math.Atan2(tb.X + (size - 1) / 2d - u.X[i], tb.Z + (size - 1) / 2d - u.Z[i]);
            if (u.Attack[i] <= 0)
            {
                u.Cast[i] = GameConfig.RangedMonster.Windup;
                u.CastX[i] = tb.X + (size - 1) / 2d;
                u.CastZ[i] = tb.Z + (size - 1) / 2d;
            }
            return true;
        }

        public bool StartWave()
        {
            if (State != GameState.Preparation || CampaignComplete || Wave > GameConfig.MaxWaves) return false;
            WaveSpawns = Simulation.WaveSpawns.Plan(WaveConfig, Random);
            State = GameState.Battle;
            Result = null;
            Spawned = 0;
            SpawnTimer = 0;
            WaveKills = 0;
            Version++;
            return true;
        }

        public bool Spawn(bool boss = false, bool siege = false, bool ranged = false, double? lane = null) =>
            Spawn(boss, siege, ranged, lane, WaveConfig.Fronts[0]);

        /// <summary>적 하나를 빈 슬롯에 만든다. 슬롯이 없으면 false.</summary>
        public bool Spawn(bool boss, bool siege, bool ranged, double? lane, Front front, byte role = 0)
        {
            if (SpawnHook != null) return SpawnHook(boss, siege, ranged, lane, front);
            return SpawnCore(boss, siege, ranged, lane, front, role);
        }

        /// <summary>테스트에서 출현을 가로채기 위한 훅. 원래 동작은 SpawnCore.</summary>
        public Func<bool, bool, bool, double?, Front, bool> SpawnHook;

        public bool SpawnCore(bool boss, bool siege, bool ranged, double? lane, Front front, byte role = 0)
        {
            if (Free.Count == 0 || (role == 4 && _splitReserved + 2 > GameConfig.Capacity * 2)) return false;
            int i = Free[Free.Count - 1];
            Free.RemoveAt(Free.Count - 1);
            var u = Units;
            u.Active[i] = 1;
            u.Wither[i] = 0;
            u.Stun[i] = 0;
            u.Boss[i] = (byte)(boss ? 1 : 0);
            u.Siege[i] = (byte)(!boss && siege ? 1 : 0);
            u.Ranged[i] = (byte)(!boss && !siege && ranged ? 1 : 0);
            u.RetaliateTarget[i] = 0;
            u.RetaliateUntil[i] = 0;
            u.RetaliateReadyAt[i] = 0;
            u.Cast[i] = 0;
            u.CastTarget[i] = 0;
            u.CastX[i] = 0;
            u.CastZ[i] = 0;
            u.SpecialCooldown[i] = GameConfig.BossSlam.InitialCooldown;
            u.ScanCooldown[i] = i % 12 * GameConfig.Tick;
            u.Attacking[i] = 0;
            u.LastAttack[i] = -1e6;
            u.Facing[i] = 0;
            unchecked { u.Generation[i]++; }
            double spread = lane ?? (6 + Random() * 12);
            u.X[i] = front == Front.West ? 1 : front == Front.East ? 23 : spread;
            u.Z[i] = front == Front.North ? 1 : spread;
            bool special = boss || u.Siege[i] != 0 || u.Ranged[i] != 0;
            double multiplier = boss ? 16 : u.Siege[i] != 0 ? GameConfig.SiegeMonster.HpMultiplier : u.Ranged[i] != 0 ? GameConfig.RangedMonster.HpMultiplier : 1;
            u.MaxHp[i] = (special ? GameConfig.SpecialMonsterBase.Hp : GameConfig.Monster.Hp) * WaveConfig.HpScale * multiplier;
            u.Hp[i] = u.MaxHp[i];
            u.LastHit[i] = -1;
            u.Slow[i] = 0;
            u.SlowFactor[i] = 1;
            u.Attack[i] = 0;
            u.Phase[i] = Random() * 6.28;
            ConfigureRole(i, boss || siege || ranged ? (byte)0 : role);
            Alive++;
            return true;
        }

        /// <summary>공간 버킷(2칸 단위)에 활성 적을 다시 넣는다.</summary>
        public void IndexUnits()
        {
            for (int k = 0; k < _head.Length; k++) _head[k] = -1;
            var u = Units;
            int s = BucketSide;
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                if (u.Active[i] == 0) continue;
                int x = Math.Max(0, Math.Min(s - 1, (int)(u.X[i] / 2)));
                int z = Math.Max(0, Math.Min(s - 1, (int)(u.Z[i] / 2)));
                int b = z * s + x;
                _next[i] = _head[b];
                _head[b] = i;
            }
        }

        /// <summary>반경 r 안의 활성 적마다 fn을 호출한다. 마지막 IndexUnits 기준.</summary>
        public void Nearby(double x, double z, double r, Action<int> fn)
        {
            int s = BucketSide;
            var u = Units;
            int bz0 = Math.Max(0, (int)Math.Floor((z - r) / 2)), bz1 = Math.Min(s - 1, (int)Math.Floor((z + r) / 2));
            int bx0 = Math.Max(0, (int)Math.Floor((x - r) / 2)), bx1 = Math.Min(s - 1, (int)Math.Floor((x + r) / 2));
            double r2 = r * r;
            for (int bz = bz0; bz <= bz1; bz++)
            {
                for (int bx = bx0; bx <= bx1; bx++)
                {
                    int i = _head[bz * s + bx];
                    while (i != -1)
                    {
                        int next = _next[i];
                        if (u.Active[i] != 0)
                        {
                            double dx = u.X[i] - x, dz = u.Z[i] - z;
                            if (dx * dx + dz * dz <= r2) fn(i);
                        }
                        i = next;
                    }
                }
            }
        }

        public void DamageUnit(int i, double damage, int sourceId = 0, double? sourceX = null, double? sourceZ = null)
        {
            var u = Units;
            if (u.Active[i] == 0 || !JsMath.IsFinite(damage) || damage <= 0) return;
            damage = ShieldDamage(i, damage, sourceId, sourceX, sourceZ);
            damage *= Hero?.DamageMultiplier(u.X[i], u.Z[i]) ?? 1;
            if (damage > 0)
            {
                u.LastHit[i] = Time;
                DamageFeed.Record(u, i, Math.Min(u.Hp[i], damage), u.Hp[i] - damage, Time);
            }
            u.Hp[i] = u.Hp[i] - damage;
            if (u.Hp[i] > 0 && damage > 0 && sourceId != 0) Provoke(i, sourceId);
            if (u.Hp[i] <= 0)
            {
                QueueSplit(i);
                u.Active[i] = 0;
                Free.Add(i);
                Alive--;
                Kills++;
                WaveKills++;
                double mult = u.Boss[i] != 0 ? 12 : u.Siege[i] != 0 ? GameConfig.SiegeMonster.GoldMultiplier : u.Ranged[i] != 0 ? GameConfig.RangedMonster.GoldMultiplier : 1;
                Resources.Gold += u.Role[i] != 0 ? GameConfig.EnemyRoles[u.Role[i]].Gold : GameConfig.Monster.Gold * mult;
                if (Events.Count < 100) Events.Add(new SimEvent { Type = SimEventType.Death, X = u.X[i], Z = u.Z[i], Boss = u.Boss[i] != 0 });
            }
        }

        public void DamageBuilding(Building b, double damage)
        {
            if (b.Hp <= 0 || !JsMath.IsFinite(damage) || damage <= 0) return;
            b.LastHit = Time;
            b.Hp = Math.Max(0, b.Hp - damage);
            if (b.Hp == 0)
            {
                RebuildOccupancy();
                Version++;
                Events.Add(new SimEvent { Type = SimEventType.Ruin, X = CenterX(b), Z = CenterZ(b) });
            }
        }

        /// <summary>합성 타워에 맞은 일반 적이 일정 시간 그 타워를 노린다.</summary>
        private void Provoke(int i, int sourceId)
        {
            var u = Units;
            var b = Lookup(sourceId);
            if (u.Active[i] == 0 || u.IsSpecial(i) || u.Role[i] != 0 || u.RetaliateTarget[i] != 0 || Time < u.RetaliateReadyAt[i] || b == null || b.Hp <= 0
                || !TowerRules.IsFusionTower(b.Type)
                || BuildingDistanceSquared(b, u.X[i], u.Z[i]) > GameConfig.Retaliation.Radius * GameConfig.Retaliation.Radius)
                return;
            u.RetaliateTarget[i] = b.Id;
            u.RetaliateUntil[i] = Time + GameConfig.Retaliation.Duration;
        }

        private int RetaliationStep(int i, int cell, int fallback)
        {
            var u = Units;
            int id = u.RetaliateTarget[i];
            if (id == 0) return fallback;
            var b = Lookup(id);
            if (b != null && b.Hp > 0 && Time < u.RetaliateUntil[i]
                && BuildingDistanceSquared(b, u.X[i], u.Z[i]) <= GameConfig.Retaliation.Radius * GameConfig.Retaliation.Radius)
            {
                var route = RetaliationRoutes.Get(b.Id, b.X, b.Z, b.Size, Occupancy, OccupancyRevision);
                // 이번 Tick 재계산 예산을 다 쓰면 낡은 점유를 쓰지 않고 다음 Tick에 다시 시도한다.
                if (route == null) return fallback;
                if (route.Directions[cell] >= 0) return route.Directions[cell];
            }
            u.RetaliateTarget[i] = 0;
            u.RetaliateReadyAt[i] = Time + GameConfig.Retaliation.Cooldown;
            return fallback;
        }

        /// <summary>고정 Tick 진행. 웹 Kingdom.tick.</summary>
        public void Tick(double dt)
        {
            Time += dt;
            if (!Running || State == GameState.Result) return;
            for (int k = 0; k < Cooldowns.Length; k++) Cooldowns[k] = Math.Max(0, Cooldowns[k] - dt);
            foreach (var b in Buildings)
            {
                var p = b.Def.Production;
                if (p.HasValue && b.Hp > 0)
                {
                    foreach (var r in ResourceSet.All)
                        if (p.Value[r] != 0) Resources[r] += p.Value[r] * b.Level * dt;
                }
            }
            // 패배 후에도 수리와 경제를 회복할 수 있게 하는 작은 기본 수입.
            Resources.Gold += .35 * dt;
            Resources.Wood += .2 * dt;
            Resources.Stone += .12 * dt;
            if (State == GameState.Preparation)
            {
                Infantry.Tick(dt);
                Hero.Tick(dt);
                if (!CampaignComplete && !WaveConfig.Boss && Auto)
                {
                    Preparation -= dt;
                    if (Preparation <= 0) StartWave();
                }
                return;
            }
            if (State != GameState.Battle) return;
            if (Dirty) UpdateField();
            RetaliationRoutes.BeginTick();
            TickStones(dt);
            var w = WaveConfig;
            SpawnTimer -= dt;
            while (SpawnTimer <= 0 && Spawned < WaveSpawns.Count)
            {
                var entry = WaveSpawns[Spawned];
                if (!Spawn(entry.Boss, entry.Siege, entry.Ranged, entry.Lane, entry.Front, entry.Role))
                {
                    SpawnTimer = 0;
                    break;
                }
                Spawned++;
                SpawnTimer += entry.Delay;
            }
            IndexUnits();
            Infantry.Tick(dt);
            Hero.Tick(dt);
            TickEnemies(dt);
            IndexUnits();
            Hero.ReceiveAttacks();
            Infantry.ReceiveAttacks();
            TickTowers(dt);
            FlushSplits();
            if (Keep.Hp <= 0) Finish(false);
            else if (Spawned >= w.Count + (w.Boss ? 1 : 0) && Alive == 0 && PendingSplits == 0 && PendingStones == 0) Finish(true);
        }

        private void TickEnemies(double dt)
        {
            var u = Units;
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                if (u.Active[i] == 0) continue;
                u.Slow[i] = Math.Max(0, u.Slow[i] - dt);
                u.Attack[i] = Math.Max(0, u.Attack[i] - dt * Hero.WitherFactor(u, i, false));
                u.Wither[i] = Math.Max(0, u.Wither[i] - dt);
                u.Attacking[i] = 0;
                if (u.Stun[i] > 0)
                {
                    u.Stun[i] = Math.Max(0, u.Stun[i] - dt);
                    InterruptCharge(i);
                    continue;
                }
                if (Infantry.Blocks(i) || Hero.Blocks(i)) { InterruptCharge(i); continue; }
                if (TickEnemyRole(i, dt)) continue;
                if ((u.Ranged[i] != 0 || u.Boss[i] != 0) && TickSpecial(i, dt)) continue;
                int cx = Math.Max(0, Math.Min(N - 1, JsMath.RoundToInt(u.X[i])));
                int cz = Math.Max(0, Math.Min(N - 1, JsMath.RoundToInt(u.Z[i])));
                int cell = cz * N + cx;
                int next = RetaliationStep(i, cell, Directions[cell]);
                if (next < 0) next = cell;
                int tx = next % N, tz = next / N;
                int occupant = Occupancy[next] != 0 ? Occupancy[next] : Occupancy[cell];
                var blocking = ById(occupant);
                if (blocking != null && blocking.Hp > 0)
                {
                    int s = blocking.Size;
                    double ax = Math.Max(blocking.X - .5, Math.Min(blocking.X + s - .5, u.X[i]));
                    double az = Math.Max(blocking.Z - .5, Math.Min(blocking.Z + s - .5, u.Z[i]));
                    double bdx = ax - u.X[i], bdz = az - u.Z[i];
                    double dist = JsMath.Hypot(bdx, bdz);
                    if (dist < .66)
                    {
                        if (u.Ranged[i] != 0) continue;
                        u.Attacking[i] = 1;
                        u.Facing[i] = Math.Atan2(blocking.X + (s - 1) / 2d - u.X[i], blocking.Z + (s - 1) / 2d - u.Z[i]);
                        if (u.Boss[i] != 0 && u.SpecialCooldown[i] <= 0)
                        {
                            u.Cast[i] = GameConfig.BossSlam.Windup;
                            u.CastX[i] = blocking.X + (s - 1) / 2d;
                            u.CastZ[i] = blocking.Z + (s - 1) / 2d;
                            u.CastTarget[i] = blocking.Id;
                            continue;
                        }
                        if (u.Attack[i] <= 0)
                        {
                            double mult = u.Boss[i] != 0 ? 7
                                : u.Siege[i] != 0 ? (blocking.Type == BuildingType.Wall ? GameConfig.SiegeMonster.WallDamageMultiplier : GameConfig.SiegeMonster.DamageMultiplier)
                                : 1;
                            DamageBuilding(blocking, GameConfig.Monster.Damage * mult);
                            u.Attack[i] = u.Siege[i] != 0 ? GameConfig.SiegeMonster.AttackInterval : GameConfig.Monster.AttackInterval;
                            u.LastAttack[i] = Time;
                        }
                        continue;
                    }
                }
                double dx = tx - u.X[i], dz = tz - u.Z[i];
                double length = JsMath.Hypot(dx, dz);
                if (length < .01) continue;
                u.Facing[i] = Math.Atan2(dx, dz);
                bool special = u.IsSpecial(i);
                double baseSpeed = special ? GameConfig.SpecialMonsterBase.Speed : GameConfig.Monster.Speed;
                double roleSpeed = u.Boss[i] != 0 ? .68 : u.Siege[i] != 0 ? GameConfig.SiegeMonster.SpeedMultiplier : u.Ranged[i] != 0 ? GameConfig.RangedMonster.SpeedMultiplier : 1;
                double speed = (u.Role[i] != 0 ? GameConfig.EnemyRoles[u.Role[i]].Speed : baseSpeed * roleSpeed) * Math.Min(u.Slow[i] > 0 ? u.SlowFactor[i] : 1, Hero.WitherFactor(u, i, true));
                double step = Math.Min(length, speed * dt);
                // 공유 경로가 파괴 직후 낡았더라도 이동 전에 점유를 확인한다.
                double px = u.X[i] + dx / length * step, pz = u.Z[i] + dz / length * step;
                int idx = JsMath.RoundToInt(pz) * N + JsMath.RoundToInt(px);
                var occ = ById(idx >= 0 && idx < Occupancy.Length ? Occupancy[idx] : 0);
                if (occ == null || occ.Hp <= 0)
                {
                    u.X[i] = px;
                    u.Z[i] = pz;
                }
            }
        }

        private void TickTowers(double dt)
        {
            var u = Units;
            foreach (var b in Buildings)
            {
                if (b.Type == BuildingType.Barracks || b.Def.Range == 0 || b.Hp <= 0) continue;
                b.Cooldown -= dt;
                if (b.Cooldown > 0) continue;
                var d = CombatStats(b);
                double px = CenterX(b), pz = CenterZ(b);
                double range = d.Range;
                int target = SelectTarget(b, px, pz, range);
                if (target < 0)
                {
                    b.Cooldown = .12;
                    continue;
                }
                b.Target = target;
                b.TargetGeneration = u.Generation[target];
                b.Cooldown = d.Interval;
                double x = u.X[target], z = u.Z[target];
                int sourceId = b.Id;
                void Hit(int i)
                {
                    DamageUnit(i, d.Damage, sourceId);
                    if (u.Active[i] != 0 && d.Slow != 0 && (u.Slow[i] <= 0 || d.Slow <= u.SlowFactor[i] + 1e-6))
                    {
                        u.Slow[i] = d.SlowDuration;
                        u.SlowFactor[i] = d.Slow;
                    }
                }
                if (d.Pierce != 0)
                {
                    Hit(target);
                    int remaining = d.Pierce - 1;
                    double length = JsMath.Hypot(x - px, z - pz);
                    double ndx = length != 0 ? (x - px) / length : 0, ndz = length != 0 ? (z - pz) / length : 1;
                    Nearby(px, pz, range, i =>
                    {
                        if (i == target || remaining <= 0) return;
                        double rx = u.X[i] - px, rz = u.Z[i] - pz;
                        double along = rx * ndx + rz * ndz;
                        if (along >= 0 && Math.Abs(rx * ndz - rz * ndx) <= d.PierceWidth)
                        {
                            Hit(i);
                            remaining--;
                        }
                    });
                }
                else if (d.Splash != 0) Nearby(x, z, d.Splash, Hit);
                else Hit(target);
                if (Events.Count < 140)
                {
                    Events.Add(new SimEvent
                    {
                        Type = SimEventType.Shot,
                        Kind = b.Type,
                        BuildingId = b.Id,
                        FromX = px,
                        FromZ = pz,
                        X = x,
                        Z = z,
                        Rank = b.Rank,
                        Specialization = b.Specialization,
                        Splash = d.Splash,
                    });
                }
            }
        }

        public void Finish(bool win)
        {
            if (State != GameState.Battle) return;
            State = GameState.Result;
            double reward = win ? WaveConfig.Reward : 0;
            if (win) Resources.Gold += reward;
            else
            {
                Resources.Gold = Math.Max(60, Math.Floor(Resources.Gold * .9));
                Resources.Wood = Math.Max(40, Resources.Wood);
                Resources.Stone = Math.Max(25, Resources.Stone);
            }
            if (win && Wave == GameConfig.MaxWaves) CampaignComplete = true;
            Result = new BattleResult { Win = win, Reward = reward, Kills = WaveKills, Wave = Wave, Complete = win && Wave == GameConfig.MaxWaves };
            Version++;
        }

        /// <summary>결과 확인 후 준비 단계로 돌아간다. 웹 continue().</summary>
        public void Continue()
        {
            if (State != GameState.Result) return;
            bool win = Result.Win;
            if (win)
            {
                if (Wave == 10 || CampaignComplete) Auto = false;
                Wave = Math.Min(GameConfig.MaxWaves, Wave + 1);
            }
            if (!win)
            {
                foreach (var b in Buildings)
                    if (b.Type == BuildingType.Keep) b.Hp = b.MaxHp;
            }
            _splitRead = _splitReserved = PendingSplits = 0;
            Array.Clear(Units.Active, 0, Units.Active.Length);
            foreach (var p in Stones) p.Active = false;
            PendingStones = 0;
            ResetFree();
            Alive = 0;
            Spawned = 0;
            State = GameState.Preparation;
            Preparation = GameConfig.PreparationSeconds;
            Result = null;
            RebuildOccupancy();
            Infantry.Preparation();
            Hero.Preparation();
            Version++;
        }

        public CommandResult Skill(KingdomSkill type, double x = 0, double z = 0)
        {
            if (State != GameState.Battle) return CommandResult.Fail("전투 중에 사용할 수 있어요");
            if (Cooldowns[(int)type] > 0) return CommandResult.Fail("스킬이 아직 준비 중이에요");
            if (type == KingdomSkill.Meteor)
            {
                if (!JsMath.IsFinite(x) || !JsMath.IsFinite(z) || x < 0 || z < 0 || x >= N || z >= N) return CommandResult.Fail("지도 안을 선택해 주세요");
                IndexUnits();
                Nearby(x, z, GameConfig.Skills.Meteor.Radius, i => DamageUnit(i, GameConfig.Skills.Meteor.Damage));
                Events.Add(new SimEvent { Type = SimEventType.Meteor, X = x, Z = z });
            }
            else
            {
                foreach (var b in Buildings)
                    if (b.Hp > 0) b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * GameConfig.Skills.Repair.Heal);
                Events.Add(new SimEvent { Type = SimEventType.Repair, X = 12, Z = 12 });
            }
            Cooldowns[(int)type] = GameConfig.Skills.CooldownOf(type);
            Version++;
            return CommandResult.Success;
        }
    }
}
