using System;
using System.Collections.Generic;

namespace DefenceWeb.Simulation
{
    // 웹 버전 kingdom/dist/config.js의 시험 밸런스 값. 확정 정책이 아니라 편집 가능한 값이다.

    public sealed class BuildingDef
    {
        public string Name;
        public int Size;
        public double Hp;
        public ResourceSet Cost;
        public int Color;
        public double Siege;
        public double Range;
        public double Damage;
        public double Interval = double.NaN;
        public double Splash;
        public double Slow;
        public double SlowDuration;
        public ResourceSet? Production;
        public string Desc;
        public string Icon;
    }

    public sealed class BranchDef
    {
        public string Name;
        public string Desc;
        public double? Interval;
        public int Pierce;
        public double PierceWidth;
        public double? Splash;
        public double? Damage;
        public bool Single;
        public double? Slow;
        public int Color;
    }

    public sealed class EnemyRoleDef { public string Name; public double Hp, Speed, Gold; }

    public sealed class BossPatternDef
    {
        public string Name, Hint;
        public double Windup, Follow, Cooldown, Radius, Damage, Spacing, Range;
        public int Beats, Color;
    }

    public sealed class WaveDef
    {
        public int Count;
        public double HpScale;
        public double GroupGap;
        public int SiegeCount;
        public int RangedCount;
        public int[] Roles = new int[5];
        public bool Boss;
        public double Reward;
        public Front[] Fronts;
        public bool StaggerRanged;
    }

    public sealed class HeroSkillDef
    {
        public string Name;
        public string Description;
        public double Cooldown;
        public double Duration;
        public double Bonus;
        public int NormalStacks;
        public int EliteStacks;
        public double Range;
        public double MoveFactor;
        public double AttackFactor;
        public double BossStrength;
        public double Radius;
        public double Impact;
        public double Dps;
        public double Vulnerability;
        public double Health;
        public double DamageReduction;
        public double QRecovery;
        public double? ReachBonus;
        public double Damage;
        public int MaxTargets;
        public double HealPerSecond;
        public double? AttackSpeed;
        public double? MoveSpeed;
        public double Distance;
        public int Hits;
        public double BonusMultiplier;
        public double WallDamage;
        public double Stun;
        public double BossSlow;
        public double BossSlowDuration;
    }

    public sealed class HeroAutoDef
    {
        public double Interval = .2;
        public int Cluster = 3;
        public int Surrounded = 4;
        public double LowHealth = .4;
        public int ZoneCandidates = 8;
    }

    public sealed class HeroPassiveDef
    {
        public int Hits;
        public double Flat;
        public double HealthFraction;
        public double MaxBonus;
    }

    /// <summary>영웅별 설정. 웹의 {...C.hero, ...C.heroRoster[id]} 얕은 병합 결과에 해당한다.</summary>
    public sealed class HeroDef
    {
        public HeroId Id;
        public string Name;
        public string Title;
        public string Role;
        public string Description;
        public int Color;
        public double Hp;
        public double Damage;
        public double Interval;
        public double Windup;
        public double Speed;
        public double Reach;
        public double Leash;
        public int BlockCount;
        public double ReviveSeconds;
        public double Lifesteal;
        public int MaxStacks;
        public HeroAutoDef Auto;
        public HeroPassiveDef Passive;
        public HeroSkillDef Q;
        public HeroSkillDef W;
        public HeroSkillDef E;
        public HeroSkillDef R;

        public HeroSkillDef Skill(HeroSkill key) => key == HeroSkill.Q ? Q : key == HeroSkill.W ? W : key == HeroSkill.E ? E : R;

        public HeroDef CloneShallow() => (HeroDef)MemberwiseClone();
    }

    public sealed class InfantryDef
    {
        public int Capacity = 18;
        public int PerBarracks = 3;
        public double Hp = 100;
        public double HpPerLevel = .3;
        public double Speed = 2.2;
        public double Reach = 1.05;
        public double Acquire = 2.4;
        public double Windup = .22;
        public double ReinforceSeconds = 18;
    }

    public sealed class RetaliationDef
    {
        public double Radius = 7.5;
        public double Duration = 8;
        public double Cooldown = 3;
        public int MaxSteps = 12;
        public int CacheSize = 32;
        public int BuildsPerTick = 2;
    }

