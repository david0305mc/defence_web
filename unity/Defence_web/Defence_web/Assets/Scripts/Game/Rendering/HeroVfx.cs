using DefenceWeb.Presentation;
using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>Bounded, allocation-free skill visuals sampled from independent cast snapshots.</summary>
    public sealed class HeroVfx
    {
        private readonly InstanceBatch _rings=new InstanceBatch(MeshFactory.Ring(.96f,1,48),FxMaterials.Get(FxBlend.Additive),48);
        private readonly InstanceBatch _arcs=new InstanceBatch(Arc(),FxMaterials.Get(FxBlend.Additive),32);
        private readonly InstanceBatch _sparks=new InstanceBatch(MeshFactory.Octahedron(1),FxMaterials.Get(FxBlend.Additive),96);
        private readonly InstanceBatch _lines=new InstanceBatch(MeshFactory.Box(1,1,1),FxMaterials.Get(FxBlend.Additive),96);
        private const float Tau=Mathf.PI*2;
        private static Mesh Arc()
        {
            var vertices=new Vector3[98];var indices=new int[288];
            for(int i=0;i<=48;i++){float a=i/48f*Mathf.PI*1.35f;vertices[i*2]=new Vector3(Mathf.Sin(a)*.84f,0,Mathf.Cos(a)*.84f);vertices[i*2+1]=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));if(i==48)continue;int j=i*6,k=i*2;indices[j]=k;indices[j+1]=k+2;indices[j+2]=k+1;indices[j+3]=k+1;indices[j+4]=k+2;indices[j+5]=k+3;}
            var m=new Mesh{name="Hero sword arc",vertices=vertices,triangles=indices};m.RecalculateNormals();m.RecalculateBounds();return m;
        }
        private void Ring(Vector3 p,float r,int c,float alpha=1,float tilt=0) => _rings.Add(Matrix4x4.TRS(p,Quaternion.Euler(tilt,0,0),Vector3.one*r),Palette.ToColor(c,alpha));
        private void ArcAt(Vector3 p,float r,int c,float alpha,float angle,float tilt=0) => _arcs.Add(Matrix4x4.TRS(p,Quaternion.Euler(tilt,angle,0),Vector3.one*r),Palette.ToColor(c,alpha));
        private void Spark(Vector3 p,Vector3 size,int c,float alpha,float spin=0) => _sparks.Add(Matrix4x4.TRS(p,Quaternion.Euler(0,spin,spin),size),Palette.ToColor(c,alpha));
        private void Line(Vector3 a,Vector3 b,float width,int c,float alpha=1)
        {var d=b-a;if(d.sqrMagnitude<.000001f||alpha<=0)return;_lines.Add(Matrix4x4.TRS((a+b)*.5f,Quaternion.FromToRotation(Vector3.up,d.normalized),new Vector3(width,d.magnitude,width)),Palette.ToColor(c,alpha));}
        private void Burst(Vector3 p,double age,int c,float radius=1)
        {if(age<0||age>.55)return;float t=(float)(age/.55),fade=(1-t)*(1-t);Ring(p+Vector3.up*.6f,.25f+t*radius,c,fade);for(int i=0;i<10;i++){float a=i*Tau/10,r=(.12f+t*.8f)*radius;Spark(p+new Vector3(Mathf.Sin(a)*r,.8f+Mathf.Sin(t*Mathf.PI)*.6f,Mathf.Cos(a)*r),new Vector3(.045f,.13f,.045f)*(1-t),c,fade,a*Mathf.Rad2Deg);}}
        public void Render(Kingdom s,HeroPose pose,Vector3 bladeBase,Vector3 bladeTip,bool targeting,double range)
        {
            var h=s.Hero;var u=s.Units;double time=pose.Time;var v=h.SkillCasts;var p=Coords.World(pose.X,pose.Z);bool alive=h.Enabled&&h.Hp>0;
            if(alive)
            {
                Ring(p+Vector3.up*.06f,(h.RTime>0?.85f:.6f)*Coords.Cell,0x87f0d4,.65f);
                if(targeting&&range>0)Ring(p+Vector3.up*.08f,(float)range*Coords.Cell,0xa4e8d7,.5f);
                double qa=time-v[0].At,wa=time-v[1].At,ea=time-v[2].At,ra=time-v[3].At,hit=time-h.LastImpact;
                if(hit>=0&&hit<.22){int c=h.Id==HeroId.Duelist?0xffe785:h.Id==HeroId.Ranger?0xe5d8ff:0x9effdd;Burst(Coords.World(h.ImpactX,h.ImpactZ),hit,c,.55f);if(h.Id!=HeroId.Ranger)ArcAt(p+Vector3.up*1.1f,1.7f,c,1-(float)hit/.22f,(float)(h.AttackFacing*180/System.Math.PI+hit*150),15);}
                if(h.Id==HeroId.Duelist)
                {
                    if(qa>=0&&qa<.75){float fade=1-(float)qa/.75f;var at=Coords.World(v[0].X,v[0].Z,1.2f);ArcAt(at,2.4f,0xffdc59,fade,(float)qa*900);ArcAt(at+Vector3.up*.15f,1.8f,0xdbffe0,fade,-(float)qa*1100,13);
                        for(int i=0;i<v[0].Count;i++){double age=qa-i*.055;if(age<0||age>.4)continue;float f=1-(float)age/.4f;var q=Coords.World(v[0].Points[i*2],v[0].Points[i*2+1],1.1f);Line(q+new Vector3(-.55f,0,-.2f),q+new Vector3(.55f,.9f,.2f),.055f,0xffffbd,f);Line(q+new Vector3(-.4f,.7f,.2f),q+new Vector3(.4f,0,-.2f),.035f,0x8cf5b1,f);if(i>0)Line(Coords.World(v[0].Points[(i-1)*2],v[0].Points[(i-1)*2+1],1.2f),q,.025f,0xedffb7,f);}}
                    if(h.WTime>0){Ring(p+Vector3.up*.8f,.8f,0x77f7b0,.8f);Ring(p+Vector3.up*(1.3f+Mathf.Sin((float)time*3)*.12f),.65f,0xc5ffbe,.55f);for(int i=0;i<8;i++){float a=(float)time*1.5f+i*Tau/8,lift=((float)time*.6f+i*.13f)%1;var q=p+new Vector3(Mathf.Sin(a)*.85f,.8f+lift*2,Mathf.Cos(a)*.85f);Line(q-Vector3.right*.07f,q+Vector3.right*.07f,.025f,0xb4ffb0,1-lift);Line(q-Vector3.up*.07f,q+Vector3.up*.07f,.025f,0xb4ffb0,1-lift);}}
                    if(h.ETime>0){Line(bladeBase,bladeTip,.075f,0xd6ff8f,.85f);for(int i=0;i<6;i++){float t=((float)time*2+i/6f)%1;Spark(Vector3.Lerp(bladeBase,bladeTip,t),new Vector3(.045f,.08f,.045f),0xffe45e,.8f,(float)time*200);}}
                    Burst(p,ea,0xe9ff77,1.5f);
                }
                else if(h.Id==HeroId.Ranger)
                {
                    if(qa>=0&&qa<.45)for(int i=0;i<5;i++){float t=i/4f;ArcAt(Coords.World(v[0].X+(v[0].EndX-v[0].X)*t,v[0].Z+(v[0].EndZ-v[0].Z)*t,.55f),.5f,0x9bbcfb,(1-(float)qa/.45f)*(1-t*.5f),(float)v[0].Facing*Mathf.Rad2Deg+i*23);}
                    if(h.WTime>0){Ring(p+Vector3.up*1.35f,.75f,0xd4dfff,.65f,20);for(int i=0;i<3;i++){float a=(float)time*3+i*Tau/3;Spark(p+new Vector3(Mathf.Sin(a)*.7f,1.55f,Mathf.Cos(a)*.7f),new Vector3(.09f,.14f,.09f),0xd9e5ff,.9f,(float)time*150);}}
                    int target=h.ComboTarget;if(target>=0&&u.Active[target]!=0&&u.Generation[target]==h.ComboGeneration&&h.ComboHits>0){var q=Coords.World(u.X[target],u.Z[target]);int hits=h.WTime>0?2:3;Ring(q+Vector3.up*.1f,.65f,0xd8dcff,.65f);for(int i=0;i<hits;i++){float a=i*Tau/hits;Spark(q+new Vector3(Mathf.Sin(a)*.65f,1.35f,Mathf.Cos(a)*.65f),new Vector3(.1f,.16f,.1f),i<h.ComboHits?0xf4edff:0x5d6891,i<h.ComboHits?1:.35f,(float)time*110);}}
                    Burst(Coords.World(h.ProcX,h.ProcZ),time-h.LastProc,0xe9dcff,1.7f);
                    if(ea>=0&&ea<.7){float t=Mathf.Min(1,(float)ea/.18f);var from=Coords.World(v[2].X,v[2].Z,1.65f);var to=Coords.World(v[2].EndX,v[2].EndZ,1.65f);if(t<1)Line(Vector3.Lerp(from,to,Mathf.Max(0,t-.3f)),Vector3.Lerp(from,to,t),.12f,0xffdceb);Burst(Coords.World(v[2].EndX,v[2].EndZ),ea-.16,v[2].Wall?0xffc474:0xf0dfff,1.3f);}
                    int ei=v[2].Target;if(v[2].Wall&&ei>=0&&u.Active[ei]!=0&&u.Generation[ei]==v[2].Generation&&u.Stun[ei]>0)for(int i=0;i<3;i++){float a=(float)time*5+i*Tau/3;Spark(Coords.World(u.X[ei],u.Z[ei])+new Vector3(Mathf.Sin(a)*.35f,1.65f,Mathf.Cos(a)*.35f),Vector3.one*.08f,0xffda7b,1,(float)time*180);}
                    Burst(p,wa,0xd6dbff,1.1f);
                    double shot=time-h.LastShot;if(shot>=0&&shot<.22){float t=(float)shot/.22f;var from=Coords.World(h.ShotStartX,h.ShotStartZ,1.65f);var to=Coords.World(h.ShotX,h.ShotZ,1.65f);var d=(to-from).normalized;var q=Vector3.Lerp(from,to,t);Line(q-d*.3f,q+d*.15f,.045f,0xdfd5ff);}
                }
                else
                {
                    if(h.QReady>0)Line(bladeBase,bladeTip,.1f,0xa1ffe0,.6f+.3f*Mathf.Sin((float)time*10));
                    if(wa>=0&&wa<.5)Line(Coords.World(v[1].X,v[1].Z,1.6f),Vector3.Lerp(Coords.World(v[1].X,v[1].Z,1.6f),Coords.World(v[1].EndX,v[1].EndZ,1.3f),Mathf.Min(1,(float)wa/.3f)),.07f,0xc795ff,1-(float)wa/.5f);
                    Burst(Coords.World(v[2].EndX,v[2].EndZ),ea,0xbf8bff,2.4f);
                    if(h.WTarget>=0&&u.Active[h.WTarget]!=0&&u.Generation[h.WTarget]==h.WGeneration&&u.Wither[h.WTarget]>0)Ring(Coords.World(u.X[h.WTarget],u.Z[h.WTarget],.08f),.8f,0xbb74e0,.85f);
                    if(h.RTime>0)Ring(p+Vector3.up*.08f,(float)h.Def.R.Radius*Coords.Cell,0xe8c567,.5f);
                }
                if(ra>=0&&ra<.9){float t=(float)ra/.9f;Ring(Coords.World(v[3].X,v[3].Z,.08f),.3f+t*2.8f,h.Id==HeroId.Ranger?0xdf95f7:0xffdc72,1-t);Ring(Coords.World(v[3].X,v[3].Z,1+t*1.6f),.9f,0xffdc72,(1-t)*.65f);}
                if(h.RTime>0){int c=h.Id==HeroId.Ranger?0xd495ef:0xffe69b;var forward=new Vector3(Mathf.Sin((float)pose.Facing),0,-Mathf.Cos((float)pose.Facing));var side=new Vector3(forward.z,0,-forward.x);for(int i=0;i<5;i++){var q=p+side*((i-2)*.17f)-forward*(.3f+i*.12f)+Vector3.up*(.9f+i*.2f);Line(q,q-forward*(h.Moving?1.25f:.6f),.025f,c,.55f);}ArcAt(p+Vector3.up*.12f,1.2f,c,.45f,(float)time*170);}
            }
            if(h.Enabled&&h.Id==HeroId.Guardian&&h.Zone.Remaining>0){float r=(float)h.Def.E.Radius*Coords.Cell;var q=Coords.World(h.Zone.X,h.Zone.Z,.07f);Ring(q,r,0xddd1ff,.85f);for(int i=0;i<12;i++){float a=i*Tau/12+(float)time*.2f;Spark(q+new Vector3(Mathf.Sin(a)*r*.8f,.2f+Mathf.Sin((float)time*2+i)*.12f,Mathf.Cos(a)*r*.8f),new Vector3(.12f,.3f,.12f),0xc3a1f5,.7f,a*Mathf.Rad2Deg);}}
            _rings.Draw();_arcs.Draw();_sparks.Draw();_lines.Draw();
        }
    }
}
