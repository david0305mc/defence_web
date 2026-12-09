using System;
using DefenceWeb.Presentation;
using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game.Rendering
{
    /// <summary>Articulated web hero models; all combat state is read-only.</summary>
    public sealed class HeroView
    {
        public readonly HeroPose Pose;
        private readonly Transform _root;
        private readonly Transform[] _parts = new Transform[42], _lenses = new Transform[7], _horns = new Transform[2];
        private readonly MeshRenderer[] _renderers = new MeshRenderer[42];
        private readonly InstanceBatch _echoes;
        private readonly HeroVfx _fx = new HeroVfx();
        private readonly LineRenderer _path;
        private readonly Transform _health, _healthBack;
        private readonly MaterialPropertyBlock _color = new MaterialPropertyBlock();
        private HeroId _model = (HeroId)(-1);
        private HeroPart[] _modelParts;
        private static readonly Matrix4x4 Reflect = Matrix4x4.Scale(new Vector3(1, 1, -1));
        public Vector3 BladeBase, BladeTip;
        public HeroView(Transform parent, HeroMotionTuning settings = null)
        {
            Pose = new HeroPose(settings);
            _root = new GameObject("Articulated Hero").transform; _root.SetParent(parent, false);
            var cube = MeshFactory.HeroBody();
            for (int i=0;i<_parts.Length;i++) { var go=Parts.Mesh(_root,cube,Palette.Solid(0xffffff),0,0,0); _parts[i]=go.transform; _renderers[i]=go.GetComponent<MeshRenderer>(); }
            for (int i=0;i<7;i++) _lenses[i]=Parts.Mesh(_root,MeshFactory.Icosahedron(1),Palette.Emissive(0x7fff9f,0x7fff9f,.6f),0,0,0).transform;
            for (int i=0;i<2;i++) _horns[i]=Parts.Mesh(_root,MeshFactory.Cone(.13f,.48f,5),Palette.Solid(0xc99d54),0,0,0).transform;
            _echoes=new InstanceBatch(cube,FxMaterials.Get(FxBlend.Additive),126);
            _path=new GameObject("Hero path").AddComponent<LineRenderer>();_path.transform.SetParent(_root,false);_path.sharedMaterial=FxMaterials.Get(FxBlend.Alpha);_path.startColor=_path.endColor=Palette.ToColor(0x95f3d3,.8f);_path.widthMultiplier=.035f;_path.positionCount=0;
            _healthBack=Parts.Mesh(_root,MeshFactory.Plane(1.2f,.12f),FxMaterials.Create(FxBlend.OverlayAlpha,Palette.ToColor(0x203e39)),0,0,0,false).transform;
            _health=Parts.Mesh(_root,MeshFactory.Plane(1.16f,.075f),FxMaterials.Create(FxBlend.OverlayAlpha,Palette.ToColor(0x8ce6b9)),0,0,0,false).transform;
        }
        private static Quaternion Rot(float x,float y,float z) => Quaternion.AngleAxis(x*Mathf.Rad2Deg,Vector3.right)*Quaternion.AngleAxis(y*Mathf.Rad2Deg,Vector3.up)*Quaternion.AngleAxis(z*Mathf.Rad2Deg,Vector3.forward);
        private static Matrix4x4 Tr(Vector3 p,float x=0,float y=0,float z=0) => Matrix4x4.TRS(p,Rot(x,y,z),Vector3.one);
        private static void Put(Transform t,Matrix4x4 web) { var m=Reflect*web*Reflect; t.SetPositionAndRotation(m.GetColumn(3),m.rotation);t.localScale=m.lossyScale; }
        private static float Pulse(double age,double duration) => age>=0&&age<duration?Mathf.Sin((float)(age/duration*Math.PI)):0;
        public void Render(Kingdom s,Camera camera,float dt,bool targeting,double range)
        {
            var h=s.Hero;Pose.Update(h,s.Time,dt);double time=Pose.Time,death=time-h.DeathAt;
            bool dead=h.Hp<=0,visible=h.Enabled&&(!dead||death<.9);
            _modelParts=h.Id==HeroId.Duelist?HeroModels.Duelist:h.Id==HeroId.Ranger?HeroModels.Ranger:HeroModels.Guardian;
            bool changed=_model!=h.Id;_model=h.Id;
            double qa=s.Time-h.SkillCasts[0].At,wa=s.Time-h.SkillCasts[1].At,ea=s.Time-h.SkillCasts[2].At,ra=s.Time-h.SkillCasts[3].At;
            bool dq=!dead&&!h.Marching&&h.Id==HeroId.Duelist&&qa>=0&&qa<HeroPose.DuelistQ,rq=!dead&&!h.Marching&&h.Id==HeroId.Ranger&&qa>=0&&qa<HeroPose.RangerQ,med=!dead&&h.Id==HeroId.Duelist&&h.WTime>0;
            float cast=!dead&&!h.Marching?Pulse(ea,.5):0,reload=!dead&&!h.Marching?Pulse(wa,.55):0,awaken=!dead&&!h.Marching?Pulse(ra,.7):0;
            double strike=time-h.LastAttack,windup=h.AttackWindup;float swing=0;
            if(Pose.Attacking(h)) {if(strike<windup*.72)swing=(float)(-1.1*HeroPose.Smooth(strike/(windup*.72)));else if(strike<windup)swing=(float)(-1.1+2.4*HeroPose.Smooth((strike-windup*.72)/(windup*.28)));else swing=(float)(1.3*(1-HeroPose.Smooth((strike-windup)/Pose.Settings.RecoverySeconds)));}
            if(h.Id==HeroId.Ranger)swing=-.12f+(Pose.Attacking(h)?.22f*Pulse(strike,windup+Pose.Settings.RecoverySeconds):0);
            if(h.Id==HeroId.Duelist&&cast>0)swing=-1.2f*cast;if(h.Id==HeroId.Guardian&&cast>0)swing=-.8f+1.8f*cast;
            swing-=.5f*awaken;
            if(!dead&&!h.Marching&&h.Id==HeroId.Ranger&&ea>=0&&ea<.4)swing=-.25f+.35f*Pulse(ea,.4);
            if(dq)swing=-.65f+1.6f*Pulse(qa,HeroPose.DuelistQ);if(med)swing=-1.05f;
            float gait=(float)Pose.Gait,walk=(float)Pose.Walk,stride=med||rq?0:Mathf.Sin(gait)*.52f*walk,scale=(float)Pose.Scale,roll=rq?(float)(-Math.PI*2*HeroPose.Smooth(qa/HeroPose.RangerQ)):0;
            float facing=(float)Pose.Facing,bob=(1-Mathf.Cos(gait*2))*.018f*walk;
            var pos=new Vector3(Coords.WorldX(Pose.X),.34f+bob+(dead?0:Mathf.Sin((float)time*2)*.008f)+(med?-.13f:0)+.8f*scale*(1-Mathf.Cos(roll))+(rq?.15f*Pulse(qa,HeroPose.RangerQ):0),-Coords.WorldZ(Pose.Z));
            pos.x-=Mathf.Sin(facing)*.8f*scale*Mathf.Sin(roll);pos.z-=Mathf.Cos(facing)*.8f*scale*Mathf.Sin(roll);
            var root=Matrix4x4.TRS(pos,Quaternion.AngleAxis(facing*Mathf.Rad2Deg,Vector3.up)*Quaternion.AngleAxis((dead?(float)HeroPose.Smooth(death/.65)*Mathf.PI/2:roll)*Mathf.Rad2Deg,Vector3.right),Vector3.one*scale*(dead?Mathf.Max(.2f,1-(float)death*.5f):1));
            bool hit=time-h.LastHit<.18;
            var torso=root*Tr(new Vector3(0,.6f,0),med?0:hit?-.1f:Mathf.Max(0,swing)*.12f+(h.RTime>0&&h.Moving?.15f:0),dq?(float)(qa/HeroPose.DuelistQ*Math.PI*2):-swing*.13f,Mathf.Sin(gait)*.035f*walk);
            for(int i=0;i<_parts.Length;i++)
            {
                bool on=visible&&i<_modelParts.Length;_parts[i].gameObject.SetActive(on);if(!on)continue;
                var p=_modelParts[i];var parent=torso;var local=p.Position-new Vector3(0,.6f,0);int j=p.Joint;
                if(j>=1&&j<=6) {bool left=j%2==1;float angle=left?stride:-stride;parent=root*Tr(new Vector3(p.Position.x,.5f,0),med?-.85f:angle,0,med?(left?-.8f:.8f):0);local.x=0;local.y=p.Position.y-.5f;if(j>=3){parent*=Tr(new Vector3(0,-.24f,0),med?1.65f:-Mathf.Max(0,Mathf.Sin(gait+(left?0:Mathf.PI)))*.65f*walk);local.y=p.Position.y-.26f;}}
                else if(j>=7&&j<=9){bool right=j!=7;parent=torso*Tr(new Vector3(right?.4f:-.4f,.44f,0),right?swing-stride*.3f:reload>0?-1.25f*reload:-swing*.25f+stride*.45f,0,med?(right?-.55f:.55f):dq?(right?-.9f:.5f):(right?-.08f:.08f)+(right?-1:1)*awaken*.4f);local.x-=right?.4f:-.4f;local.y=p.Position.y-1.04f;}
                var rot=p.Rotation;if(j==10||j==11)rot.x+=-.15f-walk*.25f-awaken*.5f+Mathf.Sin((float)time*5+p.Position.x*3)*.1f;if(j==12)rot.z+=Mathf.Sin((float)time*4)*.07f;
                var matrix=parent*Matrix4x4.TRS(local,Rot(rot.x,rot.y,rot.z),p.Size);Put(_parts[i],matrix);
                if(changed)_renderers[i].sharedMaterial=Palette.Solid(p.Color,.25f);
                int tint=hit?0xffe9d0:j==9&&(h.QReady>0||h.ETime>0||h.Id==HeroId.Ranger&&h.WTime>0||time-h.LastEmpowered<.3)?0xffe999:p.Color;
                _color.SetColor("_BaseColor",Palette.ToColor(tint));_renderers[i].SetPropertyBlock(_color);
                if(i==19)BladeBase=Reflect.MultiplyPoint3x4(matrix.MultiplyPoint3x4(Vector3.zero));if(i==20)BladeTip=Reflect.MultiplyPoint3x4(matrix.MultiplyPoint3x4(new Vector3(0,.5f,0)));
                if(dq||rq||h.RTime>0&&h.Moving)for(int e=0;e<3;e++){var m=Reflect*matrix*Reflect;float back=.28f*(e+1);m.m03-=Mathf.Sin(facing)*back;m.m23+=Mathf.Cos(facing)*back;_echoes.Add(m,Palette.ToColor(h.Id==HeroId.Ranger?0xafb8e9:0xffe080,.13f));}
            }
            for(int i=0;i<7;i++){bool on=visible&&h.Id==HeroId.Duelist;_lenses[i].gameObject.SetActive(on);if(on)Put(_lenses[i],torso*Matrix4x4.TRS(HeroModels.Lenses[i]-new Vector3(0,.6f,0),Quaternion.identity,new Vector3(.047f,.047f,.035f)));}
            for(int i=0;i<2;i++){bool on=visible&&h.Id==HeroId.Guardian;_horns[i].gameObject.SetActive(on);if(on)Put(_horns[i],torso*Tr(new Vector3(i==1?.29f:-.29f,1.1f,0),0,0,i==1?-.3f:.3f));}
            _echoes.Draw();_fx.Render(s,Pose,BladeBase,BladeTip,targeting,range);
            _health.gameObject.SetActive(h.Enabled&&!dead);_healthBack.gameObject.SetActive(h.Enabled&&!dead);
            var hp=Coords.World(Pose.X,Pose.Z,.35f+2.05f*scale);var hpRot=camera.transform.rotation*Quaternion.Euler(90,0,0);
            _health.SetPositionAndRotation(hp-camera.transform.forward*.01f,hpRot);_healthBack.SetPositionAndRotation(hp,hpRot);_health.localScale=new Vector3(Mathf.Clamp01((float)(h.Hp/h.MaxHp)),1,1);
            _path.positionCount=0;
            if(h.Enabled&&!dead&&time<h.PathUntil){int cell=JsMath.RoundToInt(h.Z)*GameConfig.Size+JsMath.RoundToInt(h.X),count=0;_path.positionCount=GameConfig.Size*GameConfig.Size;for(int n=0;n<GameConfig.Size*GameConfig.Size;n++){_path.SetPosition(count++,Coords.World(cell%GameConfig.Size,cell/GameConfig.Size,.07f));if(h.Field[cell]<=0)break;int next=cell,x=cell%GameConfig.Size,z=cell/GameConfig.Size;Check(x+1,z);Check(x-1,z);Check(x,z+1);Check(x,z-1);if(next==cell)break;cell=next;void Check(int nx,int nz){if(nx<0||nz<0||nx>=GameConfig.Size||nz>=GameConfig.Size)return;int k=nz*GameConfig.Size+nx;if(h.Field[k]>=0&&h.Field[k]<h.Field[next])next=k;}}_path.positionCount=count;}
        }
    }
}
