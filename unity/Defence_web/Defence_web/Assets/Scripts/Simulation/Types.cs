using System;

namespace DefenceWeb.Simulation
{
    public enum ResourceType { Gold = 0, Wood = 1, Stone = 2 }

    public enum BuildingType { Keep, Archer, Cannon, Frost, Wall, Mine, Lumber, Quarry, Barracks }

    public enum Specialization { None, Rapid, Pierce, Blast, Focus, Blizzard, Deep }

    public enum TargetPriority { Keep, Nearest, Strongest, Ranged }

    public enum GameState { Preparation, Battle, Result }

    public enum Front { North, West, East }

    public enum KingdomSkill { Meteor, Repair }

    public enum HeroId { Guardian, Duelist, Ranger }

    public enum HeroSkill { Q, W, E, R }

    public enum HeroSkillTarget { Self, Enemy, Point }

    /// <summary>골드·목재·석재 묶음. JS의 {gold,wood,stone} 객체에 해당한다. 없는 키는 0으로 취급한다.</summary>
    [Serializable]
    public struct ResourceSet : IEquatable<ResourceSet>
    {
        public double Gold;
        public double Wood;
        public double Stone;

        public ResourceSet(double gold, double wood, double stone)
        {
            Gold = gold;
            Wood = wood;
            Stone = stone;
        }

        public static readonly ResourceType[] All = { ResourceType.Gold, ResourceType.Wood, ResourceType.Stone };

        public double this[ResourceType type]
        {
            get => type == ResourceType.Gold ? Gold : type == ResourceType.Wood ? Wood : Stone;
            set
            {
                if (type == ResourceType.Gold) Gold = value;
                else if (type == ResourceType.Wood) Wood = value;
                else Stone = value;
            }
        }

        public bool Equals(ResourceSet other) => Gold == other.Gold && Wood == other.Wood && Stone == other.Stone;

        public override bool Equals(object obj) => obj is ResourceSet other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Gold, Wood, Stone);

        public override string ToString() => $"gold:{Gold} wood:{Wood} stone:{Stone}";
    }

    /// <summary>문자열 ID(웹 저장 형식)와 열거형 사이의 변환.</summary>
    public static class Ids
    {
        public static readonly string[] BuildingIds = { "keep", "archer", "cannon", "frost", "wall", "mine", "lumber", "quarry", "barracks" };
        public static readonly string[] SpecializationIds = { null, "rapid", "pierce", "blast", "focus", "blizzard", "deep" };
        public static readonly string[] PriorityIds = { "keep", "nearest", "strongest", "ranged" };
        public static readonly string[] HeroIds = { "guardian", "duelist", "ranger" };
        public static readonly string[] ResourceIds = { "gold", "wood", "stone" };

        public static string Id(this BuildingType type) => BuildingIds[(int)type];
        public static string Id(this Specialization spec) => SpecializationIds[(int)spec];
        public static string Id(this TargetPriority priority) => PriorityIds[(int)priority];
        public static string Id(this HeroId hero) => HeroIds[(int)hero];

        public static bool TryParseBuilding(string id, out BuildingType type) => TryParse(BuildingIds, id, out type);
        public static bool TryParseSpecialization(string id, out Specialization spec)
        {
            if (id == null) { spec = Specialization.None; return true; }
            return TryParse(SpecializationIds, id, out spec);
        }
        public static bool TryParsePriority(string id, out TargetPriority priority) => TryParse(PriorityIds, id, out priority);
        public static bool TryParseHero(string id, out HeroId hero) => TryParse(HeroIds, id, out hero);

        private static bool TryParse<T>(string[] ids, string id, out T value) where T : struct, Enum
        {
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != null && ids[i] == id)
                {
                    value = (T)Enum.ToObject(typeof(T), i);
                    return true;
                }
            }
            value = default;
            return false;
        }

        public static string FrontName(Front front) => front == Front.North ? "북쪽" : front == Front.West ? "서쪽" : "동쪽";
    }

    /// <summary>명령 결과. Error가 null이면 성공.</summary>
    public readonly struct CommandResult
    {
        public readonly string Error;

        public CommandResult(string error) { Error = error; }

        public bool Ok => Error == null;

        public static readonly CommandResult Success = new CommandResult(null);

        public static CommandResult Fail(string error) => new CommandResult(error);

        public override string ToString() => Error ?? "ok";
    }

    public enum SimEventType { Death, Ruin, Shot, Meteor, Repair, StoneImpact, Slam }

    /// <summary>화면 연출용 시뮬레이션 이벤트. 시뮬레이션 상태를 바꾸지 않는다.</summary>
    public struct SimEvent
    {
        public SimEventType Type;
        public double X;
        public double Z;
        public bool Boss;
        public BuildingType Kind;
        public int BuildingId;
        public double FromX;
        public double FromZ;
        public int Rank;
        public Specialization Specialization;
        public double Splash;
        public double Radius;
    }
}
