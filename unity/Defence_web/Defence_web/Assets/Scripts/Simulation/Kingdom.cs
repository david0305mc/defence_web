using System;
using System.Collections.Generic;

namespace DefenceWeb.Simulation
{
    public sealed class KingdomOptions
    {
        /// <summary>난수. 기본은 System.Random.</summary>
        public RandomSource Random;
        public bool HeroEnabled = true;
        /// <summary>현재 시각(ms, Unix epoch). 저장 시각·오프라인 정산에 쓴다. 기본은 시스템 UTC 시각.</summary>
        public Func<double> NowMs;
    }

    public sealed class BattleResult
    {
        public bool Win;
        public double Reward;
        public int Kills;
        public int Wave;
        public bool Complete;

        public BattleResult Clone() => (BattleResult)MemberwiseClone();
    }

    public struct RallyPoint
    {
        public double X;
        public double Z;

        public RallyPoint(double x, double z)
        {
            X = x;
            Z = z;
        }
    }

    public sealed class BuildResult
    {
        public string Error;
        public Building Building;
        public bool Ok => Error == null;
    }

    public sealed class FusionPreview
    {
        public string Error;
        public Building Result;
        public ResourceSet Refund;
        public TowerStats Stats;
    }

    public sealed class FusionResult
    {
        public string Error;
        public Building Building;
        public ResourceSet Refund;
    }

    public sealed class RecoveryPlan
    {
        public List<Building> Buildings;
        public ResourceSet Cost;
        public string Error;
    }

    public sealed class RecoverAllResult
    {
        public string Error;
        public int Count;
    }

    public sealed class TowerMigration
    {
        public List<Building> Removed;
        public ResourceSet Refund;
    }

    /// <summary>
    /// 왕국 시뮬레이션: 경제·건설·웨이브·전투·저장 규칙. 웹 kingdom/dist/simulation.js의 Kingdom.
    /// UnityEngine을 참조하지 않는다. 화면은 이 객체의 상태를 읽고 명령 메서드를 호출한다.
    /// </summary>
    public sealed partial class Kingdom
    {
        private const int N = GameConfig.Size;

        public readonly RandomSource Random;
        private readonly Func<double> _nowMs;

        public readonly DamageFeed DamageFeed = new DamageFeed();
        public int OccupancyRevision;
        public readonly RetaliationRoutes RetaliationRoutes = new RetaliationRoutes(GameConfig.Size, GameConfig.Retaliation);

        public ResourceSet Resources = GameConfig.InitialResources;
        public List<Building> Buildings = new List<Building>();
        public int NextId = 1;
        public int Wave = 1;
        public int Territory = GameConfig.InitialTerritory;

        public GameState State = GameState.Preparation;
        public double Preparation = GameConfig.PreparationSeconds;
        public bool Running;
        public double Time;
        public double SpawnTimer;
        public int Spawned;
        public int Alive;
        public int Kills;
        public int WaveKills;
        public BattleResult Result;

        /// <summary>왕국 스킬 재사용 대기시간. 인덱스는 KingdomSkill.</summary>
        public readonly double[] Cooldowns = new double[2];
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public readonly int[] Occupancy = new int[N * N];
        public readonly Float32Buffer Field = new Float32Buffer(N * N);
        public readonly int[] Directions = new int[N * N];
        public bool Dirty = true;
        public int Version;
        public int SavedVersion;

        public readonly EnemyUnits Units = new EnemyUnits(GameConfig.Capacity);
        public readonly Stone[] Stones;
        public int PendingStones;
        private readonly Dictionary<int, Building> _buildingLookup = new Dictionary<int, Building>();

        public List<int> Free;
        public readonly int BucketSide = (int)Math.Ceiling(N / 2d);
        private readonly int[] _head;
        private readonly int[] _next = new int[GameConfig.Capacity];

        public RallyPoint Rally = new RallyPoint(12, 7);
        public bool Auto = true;
        public bool CampaignComplete;
        public ResourceSet? OfflineReward;
        public TowerMigration TowerMigration;
        public List<SpawnEntry> WaveSpawns;

        public Infantry Infantry;
        public Hero Hero;

        // restore에서 영웅 생성 전에 쓰는 임시 값
        private int _heroStacks;
        private bool _heroAutoSkills = true;
        private HeroId _heroSelected = HeroId.Guardian;

        private readonly MinHeap _heap = new MinHeap();

