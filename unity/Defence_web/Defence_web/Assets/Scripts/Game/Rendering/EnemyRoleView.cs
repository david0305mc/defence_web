using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>Role silhouettes and cast cues, in five bounded instance batches.</summary>
    public sealed class EnemyRoleView
    {
        private readonly InstanceBatch _box = new InstanceBatch(MeshFactory.Box(1,1,1),FxMaterials.Get(FxBlend.Opaque),GameConfig.Capacity*8,true);
        private readonly InstanceBatch _ball = new InstanceBatch(MeshFactory.Icosahedron(1),FxMaterials.Get(FxBlend.Opaque),GameConfig.Capacity*5,true);
        private readonly InstanceBatch _cone = new InstanceBatch(MeshFactory.Cone(1,1,5),FxMaterials.Get(FxBlend.Opaque),GameConfig.Capacity*3,true);
        private readonly InstanceBatch _ring = new InstanceBatch(MeshFactory.Ring(.92f,1,32),FxMaterials.Get(FxBlend.OverlayAlpha),GameConfig.Capacity);
        private readonly InstanceBatch _line = new InstanceBatch(MeshFactory.Box(1,1,1),FxMaterials.Get(FxBlend.OverlayAlpha),GameConfig.Capacity*2);
        private float _x,_z,_f,_sn,_cs;
        private Color _base;
        private void Put(InstanceBatch mesh,float x,float y,float z,float sx,float sy,float sz,float yaw,int hex)
        {
            mesh.Add(Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.Euler(0,Coords.Yaw(yaw),0),new Vector3(sx,sy,sz)),Palette.ToColor(hex,.65f));
        }
        private void Part(InstanceBatch mesh,float x,float y,float z,float sx,float sy,float sz,int hex=0)
        {
            mesh.Add(Matrix4x4.TRS(new Vector3(_x+_cs*x+_sn*z,y,_z+_sn*x-_cs*z),Quaternion.Euler(0,Coords.Yaw(_f),0),new Vector3(sx,sy,sz)),hex==0?_base:Palette.ToColor(hex));
        }
        public int Render(Kingdom sim)
        {
            var u=sim.Units; int count=0;
            for(int i=0;i<GameConfig.Capacity;i++)
            {
                if(u.Active[i]==0)continue;
                byte role=u.Role[i];_x=Coords.WorldX(u.X[i]);_z=Coords.WorldZ(u.Z[i]);_f=(float)u.Facing[i];_sn=Mathf.Sin(_f);_cs=Mathf.Cos(_f);
                float bob=Mathf.Sin((float)(sim.Time*9+u.Phase[i]))*.035f;
                _base=Palette.ToColor(sim.Time-u.LastHit[i]<.15?0xffe6ae:u.Slow[i]>0?0x81c7c5:role==1?0x8051b2:role==2?0x9cabbc:role==3?0x3b6e99:0x6fcc55);
                if(role!=0)count++;
                if(role==1)
                {
                    Part(_cone,0,.52f+bob,0,.43f,.9f,.43f);Part(_ball,0,1.04f+bob,0,.22f,.23f,.22f,0xb5ce8a);
                    Part(_cone,0,1.36f+bob,0,.32f,.5f,.32f);Part(_box,.43f,.85f,0,.07f,1.5f,.07f,0x6b4936);Part(_ball,.43f,1.63f,0,.15f,.18f,.15f,0x6bffb3);
                }
                if(role==2)
                {
                    Part(_ball,0,.42f+bob,0,.3f,.27f,.62f);Part(_ball,0,.62f+bob,.49f,.23f,.25f,.3f);Part(_box,0,.53f+bob,.73f,.22f,.15f,.23f,0x39424c);
                    for(int side=-1;side<=1;side+=2){Part(_cone,side*.16f,.92f+bob,.47f,.09f,.3f,.12f);for(int front=-1;front<=1;front+=2)Part(_box,side*.23f,.17f+Mathf.Sin((float)sim.Time*13+side*front)*.04f,front*.34f,.1f,.3f,.12f);}
                    Part(_cone,0,.5f,-.68f,.12f,.2f,.35f);
                }
                if(role==3)
                {
                    Part(_cone,0,.49f+bob,0,.34f,.7f,.34f);Part(_ball,0,.98f+bob,0,.24f,.25f,.24f,0xb5b8aa);Part(_cone,0,1.2f+bob,0,.28f,.25f,.28f,0x8aafc8);
                    Part(_box,0,.65f,.43f,.83f,1.03f,.13f,0xdcb86f);Part(_box,0,.65f,.51f,.67f,.85f,.06f,0x325b91);Part(_box,0,.65f,.55f,.08f,.7f,.03f,0xe7d2a0);Part(_box,.47f,.65f,0,.06f,.9f,.06f,0xe5e7de);
                }
                if(role==4||role==5)
                {
                    float k=role==4?1:.52f;Part(_ball,0,.38f*k,.02f,.64f*k,(.38f+bob)*k,.58f*k);
                    for(int side=-1;side<=1;side+=2){Part(_ball,side*.18f*k,.49f*k,.48f*k,.11f*k,.12f*k,.065f*k,0xf5ffdc);Part(_ball,side*.18f*k,.49f*k,.54f*k,.045f*k,.065f*k,.03f*k,0x1e3a32);}
                }
                if(sim.State==GameState.Battle&&role==1&&u.Cast[i]>0){float r=(float)(GameConfig.ShamanMonster.Radius*GameConfig.CellSize);Put(_ring,_x,.18f,_z,r,1,r,0,0x68ffb1);}
                if(sim.State==GameState.Battle&&role==2&&u.Cast[i]>0)
                {
                    float tx=Coords.WorldX(u.CastX[i]),tz=Coords.WorldZ(u.CastZ[i]);Put(_line,(_x+tx)/2,.18f,(_z+tz)/2,.38f,.035f,Vector2.Distance(new Vector2(tx,tz),new Vector2(_x,_z)),_f,0xffb447);
                }
                if(sim.State==GameState.Battle&&sim.Time-u.HealedAt[i]<.55)
                {
                    float hx=Coords.WorldX(u.HealX[i]),hz=Coords.WorldZ(u.HealZ[i]);Put(_line,(_x+hx)/2,.75f,(_z+hz)/2,.055f,.055f,Vector2.Distance(new Vector2(hx,hz),new Vector2(_x,_z)),Mathf.Atan2(hx-_x,_z-hz),0x65ffac);Put(_ring,_x,.19f,_z,.48f,1,.48f,0,0x65ffac);
                }
            }
            _box.Draw();_ball.Draw();_cone.Draw();_ring.Draw();_line.Draw();return count;
        }
    }
}
