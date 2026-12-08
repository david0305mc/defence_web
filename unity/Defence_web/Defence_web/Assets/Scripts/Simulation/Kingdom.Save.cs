using System;
using System.Collections.Generic;

namespace DefenceWeb.Simulation
{
    /// <summary>저장 데이터 형식 오류. 웹에서 throw Error(...)로 거부하던 경우.</summary>
    public sealed class SaveFormatException : Exception
    {
        public SaveFormatException(string message) : base(message) { }
    }

    // 웹 저장 JSON(saveVersion 1..6)과 같은 구조. 필드 이름은 JSON 키와 같은 의미다.

    [Serializable]
    public sealed class SaveHero
    {
        public string selected;
        public int? stacks;
        public bool? autoSkills;

        public SaveHero Clone() => (SaveHero)MemberwiseClone();
    }

    [Serializable]
    public sealed class SaveResources
    {
        public double? gold;
        public double? wood;
        public double? stone;

        public SaveResources Clone() => (SaveResources)MemberwiseClone();
    }

    [Serializable]
    public sealed class SaveBuilding
    {
        public int id;
        public string type;
        public int x;
        public int z;
        public int rotation;
        public int level;
        public double hp;
        public double maxHp;
        public int? rank;
        public string specialization;
        public string targetPriority;

        public SaveBuilding Clone() => (SaveBuilding)MemberwiseClone();
    }

    [Serializable]
    public sealed class SaveRally
    {
        public double x;
        public double z;

        public SaveRally Clone() => (SaveRally)MemberwiseClone();
    }

    [Serializable]
    public sealed class SaveResult
    {
        public bool win;
        public double reward;
        public int kills;
        public int wave;
        public bool complete;

        public SaveResult Clone() => (SaveResult)MemberwiseClone();
    }

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 6;

        public int saveVersion;
        public SaveHero hero;
        public bool? campaignComplete;
        public double lastSavedAt;
        public SaveResources resources;
        public List<SaveBuilding> buildings;
        public int wave;
        public int territory;
        public SaveRally rally;
        public bool? auto;
        public bool? battleInterrupted;
        public SaveResult pendingResult;
        /// <summary>저장소 초기화 기록과 맞추는 표식. 시뮬레이션은 읽지 않는다(웹 save-store.js).</summary>
        public string resetRevision;

