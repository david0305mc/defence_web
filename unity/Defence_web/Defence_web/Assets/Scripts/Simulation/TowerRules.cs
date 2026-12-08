using System;
using System.Collections.Generic;

namespace DefenceWeb.Simulation
{
    /// <summary>타워 성장·한도·복구 규칙. 웹 tower-growth.js, tower-limits.js, recovery.js.</summary>
    public static class TowerRules
    {
        public static bool IsFusionTower(BuildingType type) => GameConfig.Branches.ContainsKey(type);

        public static int RankOf(Building b) => b.Rank;

        public static BranchDef BranchOf(Building b)
        {
            if (b.Specialization == Specialization.None) return null;
            if (!GameConfig.Branches.TryGetValue(b.Type, out var branches)) return null;
            return branches.TryGetValue(b.Specialization, out var branch) ? branch : null;
        }

        public static double MaxHealth(BuildingType type, int level, int rank)
        {
            double fusion = IsFusionTower(type) ? Math.Pow(GameConfig.Fusion.HpMultiplier, rank - 1) : 1;
            return JsMath.Round(GameConfig.Buildings[type].Hp * (1 + (level - 1) * .4) * fusion);
        }

        public static double MaxHealth(Building b) => MaxHealth(b.Type, b.Level, b.Rank);

        public static TowerStats Stats(Building b) => Stats(b.Type, b.Level, b.Rank, b.Specialization);

        public static TowerStats Stats(BuildingType type, int level, int rank, Specialization specialization)
        {
            var d = GameConfig.Buildings[type];
            int r = IsFusionTower(type) ? rank : 1;
            BranchDef s = null;
            if (specialization != Specialization.None && GameConfig.Branches.TryGetValue(type, out var branches))
                branches.TryGetValue(specialization, out s);
            return new TowerStats
            {
                Damage = d.Damage * (1 + (level - 1) * .45) * Math.Pow(GameConfig.Fusion.DamageMultiplier, r - 1) * (s?.Damage ?? 1),
                Range = d.Range + (d.Range != 0 ? (r - 1) * GameConfig.Fusion.RangePerRank : 0),
                Interval = d.Interval * (s?.Interval ?? 1),
                Splash = s != null && s.Single ? 0 : d.Splash * (s?.Splash ?? 1),
                Slow = s?.Slow ?? d.Slow,
                SlowDuration = d.SlowDuration,
                Pierce = s?.Pierce ?? 0,
                PierceWidth = s?.PierceWidth ?? 0,
            };
        }

        /// <summary>1레벨부터 level까지 강화에 쓴 자원 합계.</summary>
        public static ResourceSet UpgradeInvestment(BuildingType type, int level)
        {
            var total = new ResourceSet();
            var cost = GameConfig.Buildings[type].Cost;
            for (int n = 1; n < level; n++)
            {
                foreach (var r in ResourceSet.All)
                    if (cost[r] != 0) total[r] += Math.Ceiling(cost[r] * (.8 + n * .45));
            }
            return total;
        }

        public static int TowerLimit(BuildingType type, int keepLevel)
        {
            var limits = GameConfig.TowerLimits[Math.Min(2, Math.Max(1, keepLevel))];
            return limits.TryGetValue(type, out int limit) ? limit : int.MaxValue;
        }

        public static ResourceSet DemolitionRefund(Building b)
        {
            var cost = GameConfig.Buildings[b.Type].Cost;
            var refund = new ResourceSet();
            double materials = Math.Pow(2, b.Rank - 1);
            foreach (var r in ResourceSet.All)
                if (cost[r] != 0) refund[r] = Math.Floor(cost[r] * .5 * materials);
            return refund;
        }

        public struct TrimResult
        {
            public List<Building> Buildings;
            public List<Building> Removed;
            public ResourceSet Refund;
        }

        /// <summary>한도를 넘는 타워를 정해진 순서로 정리한다(합성 등급 → 레벨 → 체력 비율 → ID).</summary>
        public static TrimResult TrimTowerExcess(List<Building> buildings, ResourceSet resources, int keepLevel)
        {
            var removed = new List<Building>();
            var refund = new ResourceSet();
            foreach (var type in GameConfig.LimitedTowerTypes)
            {
                var sorted = buildings.FindAll(b => b.Type == type);
                sorted.Sort((a, b) =>
                {
                    double v = b.Rank - a.Rank;
                    if (v == 0) v = b.Level - a.Level;
                    if (v == 0) v = b.Hp / b.MaxHp - a.Hp / a.MaxHp;
                    if (v == 0 || double.IsNaN(v)) v = a.Id - b.Id;
                    return v < 0 ? -1 : v > 0 ? 1 : 0;
                });
                int limit = TowerLimit(type, keepLevel);
                for (int i = limit; i < sorted.Count; i++)
                {
                    removed.Add(sorted[i]);
                    var r = DemolitionRefund(sorted[i]);
                    foreach (var k in ResourceSet.All) refund[k] += r[k];
                }
            }
            foreach (var k in ResourceSet.All)
                refund[k] = Math.Min(refund[k], Math.Max(0, JsMath.MaxSafeInteger - resources[k]));
            var ids = new HashSet<int>();
            foreach (var b in removed) ids.Add(b.Id);
            return new TrimResult
            {
                Buildings = buildings.FindAll(b => !ids.Contains(b.Id)),
                Removed = removed,
                Refund = refund,
            };
        }

        /// <summary>폐허는 투자액의 일부, 살아 있는 건물은 잃은 체력 비율만큼 골드로 정비한다.</summary>
        public static ResourceSet RepairCost(Building b)
        {
            if (b.Hp > 0 || b.Type == BuildingType.Keep)
                return new ResourceSet(Math.Ceiling(Math.Max(0, 1 - b.Hp / b.MaxHp) * GameConfig.Recovery.LiveRepairGold), 0, 0);
            var cost = new ResourceSet();
            var baseCost = GameConfig.Buildings[b.Type].Cost;
            var upgrades = UpgradeInvestment(b.Type, b.Level);
            double materials = IsFusionTower(b.Type) ? Math.Pow(2, b.Rank - 1) : 1;
            foreach (var r in ResourceSet.All)
            {
                double value = baseCost[r] * materials + upgrades[r];
                if (value > 0) cost[r] = Math.Ceiling(value * GameConfig.Recovery.InvestmentRatio);
            }
            return cost;
        }
    }
}
