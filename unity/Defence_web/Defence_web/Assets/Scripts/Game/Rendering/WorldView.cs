using System.Collections.Generic;
using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 지형·건물·집결 깃발·설치 미리보기를 그린다. 시뮬레이션은 읽기만 한다.
    /// 건물은 웹처럼 모양이 바뀐 것만 다시 만든다.
    /// </summary>
    public sealed class WorldView
    {
        /// <summary>바닥 높이. 바닥 표시는 이보다 조금 위에 그린다(웹의 화면 선택 평면과 같은 y=0).</summary>
        public const float GroundY = 0f;

        private readonly Transform _root;
        private readonly Transform _buildingRoot;
        private readonly Dictionary<int, (GameObject view, string signature)> _buildings = new Dictionary<int, (GameObject, string)>();

        /// <summary>대포 포탑 조준·반동 연출용 부품.</summary>
        private sealed class CannonParts
        {
            public Transform Turret;
            public Transform Barrel;
            public Vector3 BarrelRest;
            public double FiredAt = double.NegativeInfinity;
        }

        private readonly Dictionary<int, CannonParts> _cannons = new Dictionary<int, CannonParts>();
        private readonly List<Transform> _banners = new List<Transform>();
        private readonly GameObject _territory;
        private readonly GameObject _entrance;
        private readonly GameObject _rallyFlag;
        private readonly GameObject _ghost;
        private readonly Material _ghostMaterial;
        private readonly GameObject _rangeRing;
        private readonly List<GameObject> _fusionRings = new List<GameObject>();
        private readonly Material _fusionRingMaterial;
        private int _territorySize = -1;
        private int _renderedVersion = -1;
        private int _renderedOccupancy = -1;

        public WorldView(Transform root)
        {
            _root = root;
            _buildingRoot = new GameObject("Buildings").transform;
            _buildingRoot.SetParent(root, false);
            CreateTerrain();
            _territory = new GameObject("Territory");
            _territory.transform.SetParent(root, false);
            _entrance = CreateEntranceZone();
            _rallyFlag = new GameObject("RallyFlag");
            _rallyFlag.transform.SetParent(root, false);
            Parts.Cyl(_rallyFlag.transform, .025f, .025f, 1.45f, 0x8d794a, 0, .72f, 0, 5);
            Parts.Box(_rallyFlag.transform, .5f, .3f, .03f, 0xe4bb5c, .23f, 1.2f, 0);

            _ghostMaterial = Palette.Transparent(0xceeda3, .35f);
            _ghost = Parts.Mesh(root, MeshFactory.Box(1, 1, 1), _ghostMaterial, 0, GroundY + .65f, 0, false);
            _ghost.name = "PlacementGhost";
            _ghost.SetActive(false);

            _rangeRing = Parts.Mesh(root, MeshFactory.Ring(.98f, 1f, 96), Palette.Transparent(0xe9efc1, .5f), 0, .13f, 0, false);
            _rangeRing.name = "RangeRing";
            _rangeRing.SetActive(false);
            _fusionRingMaterial = Palette.Transparent(0xffd064, .9f);
        }

        private void CreateTerrain()
        {
            var terrain = new GameObject("Terrain").transform;
            terrain.SetParent(_root, false);
            // 섬 받침(옆면)과 잔디 윗면. 웹의 다각형 압출 섬을 낮은 다각기둥으로 대신한다.
            Parts.Mesh(terrain, MeshFactory.Cylinder(24, 25, 4, 19), Palette.Solid(0x8d9170), 0, -2.01f, 0);
            Parts.Mesh(terrain, MeshFactory.Disc(24, 19), Palette.Solid(0x91ac6b), 0, GroundY + .001f, 0, false);
            float Random(int seed)
            {
                float a = Mathf.Sin(seed * 127.1f + 311.7f) * 43758.5453f;
                return a - Mathf.Floor(a);
            }
            // 나무: 웹과 같은 결정적 배치. 왕국 영역(±14) 밖에만 둔다.
            for (int i = 0; i < 110; i++)
            {
                float x = (Random(i + 1) - .5f) * 38, z = (Random(i + 201) - .5f) * 38;
                if (Mathf.Abs(x) < 14.2f && Mathf.Abs(z) < 14.2f) continue;
                Tree(terrain, x, z, .7f + Random(i + 500) * .7f, i);
            }
            for (int i = 0; i < 32; i++)
            {
                float x = (Random(i + 800) - .5f) * 38, z = (Random(i + 900) - .5f) * 38;
                if (Mathf.Abs(x) < 14 && Mathf.Abs(z) < 14) continue;
                Parts.Mesh(terrain, MeshFactory.Icosahedron(.3f + Random(i + 1000) * .4f), Palette.Solid(0xa3ac8b), x, .18f, z);
            }
        }

        private static void Tree(Transform parent, float x, float z, float scale, int type)
        {
            var g = new GameObject("Tree").transform;
            g.SetParent(parent, false);
            g.localPosition = Coords.Local(x, 0, z);
            g.localScale = Vector3.one * scale;
            Parts.Cyl(g, .12f, .18f, 1.2f, 0x72624a, 0, .6f, 0, 5);
            if (type % 3 == 0)
            {
                Parts.Cone(g, .93f, 1.7f, 0x486f4a, 0, 1.7f, 0, 7);
                Parts.Cone(g, .7f, 1.35f, 0x628353, 0, 2.5f, 0, 7);
            }
            else
            {
                Parts.Mesh(g, MeshFactory.Icosahedron(1.1f), Palette.Solid(type % 2 == 1 ? 0x6c8b4f : 0x7e9b58), 0, 1.9f, 0);
                Parts.Mesh(g, MeshFactory.Icosahedron(.75f), Palette.Solid(0x88a45a), .45f, 2.35f, .12f);
            }
        }

        private GameObject CreateEntranceZone()
        {
            var zone = new GameObject("EntranceZone");
            zone.transform.SetParent(_root, false);
            var material = Palette.Transparent(0xc54e3e, .25f);
            int border = GameConfig.EntranceBorder, size = GameConfig.Size, inner = size - border * 2;
            var strips = new[]
            {
                ((size - 1) / 2f, (border - 1) / 2f, size, border),
                ((size - 1) / 2f, size - (border + 1) / 2f, size, border),
                ((border - 1) / 2f, (size - 1) / 2f, border, inner),
                (size - (border + 1) / 2f, (size - 1) / 2f, border, inner),
            };
            foreach (var (x, z, w, h) in strips)
            {
                var strip = Parts.Mesh(zone.transform, MeshFactory.Plane(w * Coords.Cell, h * Coords.Cell), material, 0, .63f, 0, false);
                strip.transform.position = Coords.World(x, z, GroundY + .03f);
            }
            zone.SetActive(false);
            return zone;
        }

        private void UpdateTerritory(int territory)
        {
            if (_territorySize == territory) return;
            _territorySize = territory;
            foreach (Transform child in _territory.transform) Object.Destroy(child.gameObject);
            float r = (territory + .5f) * Coords.Cell;
            const float thickness = .07f;
            var material = Palette.Transparent(0xd8e6ab, .8f);
            foreach (var (x, z, w, d) in new[] { (0f, r, r * 2, thickness), (0f, -r, r * 2, thickness), (r, 0f, thickness, r * 2), (-r, 0f, thickness, r * 2) })
                Parts.Mesh(_territory.transform, MeshFactory.Plane(w, d), material, x, GroundY + .04f, z, false);
        }

        /// <summary>건물 모양이 달라진 것만 다시 만든다.</summary>
        public void SyncBuildings(Kingdom sim)
        {
            UpdateTerritory(sim.Territory);
            if (_renderedVersion == sim.Version && _renderedOccupancy == sim.OccupancyRevision) return;
            _renderedVersion = sim.Version;
            _renderedOccupancy = sim.OccupancyRevision;
            var alive = new HashSet<int>();
            foreach (var b in sim.Buildings)
            {
                alive.Add(b.Id);
                string signature = $"{b.Type}:{b.X}:{b.Z}:{b.Rotation}:{b.Level}:{b.Rank}:{b.Specialization}:{b.Hp <= 0}";
                if (b.Type == BuildingType.Wall) signature += ":" + sim.OccupancyRevision;
                if (_buildings.TryGetValue(b.Id, out var entry) && entry.signature == signature) continue;
                if (entry.view != null) Object.Destroy(entry.view);
                var view = BuildingModels.Create(sim, b);
                view.transform.SetParent(_buildingRoot, true);
                _buildings[b.Id] = (view, signature);
                _cannons.Remove(b.Id);
                var turret = view.transform.Find("Turret");
                var barrel = turret != null ? turret.Find("Barrel") : null;
                if (turret != null && barrel != null)
                    _cannons[b.Id] = new CannonParts { Turret = turret, Barrel = barrel, BarrelRest = barrel.localPosition };
            }
            var removed = new List<int>();
            foreach (var pair in _buildings)
                if (!alive.Contains(pair.Key)) removed.Add(pair.Key);
            foreach (int id in removed)
            {
                Object.Destroy(_buildings[id].view);
                _buildings.Remove(id);
                _cannons.Remove(id);
            }
            _banners.Clear();
            foreach (var pair in _buildings)
                foreach (var r in pair.Value.view.GetComponentsInChildren<MeshRenderer>())
                    if (r.gameObject.name == "Banner") _banners.Add(r.transform);
        }

        /// <summary>대포가 쏠 때: 포탑을 목표로 돌리고 반동을 시작한 뒤 포구 위치를 돌려준다.</summary>
        public Vector3 FireCannon(int buildingId, Vector3 target, double visualTime, Vector3 fallback)
        {
            if (!_cannons.TryGetValue(buildingId, out var c) || c.Turret == null) return fallback;
            var origin = c.Turret.position;
            float yaw = Mathf.Atan2(target.x - origin.x, target.z - origin.z) * Mathf.Rad2Deg;
            c.Turret.rotation = Quaternion.Euler(0, yaw, 0);
            c.FiredAt = visualTime;
            c.Barrel.localPosition = c.BarrelRest;
            return c.Turret.TransformPoint(new Vector3(0, 1.4f, .85f));
        }

        /// <summary>매 프레임 연출: 피격 흔들림, 포신 반동, 깃발 흔들림. 시뮬레이션 상태를 바꾸지 않는다.</summary>
        public void Animate(Kingdom sim, double visualTime, float realTime)
        {
            foreach (var b in sim.Buildings)
            {
                if (!_buildings.TryGetValue(b.Id, out var entry) || entry.view == null) continue;
                double age = sim.Time - (b.LastHit ?? -1e6);
                float shake = b.Hp > 0 && age >= 0 && age < .3 ? Mathf.Sin((float)age * 65) * (1 - (float)age / .3f) * .075f : 0;
                var center = Coords.World(Kingdom.CenterX(b), Kingdom.CenterZ(b));
                entry.view.transform.position = new Vector3(center.x + shake, 0, center.z + shake * .5f);
            }
            foreach (var c in _cannons.Values)
            {
                if (c.Barrel == null) continue;
                float recoil = (float)Presentation.CombatTiming.RecoilDistance(visualTime - c.FiredAt);
                c.Barrel.localPosition = c.BarrelRest - new Vector3(0, 0, recoil);
            }
            foreach (var banner in _banners)
                if (banner != null) banner.localRotation = Quaternion.Euler(0, -Mathf.Sin(realTime * 1.8f + banner.position.x) * .12f * Mathf.Rad2Deg, 0);
        }

        public IEnumerable<Building> Ruins(Kingdom sim)
        {
            foreach (var b in sim.Buildings)
                if (b.Hp <= 0) yield return b;
        }

        public void Clear()
        {
            foreach (var pair in _buildings) Object.Destroy(pair.Value.view);
            _buildings.Clear();
            _cannons.Clear();
            _banners.Clear();
            _renderedVersion = -1;
            _territorySize = -1;
        }

        public void UpdateRally(Kingdom sim)
        {
            bool any = sim.Buildings.Exists(b => b.Type == BuildingType.Barracks);
            _rallyFlag.SetActive(any);
            _rallyFlag.transform.position = Coords.World(sim.Rally.X, sim.Rally.Z, GroundY);
        }

        public void ShowEntrance(bool visible) => _entrance.SetActive(visible);

        /// <summary>설치 미리보기 상자. 크기는 칸 수.</summary>
        public void ShowGhost(double x, double z, int size, bool valid)
        {
            _ghost.SetActive(true);
            float s = size * Coords.Cell * .92f;
            _ghost.transform.localScale = new Vector3(s, 1.3f, s);
            _ghost.transform.position = Coords.World(x + (size - 1) / 2d, z + (size - 1) / 2d, GroundY + .65f);
            Palette.SetColor(_ghostMaterial, Palette.ToColor(valid ? 0xceeda3 : 0xd86a55, .4f));
        }

        public void HideGhost() => _ghost.SetActive(false);

        public void ShowRange(double x, double z, double range)
        {
            _rangeRing.SetActive(range > 0);
            _rangeRing.transform.position = Coords.World(x, z, GroundY + .05f);
            float r = (float)(range * GameConfig.CellSize);
            _rangeRing.transform.localScale = new Vector3(r, 1, r);
        }

        public void HideRange() => _rangeRing.SetActive(false);

        public void ShowFusionCandidates(List<Building> candidates)
        {
            while (_fusionRings.Count < candidates.Count)
            {
                var ring = Parts.Mesh(_root, MeshFactory.Ring(.75f, .93f, 24), _fusionRingMaterial, 0, .2f, 0, false);
                ring.name = "FusionCandidate";
                _fusionRings.Add(ring);
            }
            for (int i = 0; i < _fusionRings.Count; i++)
            {
                bool on = i < candidates.Count;
                _fusionRings[i].SetActive(on);
                if (on) _fusionRings[i].transform.position = Coords.World(Kingdom.CenterX(candidates[i]), Kingdom.CenterZ(candidates[i]), GroundY + .06f);
            }
        }

        public void HideFusionCandidates()
        {
            foreach (var ring in _fusionRings) ring.SetActive(false);
        }

        /// <summary>화면 좌표 근처의 건물. 바닥 칸으로 찾는다(폐허 포함).</summary>
        public static Building BuildingAt(Kingdom sim, int x, int z)
        {
            if (x < 0 || z < 0 || x >= GameConfig.Size || z >= GameConfig.Size) return null;
            int id = sim.Occupancy[z * GameConfig.Size + x];
            if (id != 0) return sim.ById(id);
            foreach (var b in sim.Buildings)
                if (b.Hp <= 0 && x >= b.X && x < b.X + b.Size && z >= b.Z && z < b.Z + b.Size) return b;
            return null;
        }
    }
}
