using System;

namespace DefenceWeb.Simulation
{
    /// <summary>가중치 경로 탐색용 최소 힙. 웹 simulation.js MinHeap.</summary>
    public sealed class MinHeap
    {
        public struct Node
        {
            public int Cell;
            public double Cost;
        }

        private Node[] _nodes = new Node[64];
        private int _count;

        public int Size => _count;

        public void Clear() => _count = 0;

        public void Push(int cell, double cost)
        {
            if (_count == _nodes.Length) Array.Resize(ref _nodes, _nodes.Length * 2);
            var a = _nodes;
            int i = _count++;
            var n = new Node { Cell = cell, Cost = cost };
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (a[p].Cost <= cost) break;
                a[i] = a[p];
                i = p;
            }
            a[i] = n;
        }

        public Node Pop()
        {
            var a = _nodes;
            var r = a[0];
            var n = a[--_count];
            if (_count > 0)
            {
                int i = 0;
                while (i * 2 + 1 < _count)
                {
                    int c = i * 2 + 1;
                    if (c + 1 < _count && a[c + 1].Cost < a[c].Cost) c++;
                    if (a[c].Cost >= n.Cost) break;
                    a[i] = a[c];
                    i = c;
                }
                a[i] = n;
            }
            return r;
        }
    }

    /// <summary>영웅·보병 보행 필드. 웹 walk-field.js.</summary>
    public static class WalkField
    {
        public static readonly int[,] Dirs = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };

        public static bool Walkable(Kingdom sim, int x, int z)
        {
            const int n = GameConfig.Size;
            return x >= 0 && z >= 0 && x < n && z < n && sim.Occupancy[z * n + x] == 0;
        }

        /// <summary>실수 좌표 버전. 정수가 아니면 걸을 수 없다(웹 Number.isInteger 검사).</summary>
        public static bool Walkable(Kingdom sim, double x, double z)
        {
            if (!JsMath.IsInteger(x) || !JsMath.IsInteger(z)) return false;
            if (x < 0 || z < 0 || x >= GameConfig.Size || z >= GameConfig.Size) return false;
            return Walkable(sim, (int)x, (int)z);
        }

        public static void Fill(Kingdom sim, short[] field, short[] queue, double x, double z)
        {
            const int n = GameConfig.Size;
            for (int i = 0; i < field.Length; i++) field[i] = -1;
            if (!Walkable(sim, x, z)) return;
            int read = 0, write = 0;
            int start = (int)z * n + (int)x;
            field[start] = 0;
            queue[write++] = (short)start;
            while (read < write)
            {
                int i = queue[read++];
                int cx = i % n, cz = i / n;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + Dirs[d, 0], nz = cz + Dirs[d, 1];
                    int j = nz * n + nx;
                    if (Walkable(sim, nx, nz) && field[j] < 0)
                    {
                        field[j] = (short)(field[i] + 1);
                        queue[write++] = (short)j;
                    }
                }
            }
        }

        public static bool ClearSegment(Kingdom sim, double x, double z, double tx, double tz)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(JsMath.Hypot(tx - x, tz - z) / .18));
            for (int j = 0; j <= steps; j++)
            {
                double px = JsMath.Round(x + (tx - x) * j / steps);
                double pz = JsMath.Round(z + (tz - z) * j / steps);
                if (!Walkable(sim, px, pz)) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// 보복 경로: 공유되는 제한 거리 역방향 BFS. 대상 건물 자리만 통과 가능한 점유로 본다.
    /// 웹 retaliation-routes.js.
    /// </summary>
    public sealed class RetaliationRoutes
    {
        public sealed class Entry
        {
            public int Id;
            public int Revision = -1;
            public int Used;
            public short[] Directions;
            public short[] Distance;
        }

        private readonly int _size;
        private readonly int _maxSteps;
        private readonly int _buildsPerTick;
        private readonly ushort[] _queue;
        private readonly Entry[] _entries;
        private int _remaining;
        private int _clock;

        public int BuildCount { get; private set; }

        public RetaliationRoutes(int size, RetaliationDef def)
        {
            _size = size;
            _maxSteps = def.MaxSteps;
            _buildsPerTick = def.BuildsPerTick;
            _queue = new ushort[size * size];
            _entries = new Entry[def.CacheSize];
            for (int i = 0; i < _entries.Length; i++)
                _entries[i] = new Entry { Directions = new short[size * size], Distance = new short[size * size] };
        }

        public void BeginTick() => _remaining = _buildsPerTick;

        /// <summary>경로를 반환한다. 이번 Tick의 재계산 예산이 없으면 null.</summary>
        public Entry Get(int targetId, int targetX, int targetZ, int footprint, int[] occupancy, int revision)
        {
            foreach (var e in _entries)
            {
                if (e.Id == targetId && e.Revision == revision)
                {
                    e.Used = ++_clock;
                    return e;
                }
            }
            if (_remaining == 0) return null;
            _remaining--;
            BuildCount++;
            Entry entry = _entries[0];
            for (int i = 1; i < _entries.Length; i++)
                if (!(entry.Used <= _entries[i].Used)) entry = _entries[i];
            entry.Id = targetId;
            entry.Revision = revision;
            entry.Used = ++_clock;

            var directions = entry.Directions;
            var distance = entry.Distance;
            int n = _size;
            var q = _queue;
            for (int i = 0; i < directions.Length; i++) { directions[i] = -1; distance[i] = -1; }
            int head = 0, tail = 0;
            for (int z = targetZ; z < targetZ + footprint; z++)
            {
                for (int x = targetX; x < targetX + footprint; x++)
                {
                    int cell = z * n + x;
                    distance[cell] = 0;
                    q[tail++] = (ushort)cell;
                }
            }
            while (head < tail)
            {
                int cell = q[head++];
                if (distance[cell] >= _maxSteps) continue;
                int x = cell % n, z = cell / n;
                if (x > 0) Visit(cell - 1, cell);
                if (x < n - 1) Visit(cell + 1, cell);
                if (z > 0) Visit(cell - n, cell);
                if (z < n - 1) Visit(cell + n, cell);
            }
            return entry;

            void Visit(int cell, int from)
            {
                if (distance[cell] >= 0 || occupancy[cell] != 0) return;
                distance[cell] = (short)(distance[from] + 1);
                directions[cell] = (short)from;
                q[tail++] = (ushort)cell;
            }
        }
    }
}
