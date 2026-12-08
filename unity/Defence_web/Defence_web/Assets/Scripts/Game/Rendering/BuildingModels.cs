using DefenceWeb.Simulation;
using UnityEngine;
using static DefenceWeb.Game.Rendering.Parts;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>건물 모델. 웹 game.js buildingModel()의 도형·치수·색을 옮겼다.</summary>
    public static class BuildingModels
    {
        private static readonly int[] UpgradeColors = { 0x8b7350, 0xd7e3ed, 0xf1c75c };

        public static int UpgradeColor(int level) => UpgradeColors[level >= 4 ? 2 : level >= 2 ? 1 : 0];

        public static GameObject Create(Kingdom sim, Building b)
        {
            var d = b.Def;
            float s = d.Size * Coords.Cell;
            var go = new GameObject($"{b.Type} #{b.Id}");
            var g = go.transform;
            g.position = Coords.World(Kingdom.CenterX(b), Kingdom.CenterZ(b));
            g.rotation = Quaternion.Euler(0, Coords.BuildingYaw(b.Rotation), 0);
            if (b.Hp <= 0)
            {
                Ruin(g, b, s);
                return go;
            }
            Box(g, s * .88f, .16f, s * .88f, 0xa6aa85, 0, .08f, 0);
            switch (b.Type)
            {
                case BuildingType.Keep: Keep(g); break;
                case BuildingType.Archer: Archer(g); break;
                case BuildingType.Cannon: Cannon(g); break;
                case BuildingType.Frost: Frost(g); break;
                case BuildingType.Wall: Wall(g, sim, b); break;
                case BuildingType.Mine: Mine(g); break;
                case BuildingType.Lumber: Lumber(g); break;
                case BuildingType.Quarry: Quarry(g); break;
                case BuildingType.Barracks: Barracks(g); break;
            }
            if (TowerRules.IsFusionTower(b.Type) && b.Rank > 1)
            {
                int accent = TowerRules.BranchOf(b)?.Color ?? 0xe2b85a;
                Cyl(g, .77f, .77f, .12f, accent, 0, .28f, 0, 8);
                for (int i = 0; i < b.Rank; i++)
                    Mesh(g, MeshFactory.Octahedron(.14f), Palette.Solid(accent), (i - (b.Rank - 1) / 2f) * .33f, 3.3f, 0);
                if (b.Specialization != Specialization.None)
                {
                    var crest = Mesh(g, MeshFactory.Ring(.28f, .36f, 8), Palette.Solid(accent), 0, 3.3f, 0);
                    crest.transform.localRotation = Quaternion.Euler(90, 45, 0);
                }
            }
            if (b.Level > 1)
            {
                int accent = UpgradeColor(b.Level);
                float y = b.Type == BuildingType.Keep ? 3.1f : b.Type == BuildingType.Wall ? 1.1f : 1.55f;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    if (r.gameObject.name == "Banner") r.sharedMaterial = Palette.Solid(accent);
                Box(g, s * .87f, .13f, s * .87f, accent, 0, .83f, 0);
                Box(g, .9f, .35f, .08f, 0x364637, 0, y, s * .46f);
                for (int i = 0; i < b.Level; i++) Box(g, .09f, .22f, .09f, accent, (i - (b.Level - 1) / 2f) * .15f, y, s * .49f);
                if (TowerRules.IsFusionTower(b.Type) && b.Type != BuildingType.Archer) Flag(g, .52f, 2.65f, .2f, accent);
            }
            return go;
        }

        private static void Keep(Transform g)
        {
            Box(g, 3.1f, 1.5f, 2.8f, 0xd5cba7, 0, .85f, 0);
            Box(g, 2.2f, 1.4f, 2, 0xe1d5b4, 0, 2.1f, 0);
            Roof(g, 0, 3.15f, 0, 2.7f, 1.1f, 0x516f5c);
            Box(g, .72f, 1.1f, .1f, 0x5d5c47, 0, .69f, 1.44f);
            Box(g, .52f, .77f, .14f, 0x393f31, 0, .55f, 1.5f);
            foreach (var (x, z) in new[] { (-1.55f, -1.35f), (1.55f, -1.35f), (-1.55f, 1.35f), (1.55f, 1.35f) })
            {
                Cyl(g, .58f, .65f, 2.2f, 0xded2ad, x, 1.2f, z, 8);
                Cyl(g, .65f, .6f, .2f, 0xc7c4a4, x, 2.3f, z, 8);
                Cone(g, .86f, 1.25f, 0x486f58, x, 2.99f, z, 8);
            }
            Window(g, -.7f, 2.2f, 1.02f);
            Window(g, .7f, 2.2f, 1.02f);
            Flag(g, .8f, 4, 0, 0xc4a04a);
            Box(g, .32f, .8f, .07f, 0x476d54, -.8f, 1.2f, 1.46f);
            Box(g, .32f, .8f, .07f, 0x476d54, .8f, 1.2f, 1.46f);
            Box(g, 1, .12f, .4f, 0xc6c4a0, 0, .08f, 1.72f);
            foreach (float x in new[] { -1.15f, 1.15f }) Box(g, .5f, .25f, .5f, 0x788b4c, x, .2f, 1.9f);
        }

        private static void Archer(Transform g)
        {
            Box(g, .94f, 1.5f, .94f, 0xd0c6a5, 0, .83f, 0);
            Box(g, 1.22f, .18f, 1.22f, 0xa59670, 0, 1.62f, 0);
            Battlements(g, 0, 1.88f, 0, 1.15f);
            Box(g, .7f, .75f, .7f, 0xb18c58, 0, 1.99f, 0);
            Roof(g, 0, 2.7f, 0, 1.1f, .65f, 0x6e7d50);
            Window(g, 0, 1.2f, .48f);
            Flag(g, .5f, 3.2f, .2f);
        }

        private static void Cannon(Transform g)
        {
            Cyl(g, .64f, .68f, .7f, 0xaaa68a, 0, .5f, 0, 8);
            Battlements(g, 0, 1, 0, 1.25f);
            var turret = new GameObject("Turret").transform;
            turret.SetParent(g, false);
            Box(turret, .6f, .35f, .8f, 0x70674e, 0, 1.05f, 0);
            var barrel = Cyl(turret, .19f, .25f, 1.15f, 0x45544c, 0, 1.25f, -.25f, 8);
            barrel.name = "Barrel";
            Rotate(barrel, -Mathf.PI / 2 + .25f, 0, 0);
            var wheelA = Cyl(g, .31f, .31f, .15f, 0x665d44, -.4f, .95f, 0);
            Rotate(wheelA, 0, 0, Mathf.PI / 2);
            var wheelB = Cyl(g, .31f, .31f, .15f, 0x665d44, .4f, .95f, 0);
            Rotate(wheelB, 0, 0, Mathf.PI / 2);
        }

        private static void Frost(Transform g)
        {
            Cyl(g, .55f, .67f, .55f, 0xb3c4b3, 0, .35f, 0, 6);
            Cyl(g, .34f, .45f, 1.1f, 0x809f9c, 0, 1.12f, 0, 6);
            Cyl(g, .55f, .36f, .16f, 0xbad6c7, 0, 1.7f, 0, 6);
            var crystal = Mesh(g, MeshFactory.Octahedron(.58f), Palette.Emissive(0xa2eeea, 0x4da8a6, .5f), 0, 2.17f, 0);
            crystal.transform.localScale = new Vector3(1, 1.45f, 1);
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.094f;
                var spike = Cone(g, .16f, .5f, 0x8fd2ce, Mathf.Cos(a) * .45f, 1.8f, Mathf.Sin(a) * .45f, 4);
                Rotate(spike, 0, 0, .4f);
            }
        }

        private static void Wall(Transform g, Kingdom sim, Building b)
        {
            Box(g, 1.26f, 1.05f, 1.26f, 0xbcb89b, 0, .6f, 0);
            Box(g, 1.39f, .17f, 1.39f, 0xd0c6a5, 0, 1.19f, 0);
            Battlements(g, 0, 1.47f, 0, 1.28f);
            // 이웃한 성벽과 이어지는 연결부(웹과 같이 건물 로컬 좌표 기준).
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = b.X + dx, nz = b.Z + dz;
                if (nx < 0 || nz < 0 || nx >= GameConfig.Size || nz >= GameConfig.Size) continue;
                var other = sim.Lookup(sim.Occupancy[nz * GameConfig.Size + nx]);
                if (other?.Type == BuildingType.Wall && other.Hp > 0)
                    Box(g, dx != 0 ? .45f : 1, .85f, dz != 0 ? .45f : 1, 0xbcb89b, dx * .65f, .65f, dz * .65f);
            }
        }

        private static void Mine(Transform g)
        {
            for (int i = 0; i < 5; i++)
            {
                var rock = Mesh(g, MeshFactory.Icosahedron(.75f), Palette.Solid(0x8e998b), (i % 3 - 1) * .6f, .6f, (i / 3) * .6f - .4f);
                rock.transform.localScale = new Vector3(1, 1.3f, 1);
            }
            Box(g, .85f, .8f, .18f, 0x4b5845, 0, .55f, 1.05f);
            Box(g, .12f, 1.15f, .25f, 0xa07e4b, -.55f, .62f, .96f);
            Box(g, .12f, 1.15f, .25f, 0xa07e4b, .55f, .62f, .96f);
            Box(g, 1.3f, .14f, .25f, 0xac8952, 0, 1.2f, .96f);
            for (int i = 0; i < 6; i++) Box(g, .23f, .2f, .25f, 0xd5b255, .75f + (i % 2) * .2f, .25f + (i / 2) * .15f, .7f);
            Box(g, .1f, .08f, 1, 0x7d7760, -.25f, .14f, 1.25f);
            Box(g, .1f, .08f, 1, 0x7d7760, .25f, .14f, 1.25f);
        }

        private static void Lumber(Transform g)
        {
            Box(g, 1.55f, .8f, 1.3f, 0xad8a59, -.2f, .57f, -.3f);
            Roof(g, -.2f, 1.42f, -.3f, 1.95f, .7f, 0x746b47);
            for (int i = 0; i < 5; i++)
            {
                var log = Cyl(g, .19f, .19f, 1.3f, 0xb69661, .75f, .3f + (i > 2 ? .32f : 0), (i % 3) * .35f - .2f, 7);
                Rotate(log, Mathf.PI / 2, 0, 0);
            }
            Box(g, .5f, .65f, .4f, 0x6b6146, -.2f, .5f, .6f);
            Box(g, .06f, .6f, .1f, 0x665b42, -.15f, .9f, .75f);
            var axe = Box(g, .4f, .23f, .08f, 0xa2ada0, 0, .99f, .75f);
            Rotate(axe, 0, 0, -.3f);
        }

        private static void Quarry(Transform g)
        {
            for (int i = 0; i < 6; i++)
            {
                var rock = Box(g, .62f, .45f + (i % 3) * .2f, .58f, i % 2 == 1 ? 0xabb4a5 : 0x929f94, (i % 3 - 1) * .65f, .35f, (i / 3) * .7f - .3f);
                Rotate(rock, 0, (i % 3) * .2f, 0);
            }
            foreach (float x in new[] { -.7f, .7f }) Box(g, .12f, 1.8f, .12f, 0x9d8054, x, .95f, .9f);
            Box(g, 1.7f, .15f, .2f, 0x9d8054, 0, 1.82f, .9f);
            Cyl(g, .025f, .025f, 1, 0x5b6558, 0, 1.2f, .9f, 4);
            Box(g, .4f, .3f, .35f, 0x7c8374, 0, .65f, .9f);
        }

        private static void Barracks(Transform g)
        {
            Box(g, 1.75f, 1.1f, 1.5f, 0xcbbd98, 0, .7f, 0);
            Roof(g, 0, 1.85f, 0, 2.15f, .85f, 0x9a6549);
            Box(g, .5f, .8f, .05f, 0x5c6048, 0, .6f, .78f);
            Box(g, .12f, 1.4f, .12f, 0x8c7b4e, 1, .8f, .5f);
            Flag(g, 1, 2.2f, .5f, 0x4c7658);
            foreach (float x in new[] { -.62f, .62f })
            {
                Window(g, x, .9f, .77f);
                Box(g, .2f, .6f, .08f, 0x47694f, x, 1.12f, .8f);
            }
        }

        /// <summary>폐허: 성장은 유지되고 복구를 기다리는 잔해. 웹 ruin-view.js(복구 표식은 화면 위 표시로 그린다).</summary>
        private static void Ruin(Transform g, Building b, float size)
        {
            void Piece(float w, float h, float d, float x, float y, float z, int tint = 0x847a68, float rx = 0, float ry = 0, float rz = 0)
            {
                var piece = Box(g, w, h, d, tint, x, y, z);
                Rotate(piece, rx, ry, rz);
            }
            Piece(size * .86f, .18f, size * .86f, 0, .12f, 0);
            Piece(.2f, .55f, size * .65f, -size * .3f, .36f, 0);
            Piece(size * .45f, .4f, .2f, 0, .3f, -size * .3f);
            for (int i = 0; i < 5; i++)
            {
                int seed = (b.Id * 17 + i * 29) % 97;
                float x = ((seed % 7) / 6f - .5f) * size * .6f, z = ((seed % 11) / 10f - .5f) * size * .6f;
                Piece(.3f, .22f + (i % 3) * .07f, .35f, x, .28f, z, i % 2 == 1 ? 0xc19b60 : 0x847a68, i * .18f, i * 1.3f, i * .12f);
            }
        }
    }
}
