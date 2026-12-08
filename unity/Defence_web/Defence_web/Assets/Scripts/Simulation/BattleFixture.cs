using System;

namespace DefenceWeb.Simulation
{
    /// <summary>
    /// 성능 측정용 지속 부하 전투. 웹 benchmark.js BattleFixture 포팅.
    /// 실제 시뮬레이션을 쓰며, 건물은 측정 중 무너지지 않게 체력을 크게 둔다.
    /// </summary>
    public sealed class BattleFixture
    {
        public const uint DefaultSeed = 0x5EED;

        public enum Scenario { Splash, Archer, Movement }

        public readonly Kingdom Sim;
        public readonly Scenario Kind;
        public int Target = 500;
        public int Recycled;
        public int Replenished;

        public BattleFixture(Scenario scenario = Scenario.Splash, uint seed = DefaultSeed, int target = 500)
        {
            Kind = scenario;
            Target = target;
            var s = Sim = new Kingdom(null, new KingdomOptions { Random = RandomSources.Seeded(seed), HeroEnabled = false });
            s.Buildings.Clear();
            s.NextId = 1;
            s.Add(BuildingType.Keep, 11, 11);
            if (scenario != Scenario.Movement)
            {
                for (int x = 8; x <= 16; x++)
                {
                    s.Add(BuildingType.Wall, x, 8);
                    s.Add(BuildingType.Wall, x, 16);
                }
                for (int z = 9; z < 16; z++)
                {
                    s.Add(BuildingType.Wall, 8, z);
                    s.Add(BuildingType.Wall, 16, z);
                }
            }
            if (scenario == Scenario.Archer || scenario == Scenario.Splash)
            {
                int[,] positions = { { 9, 9 }, { 12, 9 }, { 15, 9 }, { 9, 12 }, { 15, 12 }, { 9, 15 }, { 12, 15 }, { 15, 15 } };
                for (int i = 0; i < positions.GetLength(0); i++)
                {
                    var type = scenario == Scenario.Archer ? BuildingType.Archer : i % 2 == 1 ? BuildingType.Frost : BuildingType.Cannon;
                    s.Add(type, positions[i, 0], positions[i, 1]);
                }
            }
            // 명시적 지속 부하: 공격은 실제로 일어나고 건물은 측정 동안 버틴다.
            foreach (var b in s.Buildings) b.Hp = b.MaxHp = 1e9;
            s.Auto = false;
            s.Running = true;
            s.StartWave();
            s.SpawnTimer = double.PositiveInfinity;
            s.Spawned = 0;
            s.RebuildOccupancy();
            s.UpdateField();
            Refill();
            s.Events.Clear();
            s.Version++;
        }

        private void Refill()
        {
            var s = Sim;
            while (s.Alive < Target)
            {
                int i = s.Free[s.Free.Count - 1];
                if (!s.Spawn()) throw new InvalidOperationException("Enemy pool exhausted");
                s.Units.Z[i] = 1 + s.Random() * 4;
                Replenished++;
            }
        }

        public void Tick(double dt = GameConfig.Tick)
        {
            var s = Sim;
            s.Tick(dt);
            if (Kind == Scenario.Movement)
            {
                for (int i = 0; i < GameConfig.Capacity; i++)
                {
                    if (s.Units.Active[i] != 0 && s.Units.Z[i] > 9.5)
                    {
                        s.Units.Active[i] = 0;
                        s.Free.Add(i);
                        s.Alive--;
                        Recycled++;
                    }
                }
            }
            Refill();
        }
    }
}
