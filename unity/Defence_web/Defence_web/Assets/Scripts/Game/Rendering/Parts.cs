using UnityEngine;
using UnityEngine.Rendering;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 웹 game.js의 box/cyl/cone/mesh 도우미와 같은 역할. 좌표는 웹 로컬 좌표(Three.js)로 받아 변환한다.
    /// y는 도형의 가운데 높이다(웹과 같음).
    /// </summary>
    public static class Parts
    {
        public static GameObject Mesh(Transform parent, Mesh mesh, Material material, float x, float y, float z, bool shadow = true)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Coords.Local(x, y, z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        public static GameObject Box(Transform parent, float w, float h, float d, int color, float x = 0, float? y = null, float z = 0) =>
            Mesh(parent, MeshFactory.Box(w, h, d), Palette.Solid(color), x, y ?? h / 2, z);

        public static GameObject Cyl(Transform parent, float r1, float r2, float h, int color, float x = 0, float? y = null, float z = 0, int segments = 8) =>
            Mesh(parent, MeshFactory.Cylinder(r1, r2, h, segments), Palette.Solid(color), x, y ?? h / 2, z);

        public static GameObject Cone(Transform parent, float r, float h, int color, float x = 0, float? y = null, float z = 0, int segments = 4)
        {
            var go = Mesh(parent, MeshFactory.Cone(r, h, segments), Palette.Solid(color), x, y ?? h / 2, z);
            if (segments == 4) go.transform.localRotation = Quaternion.Euler(0, 45, 0);
            return go;
        }

        public static GameObject Roof(Transform parent, float x, float y, float z, float w = 1.5f, float h = .8f, int color = 0x60785c) =>
            Cone(parent, w * .74f, h, color, x, y, z, 4);

        public static void Battlements(Transform parent, float x, float y, float z, float size = 1)
        {
            foreach (var (dx, dz) in new[] { (-.4f, -.4f), (.4f, -.4f), (-.4f, .4f), (.4f, .4f) })
                Box(parent, .25f * size, .32f * size, .25f * size, 0xd9d2b3, x + dx * size, y, z + dz * size);
        }

        public static void Window(Transform parent, float x, float y, float z) => Box(parent, .16f, .33f, .035f, 0x4b5747, x, y, z);

        public static GameObject Flag(Transform parent, float x, float y, float z, int color = 0xd8ae52)
        {
            Cyl(parent, .025f, .025f, 1.65f, 0x72654a, x, y, z, 5);
            var banner = Box(parent, .65f, .38f, .025f, color, x + .3f, y + .45f, z);
            banner.name = "Banner";
            return banner;
        }

        /// <summary>웹 Object3D.rotation(라디안, 웹 축)을 Unity 회전으로. Z 반전 때문에 X·Y 회전 방향이 바뀐다.</summary>
        public static void Rotate(GameObject go, float rx, float ry, float rz) =>
            go.transform.localRotation = Quaternion.Euler(-rx * Mathf.Rad2Deg, -ry * Mathf.Rad2Deg, rz * Mathf.Rad2Deg);
    }
}
