using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game
{
    /// <summary>
    /// 시뮬레이션 격자 좌표 ↔ Unity 월드 좌표.
    /// 웹(Three.js, 오른손 좌표계)과 같은 화면이 되도록 Z축을 뒤집는다.
    /// 시뮬레이션 칸 (x, z)의 중심은 월드 ((x-12)*셀, 0, -(z-12)*셀).
    /// </summary>
    public static class Coords
    {
        public const float Cell = (float)GameConfig.CellSize;

        public static float WorldX(double x) => (float)((x - 12) * GameConfig.CellSize);

        public static float WorldZ(double z) => (float)(-(z - 12) * GameConfig.CellSize);

        public static Vector3 World(double x, double z, float y = 0) => new Vector3(WorldX(x), y, WorldZ(z));

        public static double SimX(Vector3 world) => world.x / GameConfig.CellSize + 12;

        public static double SimZ(Vector3 world) => -world.z / GameConfig.CellSize + 12;

        /// <summary>
        /// 시뮬레이션 방향(atan2(dx, dz), 라디안) → Unity Y 회전(도).
        /// 모델은 Local()로 웹 좌표를 옮겨 만들므로, Z 반전 때문에 회전 방향만 반대가 된다.
        /// </summary>
        public static float Yaw(double facing) => (float)(-facing * Mathf.Rad2Deg);

        /// <summary>웹 모델의 로컬 좌표(Three.js) → Unity 로컬 좌표.</summary>
        public static Vector3 Local(float x, float y, float z) => new Vector3(x, y, -z);

        /// <summary>건물 회전(90도 단위) → Unity Y 회전(도).</summary>
        public static float BuildingYaw(int rotation) => -rotation * 90f;

        /// <summary>화면 좌표가 가리키는 바닥(y=0)의 시뮬레이션 좌표.</summary>
        public static bool GroundPoint(Camera camera, Vector2 screen, out double x, out double z)
        {
            var ray = camera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0, Rendering.WorldView.GroundY, 0));
            if (!plane.Raycast(ray, out float distance))
            {
                x = z = double.NaN;
                return false;
            }
            var p = ray.GetPoint(distance);
            x = SimX(p);
            z = SimZ(p);
            return true;
        }
    }
}
