using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 전투 이펙트: 섬광·연기·충격파 고리·포탄(꼬리 포함)·화살.
    /// 웹 combat-effects.js 포팅. 모든 효과는 고정 크기 풀을 쓰고, 발생할 때 메시를 새로 만들지 않는다.
    /// 좌표는 Unity 월드 좌표다.
    /// </summary>
    public sealed class CombatEffects
    {
        public const int FlashCapacity = 192, SmokeCapacity = 64, RingCapacity = 32, ProjectileCapacity = 64, ArrowCapacity = 96;
        public const float FlightMin = .28f, FlightMax = .48f, ProjectileSize = .24f, ArrowFlightMin = .2f, ArrowFlightMax = .36f;

        /// <summary>일정 시간 움직이다 사라지는 입자 묶음(웹 Batch).</summary>
        private sealed class ParticleBatch
        {
            private struct Particle
            {
                public float Life, Total, Size, Growth, Gravity, Alpha;
                public Vector3 Position, Velocity;
                public Color Color;
                public bool Newborn;
            }

            private readonly Particle[] _items;
            private readonly int[] _free;
            private readonly int[] _active;
            private readonly InstanceBatch _draw;
            private readonly bool _ring;
            private readonly bool _additive;
            private int _freeCount;
            public int Count;
            public int Dropped;

            public int FreeCount => _freeCount;

            public ParticleBatch(Mesh mesh, FxBlend blend, int capacity, bool ring, float alpha = 1)
            {
                _items = new Particle[capacity];
                _free = new int[capacity];
                _active = new int[capacity];
                for (int i = 0; i < capacity; i++) _free[i] = capacity - 1 - i;
                _freeCount = capacity;
                _draw = new InstanceBatch(mesh, FxMaterials.Get(blend), capacity);
                _ring = ring;
                _additive = blend == FxBlend.Additive;
                _baseAlpha = alpha;
            }

            private readonly float _baseAlpha;

            public bool Emit(Vector3 p, Vector3 v, float size, float life, int color, float growth = 0, float gravity = 0)
            {
                if (_freeCount == 0)
                {
                    Dropped++;
                    return false;
                }
                int slot = _free[--_freeCount];
                _items[slot] = new Particle
                {
                    Position = p,
                    Velocity = v,
                    Size = size,
                    Life = life,
                    Total = life,
                    Color = Palette.ToColor(color),
                    Growth = growth,
                    Gravity = gravity,
                    Newborn = true,
                };
                _active[Count++] = slot;
                return true;
            }

            public void Update(float dt)
            {
                for (int a = 0; a < Count;)
                {
                    int slot = _active[a];
                    ref var p = ref _items[slot];
                    float step = p.Newborn ? 0 : dt;
                    p.Newborn = false;
                    p.Life -= step;
                    if (p.Life <= 0)
                    {
                        _free[_freeCount++] = slot;
                        _active[a] = _active[--Count];
                        continue;
                    }
                    p.Position += p.Velocity * step;
                    p.Velocity.y -= p.Gravity * step;
                    float t = 1 - p.Life / p.Total;
                    float scale = Mathf.Max(.001f, p.Size * (1 + p.Growth * t) * (_ring ? 1 : Mathf.Min(1, (1 - t) * 3)));
                    var position = new Vector3(p.Position.x, Mathf.Max(.08f, p.Position.y), p.Position.z);
                    var rotation = _ring ? Quaternion.identity : Quaternion.Euler(0, -t * 2 * Mathf.Rad2Deg, 0);
                    var c = p.Color;
                    c.a = _additive ? (1 - t) * (1 - t) : _baseAlpha;
                    _draw.Add(Matrix4x4.TRS(position, rotation, Vector3.one * scale), c);
                    a++;
                }
                _draw.Draw();
            }

            public void Clear()
            {
                Count = 0;
                _freeCount = _items.Length;
                for (int i = 0; i < _items.Length; i++) _free[i] = _items.Length - 1 - i;
            }
        }

        private struct Flight
        {
            public bool Active, Newborn;
            public float Age, Duration, Arc, Radius;
            public Vector3 From;
            public float X, Z;
        }

        private readonly ParticleBatch _flash;
        private readonly ParticleBatch _smoke;
        private readonly ParticleBatch _ring;
        private readonly Flight[] _shells = new Flight[ProjectileCapacity];
        private readonly Flight[] _arrows = new Flight[ArrowCapacity];
        private readonly InstanceBatch _shellCores;
        private readonly InstanceBatch _shellTails;
        private readonly InstanceBatch _arrowShafts;
        private readonly InstanceBatch _arrowHeads;
        private readonly InstanceBatch _buildingSmoke;
        private static readonly Color ShellColor = Palette.ToColor(0xe95b17);
        private static readonly Color TailColor = Palette.ToColor(0xffd98a, .8f);
        private static readonly Color ShaftColor = Palette.ToColor(0xffe09a);
        private static readonly Color HeadColor = Palette.ToColor(0x59301b);
        private static readonly Color SmokeColor = Palette.ToColor(0x5a5b51, .35f);

        public bool Enabled = true;
        public int OmittedDeaths;

        public CombatEffects()
        {
            var sphere = MeshFactory.Icosahedron(1);
            _flash = new ParticleBatch(sphere, FxBlend.Additive, FlashCapacity, false);
            _smoke = new ParticleBatch(sphere, FxBlend.Alpha, SmokeCapacity, false, .32f);
            _ring = new ParticleBatch(MeshFactory.Ring(.82f, 1, 24), FxBlend.Additive, RingCapacity, true);
            _shellCores = new InstanceBatch(sphere, FxMaterials.Get(FxBlend.Opaque), ProjectileCapacity);
            _shellTails = new InstanceBatch(sphere, FxMaterials.Get(FxBlend.Additive), ProjectileCapacity * 3);
            // 화살대는 Z 방향으로 놓인 막대, 촉은 앞쪽(+Z) 끝의 사각뿔.
            _arrowShafts = new InstanceBatch(MeshFactory.Box(.11f, .11f, .85f), FxMaterials.Get(FxBlend.Opaque), ArrowCapacity);
            _arrowHeads = new InstanceBatch(ArrowHead(), FxMaterials.Get(FxBlend.Opaque), ArrowCapacity);
            _buildingSmoke = new InstanceBatch(sphere, FxMaterials.Get(FxBlend.Alpha), 1250);
        }

        private static Mesh ArrowHead()
        {
            var cone = MeshFactory.Cone(.19f, .36f, 4);
            var mesh = Object.Instantiate(cone);
            var vertices = mesh.vertices;
            // 위(+Y)를 향한 뿔을 앞(+Z)으로 눕히고 끝으로 옮긴다.
            var rotation = Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < vertices.Length; i++) vertices[i] = rotation * vertices[i] + new Vector3(0, 0, .54f);
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.name = "ArrowHead";
            return mesh;
        }

        public void Cannon(Vector3 muzzle, Vector3 target, float radius)
        {
            if (!Enabled) return;
            float dx = target.x - muzzle.x, dz = target.z - muzzle.z, len = Mathf.Max(.0001f, Mathf.Sqrt(dx * dx + dz * dz));
            float ux = dx / len, uz = dz / len;
            _flash.Emit(muzzle, new Vector3(ux * .8f, .2f, uz * .8f), .32f, .11f, 0xffe4a2, 1.5f);
            _smoke.Emit(muzzle, new Vector3(ux * .6f, .7f, uz * .6f), .25f, .48f, 0xb6ac91, 2);
            int slot = FindFree(_shells);
            if (slot < 0)
            {
                Impact(target.x, target.z, radius);
                return;
            }
            _shells[slot] = new Flight
            {
                Active = true,
                Newborn = true,
                Duration = Mathf.Clamp(len / 22, FlightMin, FlightMax),
                From = muzzle,
                X = target.x,
                Z = target.z,
                Arc = Mathf.Min(1.1f, .35f + len * .06f),
                Radius = radius,
            };
        }

        public void Impact(float x, float z, float radius)
        {
            _flash.Emit(new Vector3(x, .65f, z), new Vector3(0, .3f, 0), .5f, .16f, 0xffdc8a, 1.8f);
            _ring.Emit(new Vector3(x, .13f, z), Vector3.zero, radius * .55f, .34f, 0xe7ae55, .85f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                _flash.Emit(new Vector3(x, .5f, z), new Vector3(Mathf.Cos(a) * 2, 1.3f + (i % 2) * .5f, Mathf.Sin(a) * 2), .09f, .28f, 0xffbd59, 0, 6);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3;
                _smoke.Emit(new Vector3(x + Mathf.Cos(a) * .22f, .3f, z + Mathf.Sin(a) * .22f), new Vector3(Mathf.Cos(a) * .55f, .6f, Mathf.Sin(a) * .55f), .32f, .55f, 0xb9ab8e, 2);
            }
        }

        public void Arrow(Vector3 from, Vector3 target)
        {
            if (!Enabled) return;
            int slot = FindFree(_arrows);
            if (slot < 0)
            {
                ArrowImpact(target.x, target.z);
                return;
            }
            float distance = Mathf.Sqrt((target.x - from.x) * (target.x - from.x) + (target.z - from.z) * (target.z - from.z));
            _arrows[slot] = new Flight
            {
                Active = true,
                Newborn = true,
                Duration = Mathf.Clamp(distance / 28, ArrowFlightMin, ArrowFlightMax),
                From = from,
                X = target.x,
                Z = target.z,
                Arc = .25f + Mathf.Min(.5f, distance * .03f),
            };
        }

        private void ArrowImpact(float x, float z)
        {
            _flash.Emit(new Vector3(x, .7f, z), Vector3.zero, .23f, .14f, 0xfff4be, .6f);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3;
                _flash.Emit(new Vector3(x, .65f, z), new Vector3(Mathf.Cos(a) * 1.6f, .8f, Mathf.Sin(a) * 1.6f), .08f, .2f, 0xffd078, 0, 4);
            }
        }

        /// <summary>처치 연출. 대량 처치 중에도 포격 섬광 자리를 남긴다.</summary>
        public void Death(float x, float z, bool boss)
        {
            if (!Enabled) return;
            if (_flash.FreeCount < 48)
            {
                OmittedDeaths++;
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3;
                _flash.Emit(new Vector3(x, .6f, z), new Vector3(Mathf.Cos(a) * .8f, 1.1f, Mathf.Sin(a) * .8f), boss ? .18f : .09f, .24f, 0xc5d391, 0, 5);
            }
        }

        /// <summary>절반 이하로 부서진 건물 위로 오르는 연기(웹 renderBuildingDamage).</summary>
        public void BuildingSmoke(Kingdom sim, double time)
        {
            foreach (var b in sim.Buildings)
            {
                if (b.Hp <= 0 || b.Hp >= b.MaxHp * .5) continue;
                var center = Coords.World(Kingdom.CenterX(b), Kingdom.CenterZ(b));
                float top = b.Type == BuildingType.Keep ? 3.7f : b.Type == BuildingType.Wall ? 1.6f : 2.5f;
                for (int j = 0; j < 2; j++)
                {
                    float p = (float)((time * .5 + b.Id * .37 + j * .5) % 1);
                    var position = new Vector3(center.x + Mathf.Sin(b.Id + p * 3) * .2f, top + p * 1.4f, center.z);
                    float scale = .12f + Mathf.Sin(p * Mathf.PI) * .28f;
                    _buildingSmoke.Add(Matrix4x4.TRS(position, Quaternion.Euler(p * Mathf.Rad2Deg, p * Mathf.Rad2Deg, 0), Vector3.one * scale), SmokeColor);
                }
            }
            _buildingSmoke.Draw();
        }

        private static int FindFree(Flight[] flights)
        {
            for (int i = 0; i < flights.Length; i++)
                if (!flights[i].Active) return i;
            return -1;
        }

        public void Update(float dt)
        {
            for (int i = 0; i < _shells.Length; i++)
            {
                ref var p = ref _shells[i];
                if (!p.Active) continue;
                p.Age += p.Newborn ? 0 : dt;
                p.Newborn = false;
                if (p.Age >= p.Duration)
                {
                    p.Active = false;
                    Impact(p.X, p.Z, p.Radius);
                    continue;
                }
                float t = p.Age / p.Duration;
                for (int j = 0; j < 4; j++)
                {
                    float u = Mathf.Max(0, t - j * .09f);
                    var position = new Vector3(p.From.x + (p.X - p.From.x) * u, p.From.y + (.65f - p.From.y) * u + 4 * p.Arc * u * (1 - u), p.From.z + (p.Z - p.From.z) * u);
                    float size = j == 0 ? ProjectileSize : .19f * (1 - j * .2f);
                    var matrix = Matrix4x4.TRS(position, Quaternion.Euler(0, p.Age * 8 * Mathf.Rad2Deg, 0), Vector3.one * size);
                    if (j == 0) _shellCores.Add(matrix, ShellColor);
                    else _shellTails.Add(matrix, TailColor);
                }
            }
            for (int i = 0; i < _arrows.Length; i++)
            {
                ref var p = ref _arrows[i];
                if (!p.Active) continue;
                p.Age += p.Newborn ? 0 : dt;
                p.Newborn = false;
                if (p.Age >= p.Duration)
                {
                    p.Active = false;
                    ArrowImpact(p.X, p.Z);
                    continue;
                }
                float t = p.Age / p.Duration, dx = p.X - p.From.x, dz = p.Z - p.From.z;
                var position = new Vector3(p.From.x + dx * t, p.From.y + (.65f - p.From.y) * t + 4 * p.Arc * t * (1 - t), p.From.z + dz * t);
                var direction = new Vector3(dx, .65f - p.From.y + 4 * p.Arc * (1 - 2 * t), dz);
                var rotation = direction.sqrMagnitude < 1e-8f ? Quaternion.LookRotation(Vector3.down) : Quaternion.LookRotation(direction.normalized);
                var matrix = Matrix4x4.TRS(position, rotation, Vector3.one);
                _arrowShafts.Add(matrix, ShaftColor);
                _arrowHeads.Add(matrix, HeadColor);
            }
            _shellCores.Draw();
            _shellTails.Draw();
            _arrowShafts.Draw();
            _arrowHeads.Draw();
            _flash.Update(dt);
            _smoke.Update(dt);
            _ring.Update(dt);
        }

        public void Clear()
        {
            _flash.Clear();
            _smoke.Clear();
            _ring.Clear();
            for (int i = 0; i < _shells.Length; i++) _shells[i].Active = false;
            for (int i = 0; i < _arrows.Length; i++) _arrows[i].Active = false;
        }
    }
}