    public static class GameConfig
    {
        public const int Size = 25;
        public const double CellSize = 1.45;
        public const int Capacity = 2048;
        public const double Tick = 1d / 30;
        public const double PreparationSeconds = 60;
        public static readonly ResourceSet InitialResources = new ResourceSet(520, 420, 240);
        public const int InitialTerritory = 7;
        public const int EntranceBorder = 3;
        public const double OfflineCap = 7200;
        public const double EconomyInterval = 1;
        public const int MaxWaves = 20;
        public const int EnemyProjectileCapacity = 256;
        public static readonly ResourceSet Expansion = new ResourceSet(250, 180, 100);

        /// <summary>본부 레벨별 타워 한도. 레벨은 1..2로 제한된다.</summary>
        public static readonly Dictionary<BuildingType, int>[] TowerLimits =
        {
            null,
            new Dictionary<BuildingType, int> { { BuildingType.Archer, 3 }, { BuildingType.Cannon, 2 }, { BuildingType.Frost, 2 } },
            new Dictionary<BuildingType, int> { { BuildingType.Archer, 4 }, { BuildingType.Cannon, 3 }, { BuildingType.Frost, 3 } },
        };
        public static readonly BuildingType[] LimitedTowerTypes = { BuildingType.Archer, BuildingType.Cannon, BuildingType.Frost };

        public static class Recovery
        {
            public const double InvestmentRatio = .25;
            public const double LiveRepairGold = 25;
            public const double GroundHeight = .6;
        }

        public static readonly InfantryDef Infantry = new InfantryDef();

        public static class HeroPresentation
        {
            public const double TurnRate = 7, Recovery = .18, DuelistQ = .55, RangerQ = .42;
        }

        public static readonly RetaliationDef Retaliation = new RetaliationDef();

        public static class Fusion
        {
            public const int MaxRank = 3;
            public const double DamageMultiplier = 1.7;
            public const double HpMultiplier = 1.5;
            public const double RangePerRank = .3;
        }

        public static readonly Dictionary<BuildingType, Dictionary<Specialization, BranchDef>> Branches =
            new Dictionary<BuildingType, Dictionary<Specialization, BranchDef>>
            {
                {
                    BuildingType.Archer, new Dictionary<Specialization, BranchDef>
                    {
                        { Specialization.Rapid, new BranchDef { Name = "연사", Desc = "공격 간격 35% 감소 · 단일 적 집중", Interval = .65, Color = 0xe0a24b } },
                        { Specialization.Pierce, new BranchDef { Name = "관통", Desc = "일직선의 적 최대 3마리 관통", Pierce = 3, PierceWidth = .6, Color = 0x7cad70 } },
                    }
                },
                {
                    BuildingType.Cannon, new Dictionary<Specialization, BranchDef>
                    {
                        { Specialization.Blast, new BranchDef { Name = "광역 포격", Desc = "폭발 반경 55% 증가", Splash = 1.55, Color = 0xd9a45b } },
                        { Specialization.Focus, new BranchDef { Name = "집중 포격", Desc = "피해 60% 증가 · 폭발 반경 55% 감소", Damage = 1.6, Splash = .45, Color = 0xc77458 } },
                    }
                },
                {
                    BuildingType.Frost, new Dictionary<Specialization, BranchDef>
                    {
                        { Specialization.Blizzard, new BranchDef { Name = "눈보라", Desc = "둔화 반경 60% 증가", Splash = 1.6, Color = 0x91dcdd } },
                        { Specialization.Deep, new BranchDef { Name = "혹한", Desc = "한 적의 이동 속도를 82% 감소", Single = true, Slow = .18, Color = 0x8d9fe2 } },
                    }
                },
            };

        public static readonly string[] ResourceNames = { "골드", "목재", "석재" };

