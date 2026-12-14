namespace DefenceWeb.Simulation
{
    /// <summary>
    /// 적 슬롯 데이터(SoA). 웹의 Float32Array/Uint8Array 구성을 그대로 따른다.
    /// 슬롯은 재사용되며 Generation으로 낡은 참조를 구분한다.
    /// </summary>
    public sealed class EnemyUnits
    {
        public readonly Float32Buffer X;
        public readonly Float32Buffer Z;
        public readonly Float32Buffer Hp;
        public readonly Float32Buffer MaxHp;
        public readonly Float32Buffer Slow;
        public readonly Float32Buffer SlowFactor;
        public readonly Float32Buffer Attack;
        public readonly Float32Buffer Phase;
        public readonly Float32Buffer LastHit;
        public readonly Float32Buffer LastAttack;
        public readonly Float32Buffer Facing;
        public readonly Float32Buffer Cast;
        public readonly Float32Buffer CastX;
        public readonly Float32Buffer CastZ;
        public readonly Float32Buffer SpecialCooldown;
        public readonly Float32Buffer ScanCooldown;
        public readonly Float32Buffer Wither;
        public readonly Float32Buffer Stun;

        public readonly byte[] BossKind, BossStage, BossTargets;
        public readonly Float32Buffer BossDX, BossDZ, BossX2, BossZ2;
        public readonly byte[] Role;
        public readonly Float32Buffer Charge, ChargeX, ChargeZ, HealX, HealZ;
        public readonly double[] HealedAt;
        public readonly byte[] Siege;
        public readonly byte[] Attacking;
        public readonly byte[] Ranged;
        public readonly byte[] Active;
        public readonly byte[] Boss;

        public readonly int[] CastTarget;
        public readonly int[] RetaliateTarget;
        public readonly double[] RetaliateUntil;
        public readonly double[] RetaliateReadyAt;
        public readonly uint[] Generation;

        public EnemyUnits(int capacity)
        {
            X = new Float32Buffer(capacity);
            Z = new Float32Buffer(capacity);
            Hp = new Float32Buffer(capacity);
            MaxHp = new Float32Buffer(capacity);
            Slow = new Float32Buffer(capacity);
            SlowFactor = new Float32Buffer(capacity);
            Attack = new Float32Buffer(capacity);
            Phase = new Float32Buffer(capacity);
            LastHit = new Float32Buffer(capacity);
            LastAttack = new Float32Buffer(capacity);
            Facing = new Float32Buffer(capacity);
            Cast = new Float32Buffer(capacity);
            CastX = new Float32Buffer(capacity);
            CastZ = new Float32Buffer(capacity);
            SpecialCooldown = new Float32Buffer(capacity);
            ScanCooldown = new Float32Buffer(capacity);
            Wither = new Float32Buffer(capacity);
            Stun = new Float32Buffer(capacity);
            BossKind=new byte[capacity]; BossStage=new byte[capacity]; BossTargets=new byte[capacity];
            BossDX=new Float32Buffer(capacity); BossDZ=new Float32Buffer(capacity); BossX2=new Float32Buffer(capacity); BossZ2=new Float32Buffer(capacity);
            Role = new byte[capacity];
            Charge=new Float32Buffer(capacity); ChargeX=new Float32Buffer(capacity); ChargeZ=new Float32Buffer(capacity);
            HealX=new Float32Buffer(capacity); HealZ=new Float32Buffer(capacity); HealedAt=new double[capacity];
            for(int i=0;i<capacity;i++) HealedAt[i]=-100;
            Siege = new byte[capacity];
            Attacking = new byte[capacity];
            Ranged = new byte[capacity];
            Active = new byte[capacity];
            Boss = new byte[capacity];
            CastTarget = new int[capacity];
            RetaliateTarget = new int[capacity];
            RetaliateUntil = new double[capacity];
            RetaliateReadyAt = new double[capacity];
            Generation = new uint[capacity];
        }

        public bool IsSpecial(int i) => Boss[i] != 0 || Siege[i] != 0 || Ranged[i] != 0;
    }

    /// <summary>피해 기록 링 버퍼. 화면의 체력바·피해 숫자가 읽는다. 웹 damage-feedback.js DamageFeed.</summary>
    public sealed class DamageFeed
    {
        public const int DefaultCapacity = 2048;

        public struct Item
        {
            public int Id;
            public uint Generation;
            public double X;
            public double Z;
            public bool Boss;
            public double Amount;
            public double Hp;
            public double MaxHp;
            public double Time;
        }

        public readonly Item[] Items;
        public readonly int Capacity;
        public int Read;
        public int Count;
        public int Dropped;

        public DamageFeed(int capacity = DefaultCapacity)
        {
            Capacity = capacity;
            Items = new Item[capacity];
        }

        public void Record(EnemyUnits u, int id, double amount, double hp, double time)
        {
            if (!(amount > 0) || !JsMath.IsFinite(amount)) return;
            if (Count == Capacity) { Dropped++; return; }
            ref var e = ref Items[(Read + Count) % Capacity];
            e.Id = id;
            e.Generation = u.Generation[id];
            e.X = u.X[id];
            e.Z = u.Z[id];
            e.Boss = u.Boss[id] != 0;
            e.Amount = amount;
            e.Hp = System.Math.Max(0, hp);
            e.MaxHp = u.MaxHp[id];
            e.Time = time;
            Count++;
        }

        public bool TryDequeue(out Item item)
        {
            if (Count == 0) { item = default; return false; }
            item = Items[Read];
            Read = (Read + 1) % Capacity;
            Count--;
            return true;
        }

        public void Clear()
        {
            Read = 0;
            Count = 0;
        }
    }

    /// <summary>투석병의 돌. 웹 stones 풀.</summary>
    public sealed class Stone
    {
        public bool Active;
        public double Age;
        public int Target;
        public double X;
        public double Z;
        public double FromX;
        public double FromZ;
    }
}
