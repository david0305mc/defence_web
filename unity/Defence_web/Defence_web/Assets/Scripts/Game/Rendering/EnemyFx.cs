using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 보스 내려찍기·투석 예고 원과 날아가는 돌. 시뮬레이션 상태를 읽기만 한다. 웹 enemy-effects.js.
    /// </summary>
    public sealed class EnemyFx
    {
        private readonly InstanceBatch _rings;
        private readonly InstanceBatch _fill;
        private readonly InstanceBatch _stones;
        private static readonly Color BossColor = Palette.ToColor(0xe63d24, .85f);
        private static readonly Color RangedColor = Palette.ToColor(0xc67718, .85f);

        public EnemyFx()
        {
            _rings = new InstanceBatch(MeshFactory.Ring(.9f, 1, 32), FxMaterials.Get(FxBlend.OverlayAlpha), GameConfig.Capacity);
            _fill = new InstanceBatch(MeshFactory.Disc(1, 32), FxMaterials.Get(FxBlend.OverlayAlpha), GameConfig.Capacity);
            _stones = new InstanceBatch(MeshFactory.Icosahedron(.23f), Palette.Solid(0x676058), GameConfig.EnemyProjectileCapacity, true);
        }

        public void Render(Kingdom sim)
        {
            if (sim.State != GameState.Battle) return;
            var u = sim.Units;
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                if (u.Active[i] == 0 || u.Role[i] != 0 || u.Cast[i] <= 0) continue;
                bool boss = u.Boss[i] != 0;
                double duration = boss ? GameConfig.BossSlam.Windup : GameConfig.RangedMonster.Windup;
                float r = (float)((boss ? GameConfig.BossSlam.Radius : .8) * GameConfig.CellSize);
                float progress = Mathf.Clamp01((float)(1 - u.Cast[i] / duration));
                var position = Coords.World(u.CastX[i], u.CastZ[i], .16f);
                var color = boss ? BossColor : RangedColor;
                _rings.Add(Matrix4x4.TRS(position, Quaternion.identity, Vector3.one * r), color);
                var fill = color;
                fill.a = .22f;
                _fill.Add(Matrix4x4.TRS(position, Quaternion.identity, Vector3.one * (r * (.15f + .85f * progress))), fill);
            }
            foreach (var p in sim.Stones)
            {
                if (!p.Active) continue;
                float progress = Mathf.Min(1, (float)(p.Age / GameConfig.RangedMonster.Flight));
                var position = Coords.World(p.FromX + (p.X - p.FromX) * progress, p.FromZ + (p.Z - p.FromZ) * progress, 1.3f + Mathf.Sin(progress * Mathf.PI) * 2.6f);
                _stones.Add(Matrix4x4.TRS(position, Quaternion.Euler(progress * 6 * Mathf.Rad2Deg, progress * 4 * Mathf.Rad2Deg, 0), Vector3.one), Color.white);
            }
            _fill.Draw();
            _rings.Draw();
            _stones.Draw();
        }
    }
}