        public static readonly Dictionary<BuildingType, BuildingDef> Buildings = new Dictionary<BuildingType, BuildingDef>
        {
            { BuildingType.Keep, new BuildingDef { Name = "왕국 본부", Size = 3, Hp = 2200, Cost = default, Color = 0xe4d5af, Siege = 30 } },
            { BuildingType.Archer, new BuildingDef { Name = "궁수 타워", Size = 1, Hp = 420, Cost = new ResourceSet(75, 45, 0), Range = 6, Damage = 22, Interval = .72, Color = 0xc49553, Siege = 13, Desc = "빠른 단일 공격", Icon = "bow" } },
            { BuildingType.Cannon, new BuildingDef { Name = "대포 타워", Size = 1, Hp = 560, Cost = new ResourceSet(120, 35, 55), Range = 5.3, Damage = 38, Interval = 1.8, Splash = 1.6, Color = 0x66716a, Siege = 15, Desc = "밀집한 적에게 광역 피해", Icon = "cannon" } },
            { BuildingType.Frost, new BuildingDef { Name = "빙결 타워", Size = 1, Hp = 360, Cost = new ResourceSet(100, 25, 45), Range = 4.7, Damage = 9, Interval = 1.3, Splash = 1.9, Slow = .45, SlowDuration = 2.5, Color = 0x79d7db, Siege = 12, Desc = "주변 적의 이동 속도 감소", Icon = "snow" } },
            { BuildingType.Wall, new BuildingDef { Name = "성벽", Size = 1, Hp = 850, Cost = new ResourceSet(0, 15, 10), Color = 0xaaa68d, Siege = 7, Desc = "적의 진격을 막는 방어선", Icon = "wall" } },
            { BuildingType.Mine, new BuildingDef { Name = "금광", Size = 2, Hp = 500, Cost = new ResourceSet(90, 55, 0), Production = new ResourceSet(2.2, 0, 0), Color = 0xd4b25b, Siege = 18, Desc = "매초 골드 +2.2", Icon = "gold" } },
            { BuildingType.Lumber, new BuildingDef { Name = "벌목장", Size = 2, Hp = 500, Cost = new ResourceSet(65, 35, 0), Production = new ResourceSet(0, 2, 0), Color = 0x9c714e, Siege = 18, Desc = "매초 목재 +2", Icon = "wood" } },
            { BuildingType.Quarry, new BuildingDef { Name = "채석장", Size = 2, Hp = 600, Cost = new ResourceSet(85, 45, 0), Production = new ResourceSet(0, 0, 1.5), Color = 0xa8ada1, Siege = 18, Desc = "매초 석재 +1.5", Icon = "stone" } },
            { BuildingType.Barracks, new BuildingDef { Name = "보병 병영", Size = 2, Hp = 650, Cost = new ResourceSet(130, 70, 30), Range = 3.4, Damage = 26, Interval = 1.1, Color = 0x9d614b, Siege = 18, Desc = "집결지에서 적을 막는 보병 3명", Icon = "shield" } },
        };

        public static BuildingDef Building(BuildingType type) => Buildings[type];

        public static readonly BuildingType[] BuildTypes =
        {
            BuildingType.Archer, BuildingType.Cannon, BuildingType.Frost, BuildingType.Wall,
            BuildingType.Mine, BuildingType.Lumber, BuildingType.Quarry, BuildingType.Barracks,
        };

        public static class Skills
        {
            public static class Meteor
            {
                public const string Name = "메테오";
                public const double Cooldown = 25, Radius = 3.4, Damage = 230;
            }

            public static class Repair
            {
                public const string Name = "긴급 수리";
                public const double Cooldown = 30, Heal = .45;
            }

            public static double CooldownOf(KingdomSkill skill) => skill == KingdomSkill.Meteor ? Meteor.Cooldown : Repair.Cooldown;
        }

        public static class Monster
        {
            public const double Hp = 120, Speed = 1.55, Damage = 15, AttackInterval = 1, Gold = 4;
        }

        public static class SpecialMonsterBase
        {
            public const double Hp = 60, Speed = 1.35;
        }

        public static class SpawnGroup
        {
            public const int MaxSize = 4;
            public const double MemberInterval = .16, LaneSpacing = .55, RangedDelay = .9;
        }

        public static class SiegeMonster
        {
            public const string Name = "공성병";
            public const double HpMultiplier = 3, SpeedMultiplier = .6, DamageMultiplier = 2, WallDamageMultiplier = 6, AttackInterval = 1.6, GoldMultiplier = 3;
        }

        public static class RangedMonster
        {
            public const string Name = "투석병";
            public const double HpMultiplier = .8, SpeedMultiplier = .85, Range = 3.8, Damage = 42, Windup = 1.2, Flight = .6, Interval = 2.8, GoldMultiplier = 2, ScanInterval = .4;
        }

