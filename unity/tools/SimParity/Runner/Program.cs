using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using DefenceWeb.Simulation;

namespace DefenceWeb.SimParity
{
    /// <summary>
    /// 사용:
    ///   dotnet run -- scenarios [scenarios.json] [out-cs.json]   C# 시뮬레이션으로 시나리오 실행
    ///   dotnet run -- tests                                   EditMode 테스트를 NUnit 없이 실행
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0] : "scenarios";
            if (mode == "tests") return MiniTestRunner.Run(args.Skip(1).FirstOrDefault());
            if (mode == "bench") return TickBench();
            string here = AppContext.BaseDirectory;
            string root = FindToolRoot(here);
            string scenarioFile = args.Length > 1 ? args[1] : Path.Combine(root, "scenarios.json");
            string outFile = args.Length > 2 ? args[2] : Path.Combine(root, "out-cs.json");
            var doc = JsonNode.Parse(File.ReadAllText(scenarioFile));
            var results = new JsonArray();
            int snapshots = 0;
            foreach (var scenario in doc["scenarios"].AsArray())
            {
                var r = ScenarioRunner.Run(scenario);
                snapshots += r["snapshots"].AsArray().Count;
                results.Add(r);
            }
            File.WriteAllText(outFile, results.ToJsonString());
            Console.WriteLine($"C#: {results.Count} scenarios, {snapshots} snapshots -> {outFile}");
            return 0;
        }

        /// <summary>렌더링 없이 시뮬레이션 Tick 시간만 잰다(웹 benchmark의 지속 부하 전투).</summary>
        private static int TickBench()
        {
            foreach (int target in new[] { 500, 1000, 2000 })
            {
                var fixture = new BattleFixture(BattleFixture.Scenario.Splash, BattleFixture.DefaultSeed, target);
                for (int i = 0; i < 60; i++) fixture.Tick();
                var samples = new List<double>();
                var watch = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < 600; i++)
                {
                    watch.Restart();
                    fixture.Tick();
                    watch.Stop();
                    samples.Add(watch.Elapsed.TotalMilliseconds);
                }
                samples.Sort();
                Console.WriteLine($"적 {target}: Tick p50 {samples[299]:0.000}ms · p95 {samples[569]:0.000}ms · max {samples[599]:0.000}ms (예산 33.3ms)");
            }
            return 0;
        }

        private static string FindToolRoot(string start)
        {
            var dir = new DirectoryInfo(start);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "scenarios.json"))) dir = dir.Parent;
            return dir?.FullName ?? Directory.GetCurrentDirectory();
        }
    }

    public static class ScenarioRunner
    {
        private const double FixedNow = 1700000000000;
        private static readonly string[] Ordinals = { "first", "second", "third", "fourth" };

        private static int Ref(Kingdom s, string text)
        {
            var parts = text.Split(':');
            Ids.TryParseBuilding(parts[1], out var type);
            var list = s.Buildings.Where(b => b.Type == type).ToList();
            int index = Array.IndexOf(Ordinals, parts[0]);
            return index < list.Count ? list[index].Id : 0;
        }

        private static string StateId(GameState state) => state == GameState.Preparation ? "preparation" : state == GameState.Battle ? "battle" : "result";

        private static string EventId(SimEventType type) => type switch
        {
            SimEventType.Death => "death",
            SimEventType.Ruin => "ruin",
            SimEventType.Shot => "shot",
            SimEventType.Meteor => "meteor",
            SimEventType.Repair => "repair",
            SimEventType.StoneImpact => "stoneImpact",
            _ => "slam",
        };

        private static JsonArray Arr(params object[] values)
        {
            var a = new JsonArray();
            foreach (var v in values) a.Add(v == null ? null : JsonValue.Create(v));
            return a;
        }

        public static JsonObject Snapshot(Kingdom s, int tick)
        {
            var u = s.Units;
            var h = s.Hero;
            var units = new JsonArray();
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                if (u.Active[i] == 0) continue;
                units.Add(Arr(i, u.X[i], u.Z[i], u.Hp[i], u.Slow[i], u.SlowFactor[i], u.Attack[i], u.Cast[i], u.Stun[i], u.Wither[i], u.RetaliateTarget[i], (double)u.Generation[i], u.Role[i], u.Charge[i], u.ChargeX[i], u.ChargeZ[i], u.SpecialCooldown[i], u.HealedAt[i], u.BossKind[i], u.BossStage[i], u.BossTargets[i], u.BossDX[i], u.BossDZ[i], u.BossX2[i], u.BossZ2[i], u.CastX[i], u.CastZ[i]));
            }
            var buildings = new JsonArray();
            foreach (var b in s.Buildings)
                buildings.Add(Arr(b.Id, b.Type.Id(), b.X, b.Z, b.Level, b.Rank, b.Specialization.Id(), b.Hp, b.MaxHp, b.Cooldown, b.Target));
            var soldiers = new JsonArray();
            foreach (var a in s.Infantry.Soldiers)
                if (a.BarracksId != 0) soldiers.Add(Arr(a.Slot, a.BarracksId, a.X, a.Z, a.Hp, a.Target));
            return new JsonObject
            {
                ["t"] = tick,
                ["time"] = s.Time,
                ["state"] = StateId(s.State),
                ["wave"] = s.Wave,
                ["res"] = Arr(s.Resources.Gold, s.Resources.Wood, s.Resources.Stone),
                ["alive"] = s.Alive,
                ["kills"] = s.Kills,
                ["waveKills"] = s.WaveKills,
                ["spawned"] = s.Spawned,
                ["spawnTimer"] = s.SpawnTimer,
                ["pending"] = s.PendingStones,
                ["splits"] = s.PendingSplits,
                ["version"] = s.Version,
                ["occRev"] = s.OccupancyRevision,
                ["free"] = s.Free.Count,
                ["events"] = s.Events.Count,
                ["lastEvent"] = s.Events.Count > 0 ? EventId(s.Events[s.Events.Count - 1].Type) : null,
                ["rally"] = Arr(s.Rally.X, s.Rally.Z),
                ["auto"] = s.Auto,
                ["complete"] = s.CampaignComplete,
                ["territory"] = s.Territory,
                ["buildings"] = buildings,
                ["hero"] = Arr(h.Id.Id(), h.X, h.Z, h.Hp, h.MaxHp, h.Stacks, h.Target, h.QReady, h.RTime, h.WTime, h.ETime,
                    h.Cooldowns[0], h.Cooldowns[1], h.Cooldowns[2], h.Cooldowns[3], h.Zone.Remaining, h.Revive, h.Marching),
                ["soldiers"] = soldiers,
                ["units"] = units,
            };
        }

        private static int NearestEnemy(Kingdom s)
        {
            var u = s.Units;
            var h = s.Hero;
            double best = double.PositiveInfinity;
            int target = -1;
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                if (u.Active[i] == 0) continue;
                double dx = u.X[i] - h.X, dz = u.Z[i] - h.Z;
                double d = dx * dx + dz * dz;
                if (d < best)
                {
                    best = d;
                    target = i;
                }
            }
            return target;
        }

        public static JsonObject Run(JsonNode scenario)
        {
            uint seed = (uint)scenario["seed"].GetValue<int>();
            bool hero = scenario["hero"].GetValue<bool>();
            int every = scenario["snapshotEvery"].GetValue<int>();
            var random = RandomSources.Seeded(seed);
            var options = new KingdomOptions { Random = random, HeroEnabled = hero, NowMs = () => FixedNow };
            var s = new Kingdom(null, options);
            var log = new JsonArray();
            var snapshots = new JsonArray();
            int tick = 0;

            void Step(string play)
            {
                if (play != null)
                {
                    if (s.State == GameState.Result) s.Continue();
                    if (s.State == GameState.Preparation && !s.CampaignComplete && (play == "now" || s.WaveConfig.Boss || !s.Auto)) s.StartWave();
                }
                s.Tick(GameConfig.Tick);
                tick++;
                if (tick % every == 0) snapshots.Add(Snapshot(s, tick));
            }

            void Record(string op, string error) => log.Add(Arr(op, error));

            foreach (var node in scenario["commands"].AsArray())
            {
                var cmd = node.AsArray();
                string op = cmd[0].GetValue<string>();
                double D(int k) => cmd[k].GetValue<double>();
                int I(int k) => (int)cmd[k].GetValue<double>();
                string S(int k) => cmd[k]?.GetValue<string>();
                switch (op)
                {
                    case "running": s.Running = cmd[1].GetValue<bool>(); break;
                    case "resources": s.Resources = new ResourceSet(D(1), D(2), D(3)); break;
                    case "build":
                        Ids.TryParseBuilding(S(1), out var bt);
                        Record(op, s.Build(bt, I(2), I(3)).Error);
                        break;
                    case "upgrade": Record(op, s.Upgrade(Ref(s, S(1))).Error); break;
                    case "expand": Record(op, s.Expand().Error); break;
                    case "selectHero":
                        Ids.TryParseHero(S(1), out var hid);
                        Record(op, s.SelectHero(hid).Error);
                        break;
                    case "setRally": Record(op, s.SetRally(D(1), D(2)).Error); break;
                    case "moveHero": Record(op, s.MoveHero(D(1), D(2)).Error); break;
                    case "clearType":
                        Ids.TryParseBuilding(S(1), out var ct);
                        s.Buildings.RemoveAll(b => b.Type == ct);
                        s.RebuildOccupancy();
                        break;
                    case "fuse": Record(op, s.Fuse(Ref(s, S(1)), Ref(s, S(2)), S(3)).Error); break;
                    case "targetPriority":
                        Ids.TryParsePriority(S(2), out var pr);
                        Record(op, s.SetTargetPriority(Ref(s, S(1)), pr).Error);
                        break;
                    case "spawnRole":
                    {
                        int i=s.Free[s.Free.Count-1];s.Spawn(false,false,false,12,Front.North,(byte)I(1));
                        s.Units.X[i]=D(2);s.Units.Z[i]=D(3);s.Units.Hp[i]=D(4);break;
                    }
                    case "bossAttack": {int i=s.Free[s.Free.Count-1];s.Spawn(true);s.Units.X[i]=D(1);s.Units.Z[i]=D(2);s.Units.SpecialCooldown[i]=0;s.StartBossAttack(i,D(3),D(4),s.Keep.Id);break;}
                    case "damageUnit": s.DamageUnit(I(1),D(2));break;
                    case "wave": s.Wave = I(1); break;
                    case "meteor": Record(op, s.Skill(KingdomSkill.Meteor, D(1), D(2)).Error); break;
                    case "repairSkill": Record(op, s.Skill(KingdomSkill.Repair).Error); break;
                    case "heroAuto": Record(op, s.SetHeroAutoSkills(cmd[1].GetValue<bool>()).Error); break;
                    case "startWave": log.Add(Arr(op, s.StartWave())); break;
                    case "heroSkill":
                    {
                        var key = (HeroSkill)Array.IndexOf(new[] { "q", "w", "e", "r" }, S(1));
                        var p = default(HeroSkillParams);
                        if (cmd.Count > 2 && S(2) == "nearest")
                        {
                            int i = NearestEnemy(s);
                            if (i >= 0)
                                p = s.Hero.SkillTarget(key) == HeroSkillTarget.Point
                                    ? HeroSkillParams.Point(s.Units.X[i], s.Units.Z[i])
                                    : HeroSkillParams.Enemy(i, s.Units.Generation[i]);
                        }
                        Record(op, s.CastHeroSkill(key, p).Error);
                        break;
                    }
                    case "roundtrip":
                    {
                        string raw = DefenceWeb.Persistence.SaveCodec.ToJson(s.Serialize());
                        log.Add(Arr(op, raw));
                        s = new Kingdom(DefenceWeb.Persistence.SaveCodec.FromJson(raw), options);
                        break;
                    }
                    case "ticks": for (int n = 0; n < I(1); n++) Step(null); break;
                    case "play": for (int n = 0; n < I(1); n++) Step("now"); break;
                    case "playAuto": for (int n = 0; n < I(1); n++) Step("auto"); break;
                    default: throw new InvalidOperationException("unknown command " + op);
                }
                var snap = Snapshot(s, tick);
                snap["after"] = op;
                snapshots.Add(snap);
            }
            return new JsonObject { ["name"] = scenario["name"].GetValue<string>(), ["log"] = log, ["snapshots"] = snapshots };
        }
    }
}
