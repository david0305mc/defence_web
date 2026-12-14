using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 시뮬레이션 이벤트를 화면 연출로 바꾼다(웹 game.js spawnEffect).
    /// 포탄·화살·충격·처치는 <see cref="CombatEffects"/>, 예고 원·투석은 <see cref="EnemyFx"/>,
    /// 메테오·수리·폭발 고리·서리/병영 사격선은 여기서 고정 풀로 그린다.
    /// </summary>
    public sealed class EffectsView
    {
        private enum Kind { Burst, Line, Meteor, Repair }

        private struct Fx
        {
            public bool Active, Newborn, Fired;
            public Kind Kind;
            public float Age, Life, Size, Grow;
            public Vector3 From, To;
            public Color Color;
        }

        private readonly PresentationSettings _settings;
        private const int Capacity = 128;
        private readonly Fx[] _items = new Fx[Capacity];
        private readonly InstanceBatch _rings;
        private readonly InstanceBatch _spheres;
        private readonly InstanceBatch _lines;
        private readonly WorldView _world;
        public readonly CombatEffects Combat = new CombatEffects();
        public readonly EnemyFx Enemy = new EnemyFx();
        private double _visualTime;

        public EffectsView(WorldView world, PresentationSettings settings = null)
        {
            _world = world;
            _settings = settings != null ? settings : ScriptableObject.CreateInstance<PresentationSettings>();
            _rings = new InstanceBatch(MeshFactory.Ring(.86f, 1, 32), FxMaterials.Get(FxBlend.Additive), Capacity);
            _spheres = new InstanceBatch(MeshFactory.Icosahedron(1), FxMaterials.Get(FxBlend.Additive), Capacity);
            _lines = new InstanceBatch(MeshFactory.Box(1, 1, 1), FxMaterials.Get(FxBlend.Additive), Capacity);
        }

        public double VisualTime => _visualTime;

        public void Consume(Kingdom sim)
        {
            foreach (var e in sim.Events)
            {
                var at = Coords.World(e.X, e.Z, .6f);
                switch (e.Type)
                {
                    case SimEventType.Shot:
                        Shot(e, at);
                        break;
                    case SimEventType.Death:
                        Combat.Death(at.x, at.z, e.Boss);
                        break;
                    case SimEventType.Ruin:
                        Combat.Impact(at.x, at.z, 2.4f);
                        Spawn(Kind.Burst, Coords.World(e.X, e.Z, .15f), default, 1.2f, _settings.RuinSeconds, 1.6f, 0x8a8270);
                        break;
                    case SimEventType.Meteor:
                        float r = (float)(GameConfig.Skills.Meteor.Radius * GameConfig.CellSize);
                        Spawn(Kind.Meteor, Coords.World(e.X, e.Z, .15f), default, r, _settings.MeteorSeconds, 0, 0xffb14a);
                        break;
                    case SimEventType.Repair:
                        Spawn(Kind.Repair, Coords.World(12, 12, .2f), default, .6f, _settings.RepairSeconds, 12, 0x9fe39a);
                        break;
                    case SimEventType.StoneImpact:
                        Combat.Impact(at.x, at.z, 1.1f);
                        break;
                    case SimEventType.Slam:
                        float slam = (float)((e.Radius>0?e.Radius:GameConfig.BossSlam.Radius) * GameConfig.CellSize);
                        Spawn(Kind.Burst, Coords.World(e.X, e.Z, .15f), default, slam, _settings.SlamSeconds, .35f, 0xe63d24);
                        Combat.Impact(at.x, at.z, slam);
                        break;
                }
            }
        }

        private void Shot(SimEvent e, Vector3 target)
        {
            var from = Coords.World(e.FromX, e.FromZ, 2.4f);
            float splash = (float)(e.Splash * GameConfig.CellSize);
            switch (e.Kind)
            {
                case BuildingType.Cannon:
                    var muzzle = _world.FireCannon(e.BuildingId, target, _visualTime, from);
                    Combat.Cannon(muzzle, target, Mathf.Max(.9f, splash));
                    break;
                case BuildingType.Archer:
                    Combat.Arrow(from, target);
                    break;
                case BuildingType.Frost:
                    Spawn(Kind.Line, Coords.World(e.FromX, e.FromZ, 2.9f), target, .09f, _settings.FrostLineSeconds, 0, 0xbff5f3);
                    if (splash > 0) Spawn(Kind.Burst, Coords.World(e.X, e.Z, .15f), default, splash, _settings.FrostBurstSeconds, .25f, 0x9fe6e3);
                    break;
                default:
                    Spawn(Kind.Line, Coords.World(e.FromX, e.FromZ, 1.2f), target, .06f, _settings.SoldierLineSeconds, 0, 0xf1d38b);
                    break;
            }
        }

        private void Spawn(Kind kind, Vector3 from, Vector3 to, float size, float life, float grow, int color)
        {
            for (int i = 0; i < _items.Length; i++)
            {
                if (_items[i].Active) continue;
                _items[i] = new Fx { Active = true, Newborn = true, Kind = kind, From = from, To = to, Size = size, Life = life, Grow = grow, Color = Palette.ToColor(color) };
                return;
            }
        }

        /// <summary>매 프레임: 화면 연출만 진행한다. <paramref name="sim"/>은 읽기만 한다.</summary>
        public void Update(Kingdom sim, float dt)
        {
            _visualTime += dt;
            for (int i = 0; i < _items.Length; i++)
            {
                ref var fx = ref _items[i];
                if (!fx.Active) continue;
                fx.Age += fx.Newborn ? 0 : dt;
                fx.Newborn = false;
                if (fx.Age >= fx.Life)
                {
                    fx.Active = false;
                    continue;
                }
                float t = fx.Age / fx.Life;
                var c = fx.Color;
                switch (fx.Kind)
                {
                    case Kind.Burst:
                    case Kind.Repair:
                        c.a = (1 - t) * (1 - t);
                        _rings.Add(Matrix4x4.TRS(fx.From, Quaternion.identity, Vector3.one * (fx.Size * (1 + fx.Grow * t))), c);
                        break;
                    case Kind.Line:
                        var mid = (fx.From + fx.To) * .5f;
                        var d = fx.To - fx.From;
                        if (d.sqrMagnitude < 1e-6f) break;
                        c.a = 1 - t;
                        _lines.Add(Matrix4x4.TRS(mid, Quaternion.LookRotation(d.normalized), new Vector3(fx.Size, fx.Size, d.magnitude)), c);
                        break;
                    case Kind.Meteor:
                        // 앞 절반은 하늘에서 떨어지는 불덩이, 뒤 절반은 착탄 폭발.
                        if (t < .5f)
                        {
                            float fall = t / .5f;
                            var p = fx.From + new Vector3(-1.5f * (1 - fall), 6 * (1 - fall), 1.5f * (1 - fall));
                            c.a = 1;
                            _spheres.Add(Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * .55f), c);
                            var warn = Palette.ToColor(0xe63d24, .35f + .3f * fall);
                            _rings.Add(Matrix4x4.TRS(fx.From, Quaternion.identity, Vector3.one * fx.Size), warn);
                        }
                        else
                        {
                            float burst = (t - .5f) / .5f;
                            if (!fx.Fired)
                            {
                                fx.Fired = true;
                                Combat.Impact(fx.From.x, fx.From.z, fx.Size);
                            }
                            c.a = (1 - burst) * (1 - burst);
                            _spheres.Add(Matrix4x4.TRS(fx.From, Quaternion.identity, Vector3.one * (fx.Size * (.3f + .7f * burst))), c);
                            _rings.Add(Matrix4x4.TRS(fx.From, Quaternion.identity, Vector3.one * (fx.Size * (1 + .4f * burst))), c);
                        }
                        break;
                }
            }
            _rings.Draw();
            _spheres.Draw();
            _lines.Draw();
            Combat.Update(dt);
            Combat.BuildingSmoke(sim, _visualTime);
            Enemy.Render(sim);
        }

        public void Clear()
        {
            for (int i = 0; i < _items.Length; i++) _items[i].Active = false;
            Combat.Clear();
        }
    }
}