        public static readonly EnemyRoleDef[] EnemyRoles = {
            null,
            new EnemyRoleDef { Name="주술사", Hp=65, Speed=1.15, Gold=8 },
            new EnemyRoleDef { Name="돌격 늑대", Hp=85, Speed=1.85, Gold=4 },
            new EnemyRoleDef { Name="방패병", Hp=145, Speed=1.05, Gold=6 },
            new EnemyRoleDef { Name="분열 슬라임", Hp=135, Speed=.95, Gold=8 },
            new EnemyRoleDef { Name="작은 슬라임", Hp=34, Speed=1.7, Gold=0 }
        };
        public static class ShamanMonster { public const double Radius=3, Windup=.9, Cooldown=4, Heal=24, Fraction=.15, Lockout=2; public const int Targets=4; }
        public static class WolfMonster { public const double Windup=.8, Duration=.75, ChargeSpeed=4, Distance=3, Cooldown=5.5; }
        public static class ShieldMonster { public const double FrontDot=.5, FrontDamage=.35; }
        public static class SlimeMonster { public const double ChildHealth=.25, ChildSpread=.32; }

        public static class BossSlam
        {
            public const double Windup = 1.5, Cooldown = 6, InitialCooldown = 2, Radius = 1.8, Damage = 180;
        }

        public static readonly BossPatternDef[] BossPatterns = {
            null,
            new BossPatternDef {Name="성문 파괴자",Hint="1.5초 뒤 붉은 원 강타. 원 밖으로 이동하세요.",Windup=1.5,Follow=0,Beats=1,Cooldown=6,Radius=1.8,Damage=180,Color=0xe63d24},
            new BossPatternDef {Name="균열 추적자",Hint="직선으로 세 번 이어지는 충격파. 옆으로 피하세요.",Windup=1.6,Follow=.65,Beats=3,Cooldown=7,Radius=1.15,Damage=100,Spacing=1.8,Color=0xe89128},
            new BossPatternDef {Name="쌍성 포격수",Hint="두 지점을 동시에 포격합니다. 표시된 원에서 병력을 빼세요.",Windup=2,Follow=0,Beats=1,Cooldown=8,Radius=1.4,Damage=150,Range=6,Spacing=3.2,Color=0xb85edb},
            new BossPatternDef {Name="황혼의 군주",Hint="십자 폭발 뒤 대각선 폭발. 두 번째 예고도 확인하세요.",Windup=2,Follow=1.2,Beats=2,Cooldown=9,Radius=1.1,Damage=100,Spacing=2.3,Color=0xd64b74}
        };

        public static readonly string[] TargetingNames = { "본부 가까운 적", "타워 가까운 적", "체력 높은 적", "원거리·주술사 우선" };

        public static readonly WaveDef[] Waves = CreateWaves();