        public SaveData Clone()
        {
            var copy = (SaveData)MemberwiseClone();
            copy.hero = hero?.Clone();
            copy.resources = resources?.Clone();
            copy.rally = rally?.Clone();
            copy.pendingResult = pendingResult?.Clone();
            if (buildings != null)
            {
                copy.buildings = new List<SaveBuilding>(buildings.Count);
                foreach (var b in buildings) copy.buildings.Add(b?.Clone());
            }
            return copy;
        }
    }

    public sealed partial class Kingdom
    {
        public SaveData Serialize()
        {
            var save = new SaveData
            {
                saveVersion = SaveData.CurrentVersion,
                hero = new SaveHero { selected = Hero.Id.Id(), stacks = Hero.Stacks, autoSkills = Hero.AutoSkills },
                campaignComplete = CampaignComplete,
                lastSavedAt = NowMs(),
                resources = new SaveResources { gold = Resources.Gold, wood = Resources.Wood, stone = Resources.Stone },
                buildings = new List<SaveBuilding>(Buildings.Count),
                wave = Wave,
                territory = Territory,
                rally = new SaveRally { x = Rally.X, z = Rally.Z },
                auto = Auto,
                battleInterrupted = State == GameState.Battle || (State == GameState.Result && !Result.Win),
                pendingResult = State == GameState.Result && Result.Win
                    ? new SaveResult { win = Result.Win, reward = Result.Reward, kills = Result.Kills, wave = Result.Wave, complete = Result.Complete }
                    : null,
            };
            foreach (var b in Buildings)
            {
                save.buildings.Add(new SaveBuilding
                {
                    id = b.Id,
                    type = b.Type.Id(),
                    x = b.X,
                    z = b.Z,
                    rotation = b.Rotation,
                    level = b.Level,
                    hp = b.Hp,
                    maxHp = b.MaxHp,
                    rank = b.Rank,
                    specialization = b.Specialization.Id(),
                    targetPriority = b.TargetPriority.Id(),
                });
            }
            return save;
        }

        private void Restore(SaveData s)
        {
            if (s == null || s.saveVersion < 1 || s.saveVersion > 6 || s.buildings == null || s.buildings.Count > 625)
                throw new SaveFormatException("저장 형식 오류");
            if (s.resources == null || !ValidResource(s.resources.gold) || !ValidResource(s.resources.wood) || !ValidResource(s.resources.stone))
                throw new SaveFormatException("자원 오류");

            HeroId selected = HeroId.Guardian;
            if (s.saveVersion >= 6 && (s.hero?.selected == null || !Ids.TryParseHero(s.hero.selected, out selected)))
                throw new SaveFormatException("영웅 선택 저장 오류");
            _heroSelected = s.saveVersion >= 6 ? selected : HeroId.Guardian;
            if (s.saveVersion >= 5) ValidateHeroSave(s.hero);
            _heroStacks = s.saveVersion >= 5 ? s.hero.stacks.Value : 0;
            _heroAutoSkills = s.saveVersion < 5 || (s.hero.autoSkills ?? true);

            var ids = new HashSet<int>();
            var occupied = new HashSet<int>();
            int keeps = 0;
            foreach (var b in s.buildings)
            {
                if (b == null || b.type == null || !Ids.TryParseBuilding(b.type, out var type)) throw new SaveFormatException("건물 오류");
                var d = GameConfig.Buildings[type];
                if (b.id <= 0 || ids.Contains(b.id) || b.x < 0 || b.z < 0 || b.x + d.Size > N || b.z + d.Size > N || b.level < 1 || b.level > 5
                    || !JsMath.IsFinite(b.hp) || !JsMath.IsFinite(b.maxHp) || b.maxHp <= 0 || b.hp < 0 || b.hp > b.maxHp)
                    throw new SaveFormatException("건물 오류");
                ids.Add(b.id);
                if (type == BuildingType.Keep) keeps++;
                for (int z = b.z; z < b.z + d.Size; z++)
                {
                    for (int x = b.x; x < b.x + d.Size; x++)
                    {
                        int i = z * N + x;
                        if (!occupied.Add(i)) throw new SaveFormatException("중복 점유");
                    }
                }
            }
            if (keeps != 1 || s.wave < 1 || s.wave > GameConfig.MaxWaves || s.territory < 7 || s.territory > 10 || !JsMath.IsFinite(s.lastSavedAt))
                throw new SaveFormatException("진행 오류");

            var restored = new List<Building>(s.buildings.Count);
            foreach (var sb in s.buildings)
            {
                Ids.TryParseBuilding(sb.type, out var type);
                int? rank = sb.rank;
                string specialization = sb.specialization;
                if (s.saveVersion == 1)
                {
                    rank = 1;
                    specialization = null;
                }
                bool fusion = TowerRules.IsFusionTower(type);
                if (!rank.HasValue || rank.Value < 1 || rank.Value > GameConfig.Fusion.MaxRank || (!fusion && rank.Value != 1))
                    throw new SaveFormatException("합성 등급 오류");
                Specialization spec = Specialization.None;
                if (rank.Value == GameConfig.Fusion.MaxRank)
                {
                    if (specialization == null || !Ids.TryParseSpecialization(specialization, out spec) || !GameConfig.Branches[type].ContainsKey(spec))
                        throw new SaveFormatException("타워 특화 오류");
                }
                else if (specialization != null) throw new SaveFormatException("타워 특화 오류");
                string priorityId = sb.targetPriority ?? "keep";
                if (!Ids.TryParsePriority(priorityId, out var priority) || (!fusion && priority != TargetPriority.Keep))
                    throw new SaveFormatException("표적 우선순위 오류");
                var b = new Building
                {
                    Id = sb.id,
                    Type = type,
                    X = sb.x,
                    Z = sb.z,
                    Rotation = sb.rotation,
                    Level = sb.level,
                    Hp = sb.hp,
                    MaxHp = sb.maxHp,
                    Rank = rank.Value,
                    Specialization = spec,
                    TargetPriority = priority,
                    Cooldown = 0,
                    Target = -1,
                    TargetGeneration = 0,
                };
                if (s.saveVersion >= 2 && sb.maxHp != TowerRules.MaxHealth(b)) throw new SaveFormatException("건물 최대 체력 오류");
                restored.Add(b);
            }

            Resources = new ResourceSet(s.resources.gold.Value, s.resources.wood.Value, s.resources.stone.Value);
            Buildings = restored;
            int maxId = 0;
            foreach (var b in s.buildings) maxId = Math.Max(maxId, b.id);
            NextId = maxId + 1;
            Wave = s.wave;
            Territory = s.territory;
            Auto = s.auto != false;
            if (s.rally != null && JsMath.IsFinite(s.rally.x) && JsMath.IsFinite(s.rally.z) && s.rally.x >= 0 && s.rally.z >= 0 && s.rally.x < N && s.rally.z < N)
                Rally = new RallyPoint(s.rally.x, s.rally.z);
            // 시험 중단 정책: 같은 웨이브를 다시 시도하고, 피해는 유지하되 본부만 복구한다.
            if (s.battleInterrupted == true || Keep.Hp <= 0) Keep.Hp = Keep.MaxHp;
            if (s.saveVersion >= 3 && !s.campaignComplete.HasValue) throw new SaveFormatException("완료 상태 오류");
            CampaignComplete = s.saveVersion >= 3 && s.campaignComplete.Value;
            if (CampaignComplete && Wave != GameConfig.MaxWaves) throw new SaveFormatException("완료 웨이브 오류");
            if (s.pendingResult != null && s.pendingResult.win && s.pendingResult.wave == Wave)
            {
                if (Wave == 10) Auto = false;
                if (Wave == GameConfig.MaxWaves) CampaignComplete = true;
                else Wave++;
            }
            if (CampaignComplete) Auto = false;

            var migration = TowerRules.TrimTowerExcess(Buildings, Resources, Keep.Level);
            if (migration.Removed.Count > 0)
            {
                Buildings = migration.Buildings;
                foreach (var r in ResourceSet.All) Resources[r] += migration.Refund[r];
                TowerMigration = new TowerMigration { Removed = migration.Removed, Refund = migration.Refund };
            }

            double elapsed = Math.Min(GameConfig.OfflineCap, Math.Max(0, (NowMs() - s.lastSavedAt) / 1000));
            var earned = new ResourceSet();
            foreach (var b in Buildings)
            {
                if (b.Hp <= 0) continue;
                var p = b.Def.Production;
                if (!p.HasValue) continue;
                foreach (var r in ResourceSet.All)
                    if (p.Value[r] != 0) earned[r] += p.Value[r] * b.Level * elapsed;
            }
            foreach (var r in ResourceSet.All) Resources[r] += earned[r];
            if (elapsed > 60) OfflineReward = earned;
        }

        private static bool ValidResource(double? v) => v.HasValue && JsMath.IsFinite(v.Value) && v.Value >= 0 && v.Value <= JsMath.MaxSafeInteger;

        public static void ValidateHeroSave(SaveHero value)
        {
            if (value == null || !value.stacks.HasValue || value.stacks.Value < 0 || value.stacks.Value > GameConfig.Hero.MaxStacks)
                throw new SaveFormatException("영웅 성장 저장 오류");
            if (value.selected != null && !Ids.TryParseHero(value.selected, out _)) throw new SaveFormatException("영웅 선택 저장 오류");
        }
    }
}
