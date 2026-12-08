using System.Globalization;
using System.Linq;
using System.Text;
using DefenceWeb.Simulation;

namespace DefenceWeb.Tests
{
    /// <summary>웹 테스트(kingdom/tests)의 공통 도우미를 옮긴 것.</summary>
    internal static class TestUtil
    {
        public const double FixedNow = 1700000000000;

        public static Kingdom Game(RandomSource random = null, bool hero = true) =>
            new Kingdom(null, new KingdomOptions { Random = random, HeroEnabled = hero, NowMs = () => FixedNow });

        public static Kingdom Load(SaveData save, bool hero = true) =>
            new Kingdom(save.Clone(), new KingdomOptions { HeroEnabled = hero, NowMs = () => FixedNow });

        /// <summary>웹 emptyCell: 궁수 타워를 지을 수 있는 첫 칸.</summary>
        public static (int x, int z) EmptyCell(Kingdom s)
        {
            for (int z = 6; z < 19; z++)
                for (int x = 6; x < 19; x++)
                    if (s.Validate(BuildingType.Archer, x, z) == null) return (x, z);
            return (-1, -1);
        }

        public static string Num(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        public static string BuildingsText(Kingdom s) => BuildingsText(s.Serialize());

        public static string BuildingsText(SaveData save)
        {
            var sb = new StringBuilder();
            foreach (var b in save.buildings)
                sb.Append($"{b.id},{b.type},{b.x},{b.z},{b.rotation},{b.level},{Num(b.hp)},{Num(b.maxHp)},{b.rank},{b.specialization},{b.targetPriority};");
            return sb.ToString();
        }

        /// <summary>저장 상태 전체(저장 시각 제외)를 비교용 문자열로 만든다.</summary>
        public static string Snapshot(Kingdom s)
        {
            var v = s.Serialize();
            var r = v.resources;
            return $"{v.saveVersion}|{v.hero.selected},{v.hero.stacks},{v.hero.autoSkills}|{v.campaignComplete}|{Num(r.gold.Value)},{Num(r.wood.Value)},{Num(r.stone.Value)}|"
                + $"{BuildingsText(v)}|{v.wave}|{v.territory}|{Num(v.rally.x)},{Num(v.rally.z)}|{v.auto}|{v.battleInterrupted}|{v.pendingResult?.wave}";
        }

        public static int[] OccupancyCopy(Kingdom s) => s.Occupancy.ToArray();

        public static int LastSpawned(Kingdom s) => GameConfig.Capacity - s.Free.Count - 1;

        public static int FirstActive(Kingdom s)
        {
            for (int i = 0; i < GameConfig.Capacity; i++)
                if (s.Units.Active[i] != 0) return i;
            return -1;
        }

        public static int CountEvents(Kingdom s, SimEventType type) => s.Events.Count(e => e.Type == type);
    }
}