        private static WaveDef[] CreateWaves()
        {
            // Experimental campaign; keep in sync with kingdom/dist/config.js.
            WaveDef W(int count, double hp, double gap, int siege, int ranged,
                int shaman, int wolf, int shield, int slime, int reward, Front[] fronts)
                => new WaveDef { Count=count, HpScale=hp, GroupGap=gap,
                    SiegeCount=siege, RangedCount=ranged,
                    Roles=new[] { 0, shaman, wolf, shield, slime }, Reward=reward, Fronts=fronts };
            var waves = new[] {
                W(20, 1, 1.8, 0, 0, 0, 0, 0, 0, 85, new[] { Front.North }),
                W(24, 1.08, 2.2, 0, 0, 0, 2, 0, 0, 105, new[] { Front.North }),
                W(28, 1.16, 2.1, 1, 0, 0, 2, 0, 0, 125, new[] { Front.North }),
                W(32, 1.24, 2.1, 1, 2, 0, 2, 0, 0, 150, new[] { Front.North }),
                W(36, 1.32, 2.3, 2, 2, 0, 2, 0, 0, 210, new[] { Front.North }),
                W(40, 1.4, 2.5, 1, 2, 1, 2, 0, 0, 220, new[] { Front.North }),
                W(44, 1.5, 2.4, 2, 2, 1, 3, 2, 0, 240, new[] { Front.North }),
                W(48, 1.6, 2.5, 2, 3, 1, 3, 2, 0, 260, new[] { Front.West }),
                W(52, 1.7, 2.5, 2, 3, 1, 3, 2, 2, 280, new[] { Front.West }),
                W(56, 1.8, 2.4, 3, 3, 1, 4, 3, 2, 350, new[] { Front.West }),
                W(64, 1.9, 2.6, 2, 3, 1, 4, 3, 2, 365, new[] { Front.East }),
                W(68, 2.05, 2.5, 3, 4, 1, 5, 3, 3, 385, new[] { Front.East, Front.North }),
                W(76, 2.2, 2.3, 3, 4, 2, 5, 4, 3, 410, new[] { Front.North }),
                W(80, 2.35, 2.3, 4, 4, 2, 6, 4, 3, 435, new[] { Front.West, Front.North }),
                W(88, 2.5, 2.4, 4, 5, 2, 6, 5, 4, 510, new[] { Front.West, Front.North }),
                W(96, 2.65, 2.6, 3, 5, 2, 6, 5, 4, 530, new[] { Front.East }),
                W(108, 2.85, 2.3, 4, 6, 2, 7, 6, 4, 555, new[] { Front.East, Front.North }),
                W(120, 3.05, 2.15, 5, 6, 3, 8, 6, 5, 580, new[] { Front.North, Front.West }),
                W(132, 3.3, 2, 5, 7, 3, 9, 7, 5, 610, new[] { Front.East, Front.North }),
                W(148, 3.6, 2.1, 6, 8, 3, 10, 8, 6, 720, new[] { Front.North, Front.West }),
            };
            for (int i = 0; i < waves.Length; i++)
            {
                waves[i].Boss = (i + 1) % 5 == 0;
                waves[i].StaggerRanged = i >= 15;
            }
            return waves;
        }

        /// <summary>카룬(수호자) 기본 설정. 웹의 C.hero.</summary>
        public static readonly HeroDef Hero = new HeroDef
        {
            Id = HeroId.Guardian,
            Name = "카룬",
            Title = "황혼의 파수꾼",
            Hp = 650,
            Damage = 32,
            Interval = 1.1,
            Windup = .28,
            Speed = 2.7,
            Reach = 1.25,
            Leash = 3.8,
            BlockCount = 3,
            ReviveSeconds = 22,
            Lifesteal = .12,
            MaxStacks = 100000,
            Auto = new HeroAutoDef(),
            Q = new HeroSkillDef { Name = "영혼 수확", Description = "다음 공격 강화. 이 공격으로 처치하면 영혼이 영구 증가합니다.", Cooldown = 6, Duration = 8, Bonus = 55, NormalStacks = 3, EliteStacks = 9 },
            W = new HeroSkillDef { Name = "쇠약의 낙인", Description = "적 하나의 이동·공격 속도를 점점 낮춥니다.", Cooldown = 10, Duration = 5, Range = 6, MoveFactor = .25, AttackFactor = .5, BossStrength = .5 },
            E = new HeroSkillDef { Name = "황혼의 불꽃", Description = "5초 장판 피해와 받는 피해 20% 증가.", Cooldown = 12, Duration = 5, Range = 6, Radius = 2.3, Impact = 30, Dps = 12, Vulnerability = .2 },
            R = new HeroSkillDef { Name = "거신의 각성", Description = "10초 거대화·추가 체력·피해 감소·주변 피해·Q 회복 2배.", Cooldown = 45, Duration = 10, Health = 350, Radius = 2.3, Dps = 16, DamageReduction = .25, QRecovery = 2, ReachBonus = .35 },
        };

        public static readonly HeroId[] HeroRosterOrder = { HeroId.Guardian, HeroId.Duelist, HeroId.Ranger };

        public static readonly Dictionary<HeroId, HeroDef> HeroRoster = CreateRoster();

