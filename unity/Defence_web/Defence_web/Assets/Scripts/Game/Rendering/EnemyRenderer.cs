using DefenceWeb.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>
    /// 적 전체를 GPU 인스턴싱으로 그린다(적마다 GameObject를 만들지 않음).
    /// 웹 renderUnits()의 몸통·머리·투구·무기·공성 망치 구성을 따르고, 몸통 색은 상태별 묶음으로 나눠 그린다.
    /// </summary>
    public sealed class EnemyRenderer
    {
        private const int Batch = 1023;
        private readonly EnemyRoleView _roles = new EnemyRoleView();

        private enum BodyColor { Normal, Hit, Boss, Slow, Siege, Ranged, Retaliate, Boss10, Boss15, Boss20, Count }

        private static readonly int[] BodyHex = { 0x6f7d42, 0xffe6ae, GameConfig.BossPatterns[1].Color, 0x81c7c5, 0x994c32, 0x466796, 0xc07a39, GameConfig.BossPatterns[2].Color, GameConfig.BossPatterns[3].Color, GameConfig.BossPatterns[4].Color };
        private static readonly int[] TierArmor = { 0x9ca8a0, 0xb77a40, 0x394b60, 0x842f43 };

        private readonly Mesh _body = MeshFactory.Cone(.29f, .65f, 5);
        private readonly Mesh _head = MeshFactory.Icosahedron(.25f);
        private readonly Mesh _hat = MeshFactory.Cone(.26f, .3f, 5);
        private readonly Mesh _weapon = MeshFactory.Box(.055f, .76f, .055f);
        private readonly Mesh _hammer = MeshFactory.Box(.5f, .28f, .3f);
        private readonly Mesh _armor = MeshFactory.Box(.62f,.19f,.32f);
        private readonly Mesh _horn = MeshFactory.Cone(.095f,.42f,4);
        private readonly Matrix4x4[] _armorMatrices=new Matrix4x4[GameConfig.Capacity], _hornMatrices=new Matrix4x4[GameConfig.Capacity*2];
        private readonly RenderParams[] _armorParams=new RenderParams[4],_hornParams=new RenderParams[4];

        private readonly Matrix4x4[][] _bodies = new Matrix4x4[(int)BodyColor.Count][];
        private readonly int[] _bodyCounts = new int[(int)BodyColor.Count];
        private readonly Matrix4x4[] _heads = new Matrix4x4[GameConfig.Capacity];
        private readonly Matrix4x4[] _hats = new Matrix4x4[GameConfig.Capacity];
        private readonly Matrix4x4[] _weapons = new Matrix4x4[GameConfig.Capacity];
        private readonly Matrix4x4[] _hammers = new Matrix4x4[GameConfig.Capacity];
        private readonly RenderParams[] _bodyParams = new RenderParams[(int)BodyColor.Count];
        private RenderParams _headParams;
        private RenderParams _weaponParams;
        private RenderParams _hammerParams;
        private readonly RenderParams[] _hatParams = new RenderParams[TierArmor.Length];

        public int LastCount { get; private set; }

        public EnemyRenderer()
        {
            var bounds = new Bounds(Vector3.zero, new Vector3(120, 40, 120));
            RenderParams Params(int hex, bool shadow) => new RenderParams(Palette.Solid(hex))
            {
                worldBounds = bounds,
                shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
            };
            for (int c = 0; c < (int)BodyColor.Count; c++)
            {
                _bodies[c] = new Matrix4x4[GameConfig.Capacity];
                _bodyParams[c] = Params(BodyHex[c], true);
            }
            _headParams = Params(0x9ca558, false);
            _weaponParams = Params(0x74664f, false);
            _hammerParams = Params(0x48565c, false);
            for (int t = 0; t < TierArmor.Length; t++) _hatParams[t] = Params(TierArmor[t], false);
            int[] trims={0xc8d0c7,0xe2b16d,0xb8c9d8,0xf1c75c};
            for(int t=0;t<4;t++){_armorParams[t]=Params(TierArmor[t],false);_hornParams[t]=Params(trims[t],false);}
        }

        /// <summary>웹 growth-style.js enemyTier: 5웨이브마다 장비 등급이 오른다.</summary>
        public static int EnemyTier(int wave) => Mathf.Clamp((wave - 1) / 5, 0, 3);

        public void Render(Kingdom sim)
        {
            var u = sim.Units;
            for (int c = 0; c < _bodyCounts.Length; c++) _bodyCounts[c] = 0;
            int count = 0, hammers = 0;
            int tier=EnemyTier(sim.Wave),armor=0,horns=0;
            double time = sim.Time;
            for (int i = 0; i < GameConfig.Capacity; i++)
            {
                if (u.Active[i] == 0 || u.Role[i] != 0) continue;
                bool boss = u.Boss[i] != 0, siege = u.Siege[i] != 0, ranged = u.Ranged[i] != 0, attacking = u.Attacking[i] != 0;
                float scale = boss ? 2.25f : siege ? 1.55f : 1;
                double phase = u.Phase[i] + time * 9;
                float bob = attacking ? 0 : Mathf.Sin((float)phase) * .035f;
                double age = time - u.LastAttack[i];
                float strike = u.Cast[i] > 0 ? -.55f : attacking && age >= 0 && age < .38 ? Mathf.Sin((float)(Mathf.PI * (1 - age / .38))) : 0;
                float facing = (float)u.Facing[i];
                float sin = Mathf.Sin(facing), cos = Mathf.Cos(facing);
                float px = Coords.WorldX(u.X[i]) + sin * strike * .13f;
                float pz = Coords.WorldZ(u.Z[i]) - cos * strike * .13f;
                bool hit = u.LastHit[i] >= 0 && Presentation.CombatTiming.HitStrength(time, u.LastHit[i]) > 1 / 3.0;
                var yaw = Quaternion.Euler(-(strike * .25f) * Mathf.Rad2Deg, Coords.Yaw(facing), (attacking ? 0 : Mathf.Sin((float)phase) * .04f) * Mathf.Rad2Deg);

                var color = hit ? BodyColor.Hit : boss ? (u.BossKind[i]==2?BodyColor.Boss10:u.BossKind[i]==3?BodyColor.Boss15:u.BossKind[i]==4?BodyColor.Boss20:BodyColor.Boss) : u.Slow[i] > 0 ? BodyColor.Slow : siege ? BodyColor.Siege
                    : ranged ? BodyColor.Ranged : u.RetaliateTarget[i] != 0 ? BodyColor.Retaliate : BodyColor.Normal;
                var bodyScale = new Vector3(scale * (siege ? 1.25f : 1), scale, scale);
                _bodies[(int)color][_bodyCounts[(int)color]++] = Matrix4x4.TRS(new Vector3(px, (.45f + bob) * scale, pz), yaw, bodyScale);

                var uniform = Vector3.one * scale;
                _heads[count] = Matrix4x4.TRS(new Vector3(px, (.91f + bob) * scale, pz), yaw, uniform);
                _hats[count] = Matrix4x4.TRS(new Vector3(px, (1.14f + bob) * scale, pz), yaw, uniform);
                var weaponPos = new Vector3(
                    px + (cos * .3f + sin * strike * .35f) * scale,
                    (.73f + bob - strike * .12f) * scale,
                    pz - (-sin * .3f + cos * strike * .35f) * scale);
                _weapons[count] = Matrix4x4.TRS(weaponPos, Quaternion.Euler(strike * 1.1f * Mathf.Rad2Deg, Coords.Yaw(facing), -.2f * Mathf.Rad2Deg), uniform);
                if (siege || ranged)
                {
                    var hammerScale = ranged ? new Vector3(.55f * scale, .7f * scale, 1.8f * scale) : uniform;
                    var hammerPos = weaponPos + Vector3.up * (.36f * scale);
                    _hammers[hammers++] = Matrix4x4.TRS(hammerPos, yaw, hammerScale);
                }
                count++;
                if(tier>0){_armorMatrices[armor++]=Matrix4x4.TRS(new Vector3(px,(.77f+bob)*scale,pz),Quaternion.Euler(0,Coords.Yaw(facing),0),uniform);int n=tier==3?2:tier==2?1:0;for(int j=0;j<n;j++){float side=n==1?0:j==1?1:-1;_hornMatrices[horns++]=Matrix4x4.TRS(new Vector3(px+cos*side*.22f*scale,(1.38f+bob)*scale,pz+sin*side*.22f*scale),Quaternion.Euler(0,Coords.Yaw(facing),-side*.35f*Mathf.Rad2Deg),uniform);}}
            }
            LastCount = count + _roles.Render(sim);
            for (int c = 0; c < _bodyCounts.Length; c++) Draw(_bodyParams[c], _body, _bodies[c], _bodyCounts[c]);
            Draw(_headParams, _head, _heads, count);
            Draw(_hatParams[EnemyTier(sim.Wave)], _hat, _hats, count);
            Draw(_weaponParams, _weapon, _weapons, count);
            Draw(_hammerParams, _hammer, _hammers, hammers);
            Draw(_armorParams[tier],_armor,_armorMatrices,armor);Draw(_hornParams[tier],_horn,_hornMatrices,horns);
        }

        private static void Draw(RenderParams rp, Mesh mesh, Matrix4x4[] matrices, int count)
        {
            for (int start = 0; start < count; start += Batch)
                Graphics.RenderMeshInstanced(rp, mesh, 0, matrices, Mathf.Min(Batch, count - start), start);
        }
    }
}
