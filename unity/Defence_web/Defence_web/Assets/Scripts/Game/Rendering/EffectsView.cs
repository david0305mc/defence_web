using System.Collections.Generic;
using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 시뮬레이션 이벤트(사격·처치·폐허·메테오·투석·내려찍기)의 짧은 표시.
    /// 2단계 최소 연출이며, 웹 combat-effects.js 수준의 이펙트는 3단계에서 옮긴다.
    /// </summary>
    public sealed class EffectsView
    {
        private sealed class Effect
        {
            public GameObject Go;
            public Material Material;
            public float Life;
            public float Total;
            public float Grow;
            public float Alpha;
            public Vector3 From;
            public Vector3 To;
            public bool Projectile;
        }

        private const int MaxEffects = 160;
        private readonly Transform _root;
        private readonly List<Effect> _active = new List<Effect>();
        private readonly Stack<Effect> _pool = new Stack<Effect>();
        private readonly Mesh _sphere = MeshFactory.Icosahedron(.5f);

        public EffectsView(Transform root) { _root = root; }

        public void Consume(Kingdom sim)
        {
            foreach (var e in sim.Events)
            {
                switch (e.Type)
                {
                    case SimEventType.Shot:
                        int color = e.Kind == BuildingType.Cannon ? 0x3d3f3a : e.Kind == BuildingType.Frost ? 0xbff5f3 : 0xf1d38b;
                        Spawn(color, .22f, Coords.World(e.FromX, e.FromZ, 2.2f), Coords.World(e.X, e.Z, .6f), .18f, 0, .95f, true);
                        if (e.Splash > 0) Spawn(e.Kind == BuildingType.Frost ? 0x9fe6e3 : 0xf0a45b, (float)(e.Splash * GameConfig.CellSize), Coords.World(e.X, e.Z, .2f), Vector3.zero, .3f, .2f, .35f, false);
                        break;
                    case SimEventType.Death:
                        Spawn(e.Boss ? 0xc97a55 : 0xe9e1c4, e.Boss ? 1.4f : .7f, Coords.World(e.X, e.Z, .5f), Vector3.zero, .35f, 1.4f, .7f, false);
                        break;
                    case SimEventType.Ruin:
                        Spawn(0x6e6a5b, 2.2f, Coords.World(e.X, e.Z, .6f), Vector3.zero, .7f, 1.3f, .6f, false);
                        break;
                    case SimEventType.Meteor:
                        Spawn(0xffcb78, (float)(GameConfig.Skills.Meteor.Radius * GameConfig.CellSize * 2), Coords.World(e.X, e.Z, .3f), Vector3.zero, .6f, .4f, .7f, false);
                        break;
                    case SimEventType.Repair:
                        Spawn(0x9fe39a, 3, Coords.World(12, 12, .3f), Vector3.zero, .8f, 8, .5f, false);
                        break;
                    case SimEventType.StoneImpact:
                        Spawn(0x8a8270, .9f, Coords.World(e.X, e.Z, .4f), Vector3.zero, .35f, 1, .6f, false);
                        break;
                    case SimEventType.Slam:
                        Spawn(0xb2563f, (float)(GameConfig.BossSlam.Radius * GameConfig.CellSize * 2), Coords.World(e.X, e.Z, .2f), Vector3.zero, .5f, .3f, .55f, false);
                        break;
                }
            }
        }

        private void Spawn(int color, float size, Vector3 from, Vector3 to, float life, float grow, float alpha, bool projectile)
        {
            if (_active.Count >= MaxEffects) return;
            var fx = _pool.Count > 0 ? _pool.Pop() : null;
            if (fx == null)
            {
                fx = new Effect { Material = Palette.Transparent(color, alpha) };
                fx.Go = Parts.Mesh(_root, _sphere, fx.Material, 0, 0, 0, false);
                fx.Go.name = "Effect";
            }
            Palette.SetColor(fx.Material, Palette.ToColor(color, alpha));
            fx.Go.SetActive(true);
            fx.Go.transform.position = from;
            fx.Go.transform.localScale = Vector3.one * size;
            fx.Life = fx.Total = life;
            fx.Grow = grow;
            fx.Alpha = alpha;
            fx.From = from;
            fx.To = to;
            fx.Projectile = projectile;
            _active.Add(fx);
        }

        public void Update(float dt)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var fx = _active[i];
                fx.Life -= dt;
                float t = 1 - Mathf.Clamp01(fx.Life / fx.Total);
                if (fx.Projectile) fx.Go.transform.position = Vector3.Lerp(fx.From, fx.To, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * .8f;
                else fx.Go.transform.localScale = Vector3.one * (fx.Go.transform.localScale.x * (1 + fx.Grow * dt));
                var c = fx.Material.HasProperty("_BaseColor") ? fx.Material.GetColor("_BaseColor") : fx.Material.color;
                c.a = fx.Alpha * (fx.Projectile ? 1 : 1 - t);
                Palette.SetColor(fx.Material, c);
                if (fx.Life > 0) continue;
                fx.Go.SetActive(false);
                _active.RemoveAt(i);
                _pool.Push(fx);
            }
        }

        public void Clear()
        {
            foreach (var fx in _active)
            {
                fx.Go.SetActive(false);
                _pool.Push(fx);
            }
            _active.Clear();
        }
    }
}