        private static Dictionary<HeroId, HeroDef> CreateRoster()
        {
            var guardian = Hero.CloneShallow();
            guardian.Role = "근접 수호 · 처치 성장";
            guardian.Description = "적을 붙잡고 영혼 수확으로 성장합니다. 기존 QWER와 영혼을 유지합니다.";
            guardian.Color = 0x73d9c2;

            var duelist = Hero.CloneShallow();
            duelist.Id = HeroId.Duelist;
            duelist.Name = "세온";
            duelist.Title = "바람의 검객";
            duelist.Role = "근접 공격 · 무리 정리";
            duelist.Description = "검격 강화와 질풍 가속으로 돌파하고, 명상으로 회복하는 근접 검객입니다.";
            duelist.Color = 0x78cf9b;
            duelist.Hp = 420;
            duelist.Damage = 27;
            duelist.Interval = .5;
            duelist.Windup = .16;
            duelist.Speed = 3.5;
            duelist.Reach = 1.3;
            duelist.Leash = 3.8;
            duelist.BlockCount = 2;
            duelist.Lifesteal = 0;
            duelist.Q = new HeroSkillDef { Name = "선풍 베기", Description = "반경 2칸의 적 최대 5명에게 65 피해. 벽 너머에는 닿지 않습니다.", Cooldown = 8, Radius = 2, Damage = 65, MaxTargets = 5 };
            duelist.W = new HeroSkillDef { Name = "고요한 명상", Description = "3초간 정지해 초당 45 회복, 받는 피해 60% 감소. 이동·공격 명령이나 다른 스킬로 중단.", Cooldown = 16, Duration = 3, HealPerSecond = 45, DamageReduction = .6 };
            duelist.E = new HeroSkillDef { Name = "바람의 칼날", Description = "6초간 기본 공격에 22 추가 피해.", Cooldown = 12, Duration = 6, Bonus = 22 };
            duelist.R = new HeroSkillDef { Name = "질풍 해방", Description = "8초간 공격 속도 60%·이동 속도 35% 증가, Q 회복 2배.", Cooldown = 40, Duration = 8, AttackSpeed = 1.6, MoveSpeed = 1.35, QRecovery = 2 };

            var ranger = Hero.CloneShallow();
            ranger.Id = HeroId.Ranger;
            ranger.Name = "리아";
            ranger.Title = "은빛 석궁 사냥꾼";
            ranger.Role = "원거리 공격 · 정예 사냥";
            ranger.Description = "은화살 3연타로 정예를 사냥하고, 회피와 밀쳐내기로 거리를 확보합니다.";
            ranger.Color = 0xb5a1ed;
            ranger.Hp = 300;
            ranger.Damage = 25;
            ranger.Interval = .8;
            ranger.Windup = .18;
            ranger.Speed = 3.1;
            ranger.Reach = 4.5;
            ranger.Leash = 5.5;
            ranger.BlockCount = 0;
            ranger.Lifesteal = 0;
            ranger.Passive = new HeroPassiveDef { Hits = 3, Flat = 24, HealthFraction = .025, MaxBonus = 100 };
            ranger.Q = new HeroSkillDef { Name = "회피 사격", Description = "표적 반대 방향으로 최대 1.5칸 회피하고 70 피해. 장애물 앞에서는 멈춥니다.", Cooldown = 7, Distance = 1.5, Damage = 70 };
            ranger.W = new HeroSkillDef { Name = "은화살 집중", Description = "기본 공격 3연타 추가 피해 유지. 사용 시 6초간 2타마다 발동하고 추가 피해 50% 증가(최대 150).", Cooldown = 14, Duration = 6, Hits = 2, BonusMultiplier = 1.5 };
            ranger.E = new HeroSkillDef { Name = "추방의 화살", Description = "적 1명에게 60 피해, 최대 2칸 밀쳐냄. 건물 충돌 시 추가 40 피해·1.5초 기절. 보스는 밀기 대신 1초 둔화.", Cooldown = 12, Range = 5.5, Damage = 60, Distance = 2, WallDamage = 40, Stun = 1.5, BossSlow = .5, BossSlowDuration = 1 };
            ranger.R = new HeroSkillDef { Name = "최후의 사냥", Description = "8초간 공격력 +20·공격 속도 30%·이동 속도 20% 증가, Q 회복 2배.", Cooldown = 40, Duration = 8, Bonus = 20, AttackSpeed = 1.3, MoveSpeed = 1.2, QRecovery = 2 };

            return new Dictionary<HeroId, HeroDef>
            {
                { HeroId.Guardian, guardian },
                { HeroId.Duelist, duelist },
                { HeroId.Ranger, ranger },
            };
        }
    }
}
