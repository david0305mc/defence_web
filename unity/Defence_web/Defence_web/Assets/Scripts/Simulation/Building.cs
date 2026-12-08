namespace DefenceWeb.Simulation
{
    /// <summary>타워 전투 수치. 웹 tower-growth.js towerStats 결과.</summary>
    public sealed class TowerStats
    {
        public double Damage;
        public double Range;
        public double Interval;
        public double Splash;
        /// <summary>둔화 배율. 0이면 둔화 없음(웹의 undefined).</summary>
        public double Slow;
        public double SlowDuration;
        public int Pierce;
        public double PierceWidth;
    }

    public sealed class Building
    {
        public int Id;
        public BuildingType Type;
        public int X;
        public int Z;
        public int Rotation;
        public int Level = 1;
        public int Rank = 1;
        public Specialization Specialization;
        public double Hp;
        public double MaxHp;
        public double Cooldown;
        public int Target = -1;
        public uint TargetGeneration;
        public TargetPriority TargetPriority;
        /// <summary>마지막 피격 시각. 웹에서는 피격 전 undefined다.</summary>
        public double? LastHit;

        // combatStats 캐시
        internal TowerStats Combat;
        internal int CombatLevel;
        internal int CombatRank;
        internal Specialization CombatBranch;

        public BuildingDef Def => GameConfig.Buildings[Type];

        public int Size => GameConfig.Buildings[Type].Size;

        public Building Clone()
        {
            var copy = (Building)MemberwiseClone();
            copy.Combat = null;
            return copy;
        }
    }
}
