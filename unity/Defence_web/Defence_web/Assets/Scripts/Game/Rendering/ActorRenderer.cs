using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 보병(최대 18명)과 영웅을 그린다. 수가 적어 일반 GameObject를 쓴다.
    /// 2단계 임시 모델이며, 영웅 고유 모델·연출은 3단계에서 옮긴다.
    /// </summary>
    public sealed class ActorRenderer
    {
        private readonly Transform _root;
        private readonly Transform[] _soldiers;
        private readonly Transform _hero;
        private readonly Transform _heroBody;
        private HeroId _heroModel = (HeroId)(-1);
        private readonly GameObject _zone;
        private readonly GameObject _heroRange;

        public ActorRenderer(Transform root)
        {
            _root = root;
            _soldiers = new Transform[GameConfig.Infantry.Capacity];
            for (int i = 0; i < _soldiers.Length; i++)
            {
                var s = new GameObject($"Soldier {i}").transform;
                s.SetParent(root, false);
                Parts.Cyl(s, .22f, .26f, .62f, 0x5f7f9a, 0, .36f, 0, 6);
                Parts.Mesh(s, MeshFactory.Icosahedron(.2f), Palette.Solid(0xe0c9a6), 0, .82f, 0);
                Parts.Cone(s, .24f, .22f, 0x8d9aa4, 0, 1.02f, 0, 6);
                Parts.Box(s, .3f, .38f, .06f, 0xc7b37b, .24f, .45f, .1f);
                Parts.Box(s, .04f, .7f, .04f, 0x9aa0a3, -.25f, .6f, .1f);
                s.gameObject.SetActive(false);
                _soldiers[i] = s;
            }
            _hero = new GameObject("Hero").transform;
            _hero.SetParent(root, false);
            _heroBody = new GameObject("Body").transform;
            _heroBody.SetParent(_hero, false);
            _zone = Parts.Mesh(root, MeshFactory.Disc(1, 32), Palette.Transparent(0xf08a4b, .35f), 0, .05f, 0, false);
            _zone.name = "HeroZone";
            _zone.SetActive(false);
            _heroRange = Parts.Mesh(root, MeshFactory.Ring(.985f, 1, 64), Palette.Transparent(0xa4e8d7, .5f), 0, .07f, 0, false);
            _heroRange.name = "HeroRange";
            _heroRange.SetActive(false);
        }

        private void BuildHero(HeroDef def)
        {
            foreach (Transform child in _heroBody) Object.Destroy(child.gameObject);
            int color = def.Color;
            Parts.Cyl(_heroBody, .3f, .38f, .9f, color, 0, .5f, 0, 8);
            Parts.Mesh(_heroBody, MeshFactory.Icosahedron(.27f), Palette.Solid(0xe5cfaa), 0, 1.15f, 0);
            Parts.Cone(_heroBody, .4f, .5f, 0x3e4a52, 0, 1.48f, 0, 8);
            if (def.Id == HeroId.Ranger)
            {
                var bow = Parts.Box(_heroBody, .08f, .9f, .08f, 0x8c6a3f, .35f, .8f, .2f);
                Parts.Rotate(bow, 0, 0, .3f);
            }
            else
            {
                var blade = Parts.Box(_heroBody, .07f, 1.1f, .07f, def.Id == HeroId.Duelist ? 0xd9e6ec : 0x7d8a94, .38f, .85f, .15f);
                Parts.Rotate(blade, .4f, 0, 0);
            }
            _heroModel = def.Id;
        }

        public void Render(Kingdom sim, bool showHeroRange, double heroRange)
        {
            var infantry = sim.Infantry;
            for (int i = 0; i < _soldiers.Length; i++)
            {
                var a = infantry.Soldiers[i];
                bool on = a.BarracksId != 0 && a.Hp > 0;
                var t = _soldiers[i];
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                if (!on) continue;
                t.position = Coords.World(a.X, a.Z);
                t.rotation = Quaternion.Euler(0, Coords.Yaw(a.Facing), 0);
                double age = sim.Time - a.LastAttack;
                float lunge = age >= 0 && age < .3 ? Mathf.Sin((float)(age / .3 * Mathf.PI)) * .15f : 0;
                t.localScale = Vector3.one * (1 + lunge);
            }

            var hero = sim.Hero;
            bool alive = hero.Enabled && hero.Hp > 0;
            if (_hero.gameObject.activeSelf != alive) _hero.gameObject.SetActive(alive);
            if (alive)
            {
                if (_heroModel != hero.Id) BuildHero(hero.Def);
                _hero.position = Coords.World(hero.X, hero.Z);
                _hero.rotation = Quaternion.Euler(0, Coords.Yaw(hero.Facing), 0);
                float giant = hero.Id == HeroId.Guardian && hero.RTime > 0 ? 1.35f : 1;
                _hero.localScale = Vector3.one * giant;
            }

            bool zone = hero.Zone.Remaining > 0;
            if (_zone.activeSelf != zone) _zone.SetActive(zone);
            if (zone)
            {
                float r = (float)(GameConfig.Hero.E.Radius * GameConfig.CellSize);
                _zone.transform.position = Coords.World(hero.Zone.X, hero.Zone.Z, .05f);
                _zone.transform.localScale = new Vector3(r, 1, r);
            }

            bool range = showHeroRange && alive && heroRange > 0;
            if (_heroRange.activeSelf != range) _heroRange.SetActive(range);
            if (range)
            {
                float r = (float)(heroRange * GameConfig.CellSize);
                _heroRange.transform.position = Coords.World(hero.X, hero.Z, .07f);
                _heroRange.transform.localScale = new Vector3(r, 1, r);
            }
        }
    }
}