        public Kingdom(SaveData save = null, KingdomOptions options = null)
        {
            options ??= new KingdomOptions();
            Random = options.Random ?? RandomSources.FromSystem(new System.Random());
            _nowMs = options.NowMs ?? (() => (DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds);

            Stones = new Stone[GameConfig.EnemyProjectileCapacity];
            for (int i = 0; i < Stones.Length; i++) Stones[i] = new Stone();
            ResetFree();
            _head = new int[BucketSide * BucketSide];
            for (int i = 0; i < _head.Length; i++) _head[i] = -1;

            if (save != null) Restore(save);
            else InitialKingdom();
            RebuildOccupancy();
            UpdateField();
            Infantry = new Infantry(this);
            Hero = new Hero(this, _heroSelected, _heroStacks, options.HeroEnabled, _heroAutoSkills);
        }

        public double NowMs() => _nowMs();

        private void ResetFree()
        {
            Free = new List<int>(GameConfig.Capacity);
            for (int i = 0; i < GameConfig.Capacity; i++) Free.Add(GameConfig.Capacity - 1 - i);
        }

        private void InitialKingdom()
        {
            Add(BuildingType.Keep, 11, 11);
            Add(BuildingType.Archer, 8, 8);
            Add(BuildingType.Archer, 16, 8);
            Add(BuildingType.Cannon, 16, 15);
            Add(BuildingType.Frost, 8, 15);
            Add(BuildingType.Mine, 9, 16);
            Add(BuildingType.Lumber, 5, 12);
            Add(BuildingType.Quarry, 17, 12);
            Add(BuildingType.Barracks, 11, 7);
            foreach (int x in new[] { 8, 9, 10, 14, 15, 16 }) Add(BuildingType.Wall, x, 6);
            foreach (int z in new[] { 7, 8, 9, 10, 11 })
            {
                Add(BuildingType.Wall, 6, z);
                Add(BuildingType.Wall, 18, z);
            }
            Version++;
        }

        public Building Add(BuildingType type, int x, int z, int rotation = 0)
        {
            var d = GameConfig.Buildings[type];
            var b = new Building
            {
                Id = NextId++,
                Type = type,
                X = x,
                Z = z,
                Rotation = rotation,
                Level = 1,
                Rank = 1,
                Specialization = Specialization.None,
                Hp = d.Hp,
                MaxHp = d.Hp,
                Cooldown = Random() * .6,
                Target = -1,
                TargetGeneration = 0,
            };
            Buildings.Add(b);
            Dirty = true;
            return b;
        }

        public Building ById(int id)
        {
            foreach (var b in Buildings)
                if (b.Id == id) return b;
            return null;
        }

        /// <summary>점유 기준 조회(웹 buildingLookup). 마지막 RebuildOccupancy 시점의 목록이다.</summary>
        public Building Lookup(int id) => _buildingLookup.TryGetValue(id, out var b) ? b : null;

        public static double CenterX(Building b) => b.X + (b.Size - 1) / 2d;

        public static double CenterZ(Building b) => b.Z + (b.Size - 1) / 2d;

        public void RebuildOccupancy()
        {
            OccupancyRevision++;
            Array.Clear(Occupancy, 0, Occupancy.Length);
            _buildingLookup.Clear();
            foreach (var b in Buildings)
            {
                _buildingLookup[b.Id] = b;
                if (b.Hp > 0)
                {
                    int s = b.Size;
                    for (int z = b.Z; z < b.Z + s; z++)
                        for (int x = b.X; x < b.X + s; x++)
                            Occupancy[z * N + x] = b.Id;
                }
            }
            Dirty = true;
        }

        public bool Affordable(ResourceSet cost)
        {
            foreach (var r in ResourceSet.All)
                if (cost[r] != 0 && !(Resources[r] >= cost[r])) return false;
            return true;
        }

        public bool Pay(ResourceSet cost)
        {
            if (!Affordable(cost)) return false;
            foreach (var r in ResourceSet.All)
                if (cost[r] != 0) Resources[r] -= cost[r];
            return true;
        }

        public string Validate(BuildingType type, int x, int z, int ignore = 0)
        {
            if (State != GameState.Preparation) return "전투가 끝나면 건설할 수 있어요";
            var d = GameConfig.Buildings[type];
            int s = d.Size;
            if (x < 0 || z < 0 || x + s > N || z + s > N) return "지도를 벗어났어요";
            int border = GameConfig.EntranceBorder;
            if (x < border || z < border || x + s > N - border || z + s > N - border) return "적 진입로에는 건설·이동할 수 없어요";
            for (int dz = 0; dz < s; dz++)
            {
                for (int dx = 0; dx < s; dx++)
                {
                    int cx = x + dx, cz = z + dz;
                    if (Math.Abs(cx - 12) > Territory || Math.Abs(cz - 12) > Territory) return "영토를 확장하면 지을 수 있어요";
                    if (Hero != null && Hero.Occupies(cx, cz)) return "영웅이 서 있는 자리예요. 먼저 이동해 주세요";
                    if (Infantry != null)
                    {
                        foreach (var a in Infantry.Soldiers)
                            if (a.Hp > 0 && a.BarracksId != 0 && JsMath.Round(a.X) == cx && JsMath.Round(a.Z) == cz)
                                return "보병이 서 있는 자리예요. 집결지를 옮겨 주세요";
                    }
                    int id = Occupancy[cz * N + cx];
                    if (id != 0 && id != ignore) return "다른 건물이 있는 자리예요";
                    foreach (var b in Buildings)
                    {
                        if (b.Hp <= 0 && b.Id != ignore && cx >= b.X && cx < b.X + b.Size && cz >= b.Z && cz < b.Z + b.Size)
                            return "복구할 건물의 자리예요";
                    }
                }
            }
            return null;
        }

        public int TowerCount(BuildingType type)
        {
            int count = 0;
            foreach (var b in Buildings)
                if (b.Type == type) count++;
            return count;
        }

        public int TowerLimit(BuildingType type) => TowerRules.TowerLimit(type, Keep.Level);

        public string BuildError(BuildingType type, int x, int z)
        {
            return Validate(type, x, z) ?? LimitError(type) ?? (!Affordable(GameConfig.Buildings[type].Cost) ? "자원이 부족해요" : null);
        }

        public string LimitError(BuildingType type)
        {
            int count = TowerCount(type), limit = TowerLimit(type);
            if (count < limit) return null;
            return $"{GameConfig.Buildings[type].Name} {count}/{limit} · {(Keep.Level < 2 ? "성 Lv.2 강화로 한도 증가" : "최대 건설 한도")}";
        }

        public CommandResult SelectHero(HeroId id)
        {
            if (State != GameState.Preparation) return CommandResult.Fail("영웅 교체는 준비 중에만 가능해요");
            if (id == Hero.Id) return CommandResult.Success;
            if (!Hero.Enabled) return CommandResult.Fail("시험 모드에서는 영웅을 배치할 수 없어요");
            if (Hero.Home() < 0) return CommandResult.Fail("본부 옆에 영웅이 출전할 빈칸이 필요해요");
            Hero = new Hero(this, id, Hero.Stacks, true, Hero.AutoSkills);
            Version++;
            return CommandResult.Success;
        }

        public CommandResult MoveHero(double x, double z) => Hero.MoveTo(x, z);

        public CommandResult CastHeroSkill(HeroSkill key, HeroSkillParams p = default) => Hero.Cast(key, p);

        public CommandResult SetHeroAutoSkills(bool enabled) => Hero.SetAutoSkills(enabled);

        public CommandResult SetRally(double x, double z) => Infantry.SetRally(x, z);

        public BuildResult Build(BuildingType type, int x, int z, int rotation = 0)
        {
            string error = Validate(type, x, z);
            if (error != null) return new BuildResult { Error = error };
            if (type == BuildingType.Keep) return new BuildResult { Error = "본부는 하나만 지을 수 있어요" };
            string limit = LimitError(type);
            if (limit != null) return new BuildResult { Error = limit };
            if ((type == BuildingType.Mine || type == BuildingType.Lumber || type == BuildingType.Quarry || type == BuildingType.Barracks)
                && TowerCount(type) >= Keep.Level + 1)
                return new BuildResult { Error = "본부 레벨에 따른 건설 한도예요" };
            if (!Pay(GameConfig.Buildings[type].Cost)) return new BuildResult { Error = "자원이 부족해요" };
            var b = Add(type, x, z, rotation);
            RebuildOccupancy();
            Version++;
            return new BuildResult { Building = b };
        }

        public BuildResult Move(int id, int x, int z, int rotation)
        {
            var b = ById(id);
            if (b == null || b.Type == BuildingType.Keep || b.Hp <= 0) return new BuildResult { Error = "이 건물은 이동할 수 없어요" };
            string error = Validate(b.Type, x, z, id);
            if (error != null) return new BuildResult { Error = error };
            b.X = x;
            b.Z = z;
            b.Rotation = rotation;
            RebuildOccupancy();
            Version++;
            return new BuildResult { Building = b };
        }

        public ResourceSet UpgradeCost(Building b)
        {
            var baseCost = b.Type == BuildingType.Keep ? new ResourceSet(300, 200, 150) : GameConfig.Buildings[b.Type].Cost;
            var cost = new ResourceSet();
            foreach (var r in ResourceSet.All)
                if (baseCost[r] != 0) cost[r] = Math.Ceiling(baseCost[r] * (.8 + b.Level * .45));
            return cost;
        }

        public CommandResult Upgrade(int id)
        {
            var b = ById(id);
            if (State != GameState.Preparation) return CommandResult.Fail("준비 중에만 강화할 수 있어요");
            if (b == null || b.Hp <= 0) return CommandResult.Fail("먼저 건물을 복구해 주세요");
            if (b.Type == BuildingType.Keep && (b.Level >= 2 || Wave < 6))
                return CommandResult.Fail(b.Level >= 2 ? "본부 최대 레벨입니다" : "5번째 보스를 물리치면 해금돼요");
            if (b.Level >= 5) return CommandResult.Fail("최대 레벨입니다");
            if (!Pay(UpgradeCost(b))) return CommandResult.Fail("자원이 부족해요");
            b.Level++;
            b.MaxHp = TowerRules.MaxHealth(b);
            b.Hp = b.MaxHp;
            Version++;
            return CommandResult.Success;
        }

        public List<Building> FusionCandidates(int id)
        {
            var b = ById(id);
            var list = new List<Building>();
            if (b == null || !TowerRules.IsFusionTower(b.Type) || b.Hp <= 0 || b.Rank >= GameConfig.Fusion.MaxRank || State != GameState.Preparation)
                return list;
            foreach (var v in Buildings)
                if (v.Id != id && v.Type == b.Type && v.Hp > 0 && v.Rank == b.Rank) list.Add(v);
            return list;
        }

        public FusionPreview GetFusionPreview(int id, int materialId, Specialization specialization) =>
            GetFusionPreview(id, materialId, specialization.Id());

        /// <summary>합성 미리보기. 상태를 바꾸지 않는다. specialization은 웹 저장 ID(rapid 등) 또는 null.</summary>
        public FusionPreview GetFusionPreview(int id, int materialId, string specialization = null)
        {
            if (State != GameState.Preparation) return new FusionPreview { Error = "준비 중에만 합성할 수 있어요" };
            var b = ById(id);
            var m = ById(materialId);
            if (b == null || m == null || b.Id == m.Id || !TowerRules.IsFusionTower(b.Type) || b.Type != m.Type)
                return new FusionPreview { Error = "같은 종류의 다른 타워를 선택해 주세요" };
            if (b.Hp <= 0 || m.Hp <= 0) return new FusionPreview { Error = "두 타워를 먼저 복구해 주세요" };
            if (b.Rank != m.Rank) return new FusionPreview { Error = "같은 등급의 타워끼리 합성할 수 있어요" };
            if (b.Rank >= GameConfig.Fusion.MaxRank) return new FusionPreview { Error = "최대 합성 등급입니다" };
            int rank = b.Rank + 1;
            var branches = GameConfig.Branches[b.Type];
            Specialization spec = Specialization.None;
            bool validBranch = specialization != null && Ids.TryParseSpecialization(specialization, out spec) && branches.ContainsKey(spec);
            if (rank == GameConfig.Fusion.MaxRank && !validBranch) return new FusionPreview { Error = "마지막 등급의 특화를 선택해 주세요" };
            if (rank < GameConfig.Fusion.MaxRank && specialization != null) return new FusionPreview { Error = "특화는 3등급 합성 때 선택해요" };

            var result = b.Clone();
            result.Level = Math.Max(b.Level, m.Level);
            result.Rank = rank;
            result.Specialization = rank == GameConfig.Fusion.MaxRank ? spec : Specialization.None;
            result.MaxHp = TowerRules.MaxHealth(result);
            // 피해 비율을 유지한다. 합성이 무료 완전 수리가 되면 안 된다.
            result.Hp = Math.Max(1, JsMath.Round(result.MaxHp * (b.Hp + m.Hp) / (b.MaxHp + m.MaxHp)));
            var refund = TowerRules.UpgradeInvestment(b.Type, Math.Min(b.Level, m.Level));
            foreach (var r in ResourceSet.All)
            {
                double v = Resources[r] + refund[r];
                if (!JsMath.IsFinite(v) || v > JsMath.MaxSafeInteger)
                    return new FusionPreview { Error = "자원 한도를 초과해 합성할 수 없어요" };
            }
            return new FusionPreview { Result = result, Refund = refund, Stats = TowerRules.Stats(result) };
        }

        public FusionResult Fuse(int id, int materialId, Specialization specialization) => Fuse(id, materialId, specialization.Id());

        public FusionResult Fuse(int id, int materialId, string specialization = null)
        {
            var preview = GetFusionPreview(id, materialId, specialization);
            if (preview.Error != null) return new FusionResult { Error = preview.Error };
            var b = ById(id);
            var result = preview.Result;
            b.Level = result.Level;
            b.Rank = result.Rank;
            b.Specialization = result.Specialization;
            b.Hp = result.Hp;
            b.MaxHp = result.MaxHp;
            b.Cooldown = 0;
            b.Target = -1;
            b.TargetGeneration = 0;
            foreach (var r in ResourceSet.All) Resources[r] += preview.Refund[r];
            Buildings.RemoveAll(v => v.Id == materialId);
            RebuildOccupancy();
            Version++;
            return new FusionResult { Building = b, Refund = preview.Refund };
        }

        public TowerStats CombatStats(Building b)
        {
            if (b.Combat == null || b.CombatLevel != b.Level || b.CombatRank != b.Rank || b.CombatBranch != b.Specialization)
            {
                b.CombatLevel = b.Level;
                b.CombatRank = b.Rank;
                b.CombatBranch = b.Specialization;
                b.Combat = TowerRules.Stats(b);
            }
            return b.Combat;
        }

        public CommandResult SetTargetPriority(int id, TargetPriority priority)
        {
            var b = ById(id);
            if (b == null || !TowerRules.IsFusionTower(b.Type) || b.Hp <= 0 || !(State == GameState.Preparation || State == GameState.Battle)
                || !Enum.IsDefined(typeof(TargetPriority), priority))
                return CommandResult.Fail("살아 있는 타워에서 유효한 우선순위를 선택해 주세요");
            b.TargetPriority = priority;
            b.Target = -1;
            b.TargetGeneration = 0;
            Version++;
            return CommandResult.Success;
        }

        public string RepairError(Building b)
        {
            if (b == null) return "건물이 없어요";
            if (b.Hp >= b.MaxHp) return "이미 완전한 상태예요";
            if (!(State == GameState.Preparation || State == GameState.Battle)) return "결과를 확인한 뒤 정비하세요";
            if (b.Hp > 0) return null;
            if (State != GameState.Preparation) return "파괴된 건물은 준비 단계에 복구할 수 있어요";
            int size = b.Size;
            bool Inside(double x, double z)
            {
                double rx = JsMath.Round(x), rz = JsMath.Round(z);
                return rx >= b.X && rx < b.X + size && rz >= b.Z && rz < b.Z + size;
            }
            if (Hero != null && Hero.Enabled && Hero.Hp > 0 && Inside(Hero.X, Hero.Z)) return "영웅이 지나가는 중이에요. 이동 후 복구해 주세요";
            if (Infantry != null)
            {
                foreach (var a in Infantry.Soldiers)
                    if (a.Hp > 0 && a.BarracksId != 0 && Inside(a.X, a.Z)) return "보병이 지나가는 중이에요. 집결지를 옮기거나 잠시 뒤 복구해 주세요";
            }
            for (int i = 0; i < GameConfig.Capacity; i++)
                if (Units.Active[i] != 0 && Inside(Units.X[i], Units.Z[i])) return "적이 있는 자리에는 복구할 수 없어요";
            return null;
        }

        public CommandResult Repair(int id)
        {
            var b = ById(id);
            string error = RepairError(b);
            if (error != null) return CommandResult.Fail(error);
            var cost = TowerRules.RepairCost(b);
            if (!Pay(cost)) return CommandResult.Fail("정비에 필요한 자원이 부족해요");
            b.Hp = b.MaxHp;
            RebuildOccupancy();
            Version++;
            return CommandResult.Success;
        }

        public RecoveryPlan GetRecoveryPlan()
        {
            var buildings = Buildings.FindAll(b => b.Hp <= 0 && b.Type != BuildingType.Keep);
            var cost = new ResourceSet();
            string error = State != GameState.Preparation ? "전체 복구는 준비 단계에 가능해요" : buildings.Count > 0 ? null : "복구할 폐허가 없어요";
            foreach (var b in buildings)
            {
                var c = TowerRules.RepairCost(b);
                foreach (var r in ResourceSet.All) cost[r] += c[r];
                if (error == null) error = RepairError(b);
            }
            if (error == null && !Affordable(cost)) error = "전체 복구에 필요한 자원이 부족해요";
            return new RecoveryPlan { Buildings = buildings, Cost = cost, Error = error };
        }

        public RecoverAllResult RecoverAll()
        {
            var plan = GetRecoveryPlan();
            if (plan.Error != null) return new RecoverAllResult { Error = plan.Error };
            if (!Pay(plan.Cost)) return new RecoverAllResult { Error = "전체 복구에 필요한 자원이 부족해요" };
            foreach (var b in plan.Buildings) b.Hp = b.MaxHp;
            RebuildOccupancy();
            Version++;
            return new RecoverAllResult { Count = plan.Buildings.Count };
        }

        public CommandResult Demolish(int id)
        {
            var b = ById(id);
            if (State != GameState.Preparation || b == null || b.Type == BuildingType.Keep) return CommandResult.Fail("이 건물은 지금 철거할 수 없어요");
            var refund = TowerRules.DemolitionRefund(b);
            foreach (var r in ResourceSet.All)
                if (Resources[r] + refund[r] > JsMath.MaxSafeInteger) return CommandResult.Fail("자원 한도를 초과해 철거할 수 없어요");
            foreach (var r in ResourceSet.All) Resources[r] += refund[r];
            Buildings.RemoveAll(v => v.Id == id);
            RebuildOccupancy();
            Version++;
            return CommandResult.Success;
        }

        public CommandResult Expand()
        {
            if (State != GameState.Preparation) return CommandResult.Fail("준비 중에 확장할 수 있어요");
            if (Territory >= 10) return CommandResult.Fail("현재 버전의 최대 영토입니다");
            if (!Pay(GameConfig.Expansion)) return CommandResult.Fail("확장 비용: 골드 250 · 목재 180 · 석재 100");
            Territory = Math.Min(10, Territory + 2);
            Version++;
            return CommandResult.Success;
        }

        public Building Keep
        {
            get
            {
                foreach (var b in Buildings)
                    if (b.Type == BuildingType.Keep) return b;
                return null;
            }
        }

        public WaveDef WaveConfig => GameConfig.Waves[Math.Min(Wave - 1, GameConfig.MaxWaves - 1)];

        public string Direction
        {
            get
            {
                var fronts = WaveConfig.Fronts;
                var names = new string[fronts.Length];
                for (int i = 0; i < fronts.Length; i++) names[i] = Ids.FrontName(fronts[i]);
                return string.Join("·", names);
            }
        }

        /// <summary>본부까지의 공유 가중치 경로(공성 비용 포함). 웹 updateField.</summary>
        public void UpdateField()
        {
            var d = Field;
            d.Fill(double.PositiveInfinity);
            for (int i = 0; i < Directions.Length; i++) Directions[i] = -1;
            var heap = _heap;
            heap.Clear();
            var keep = Keep;
            for (int z = keep.Z; z < keep.Z + keep.Size; z++)
            {
                for (int x = keep.X; x < keep.X + keep.Size; x++)
                {
                    d[z * N + x] = 0;
                    heap.Push(z * N + x, 0);
                }
            }
            while (heap.Size > 0)
            {
                var node = heap.Pop();
                int cell = node.Cell;
                double cost = node.Cost;
                if (cost != d[cell]) continue;
                int x = cell % N, z = cell / N;
                var b = ById(Occupancy[cell]);
                double step = b != null && b.Type != BuildingType.Keep ? b.Def.Siege : 1;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + WalkField.Dirs[k, 0], nz = z + WalkField.Dirs[k, 1];
                    if (nx < 0 || nz < 0 || nx >= N || nz >= N) continue;
                    int ni = nz * N + nx;
                    double nd = cost + step;
                    if (nd < d[ni])
                    {
                        d[ni] = nd;
                        Directions[ni] = cell;
                        heap.Push(ni, nd);
                    }
                }
            }
            Dirty = false;
        }
    }
}
