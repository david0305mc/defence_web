using DefenceWeb.Simulation;
using NUnit.Framework;

namespace DefenceWeb.Tests
{
    /// <summary>성능 측정용 지속 부하 전투(웹 benchmark.js BattleFixture)가 목표 수를 유지하고 건물을 통과하지 않는지.</summary>
    [TestFixture]
    public class BenchmarkFixtureTests
    {
        [Test]
        public void SustainedLoadKeepsTargetAliveWithoutEnteringBuildings()
        {
            foreach (int target in new[] { 500, 1000, 2000 })
            {
                var fixture = new BattleFixture(BattleFixture.Scenario.Splash, BattleFixture.DefaultSeed, target);
                var s = fixture.Sim;
                for (int t = 0; t < 150; t++) fixture.Tick();
                Assert.AreEqual(target, s.Alive);
                Assert.AreEqual(GameState.Battle, s.State);
                for (int i = 0; i < GameConfig.Capacity; i++)
                {
                    if (s.Units.Active[i] == 0) continue;
                    double x = s.Units.X[i], z = s.Units.Z[i];
                    Assert.IsTrue(JsMath.IsFinite(x) && JsMath.IsFinite(z) && x >= 0 && z >= 0 && x < GameConfig.Size && z < GameConfig.Size);
                    Assert.AreEqual(0, s.Occupancy[JsMath.RoundToInt(z) * GameConfig.Size + JsMath.RoundToInt(x)]);
                }
                Assert.Greater(fixture.Replenished, target);
            }
        }
    }
}
