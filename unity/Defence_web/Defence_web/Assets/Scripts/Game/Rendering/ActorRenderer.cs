using DefenceWeb.Simulation;
using UnityEngine;
namespace DefenceWeb.Game.Rendering
{
 public sealed class ActorRenderer
 {
  private sealed class View { public Transform Root, Left, Right, Sword, Health, Back; public MeshRenderer Body, Helmet; public LineRenderer Path; }
  private readonly View[] _soldiers=new View[GameConfig.Infantry.Capacity];
  private readonly HeroView _hero;
  private readonly MaterialPropertyBlock _color=new MaterialPropertyBlock();
  public ActorRenderer(Transform root, DefenceWeb.Presentation.HeroMotionTuning settings = null)
  {
   _hero=new HeroView(root, settings);
   for(int i=0;i<_soldiers.Length;i++){
    var v=new View {Root=new GameObject("Soldier "+i).transform};v.Root.SetParent(root,false);
    v.Body=Parts.Box(v.Root,.29f,.4f,.23f,0x526f68,0,.4f,0).GetComponent<MeshRenderer>();
    Parts.Mesh(v.Root,MeshFactory.Icosahedron(.17f),Palette.Solid(0xd8c2a0),0,.74f,0);
    v.Helmet=Parts.Cyl(v.Root,.19f,.2f,.14f,0x8b7350,0,.86f,0,6).GetComponent<MeshRenderer>();
    v.Left=Parts.Box(v.Root,.1f,.24f,.12f,0x465344,-.09f,.12f,0).transform;v.Right=Parts.Box(v.Root,.1f,.24f,.12f,0x465344,.09f,.12f,0).transform;
    v.Sword=Parts.Box(v.Root,.055f,.65f,.055f,0xdce3d5,.24f,.53f,0).transform;Parts.Box(v.Root,.25f,.32f,.07f,0x6b8b6d,-.23f,.46f,.15f);
    v.Back=Parts.Mesh(root,MeshFactory.Plane(.65f,.075f),FxMaterials.Create(FxBlend.OverlayAlpha,Palette.ToColor(0x354634)),0,0,0,false).transform;
    v.Health=Parts.Mesh(root,MeshFactory.Plane(.62f,.05f),FxMaterials.Create(FxBlend.OverlayAlpha,Palette.ToColor(0xa3df86)),0,0,0,false).transform;
    v.Path=new GameObject("Squad route "+i).AddComponent<LineRenderer>();v.Path.transform.SetParent(root,false);v.Path.sharedMaterial=FxMaterials.Get(FxBlend.Alpha);v.Path.startColor=v.Path.endColor=Palette.ToColor(0xffedab,.7f);v.Path.widthMultiplier=.025f;v.Path.positionCount=0;_soldiers[i]=v;
   }
  }
  public void Render(Kingdom s,Camera camera,float dt,bool heroTargeting,double heroRange)
  {
   _hero.Render(s,camera,dt,heroTargeting,heroRange);
   for(int i=0;i<_soldiers.Length;i++){
    var a=s.Infantry.Soldiers[i];var v=_soldiers[i];bool dead=a.Hp<=0;double age=s.Time-a.DeathAt;var b=s.ById(a.BarracksId);bool on=b!=null&&(!dead||age<=.8);
    v.Root.gameObject.SetActive(on);bool health=on&&!dead&&(a.Hp<a.MaxHp||s.Time-a.LastHit<2);v.Health.gameObject.SetActive(health);v.Back.gameObject.SetActive(health);v.Path.positionCount=0;if(!on)continue;
    float phase=(float)s.Time*13+i,bob=a.Moving?Mathf.Abs(Mathf.Sin(phase))*.045f:0;double strike=s.Time-a.LastAttack;float swing=strike>=0&&strike<.4?Mathf.Sin((float)strike/.4f*Mathf.PI):0;bool hit=s.Time-a.LastHit<.18;
    v.Root.position=Coords.World(a.X,a.Z,.35f+bob-(dead?Mathf.Min(.3f,(float)age*.4f):0));v.Root.rotation=Quaternion.Euler(dead?-Mathf.Min(90,(float)age*5*Mathf.Rad2Deg):hit?-8.6f:0,Coords.Yaw(a.Facing),0);v.Root.localScale=Vector3.one*(dead?Mathf.Max(.1f,1-(float)age*.6f):1);
    float step=a.Moving?Mathf.Sin(phase)*.55f*Mathf.Rad2Deg:0;v.Left.localRotation=Quaternion.Euler(-step,0,0);v.Right.localRotation=Quaternion.Euler(step,0,0);v.Sword.localPosition=Coords.Local(.24f,.53f-swing*.09f,swing*.28f);v.Sword.localRotation=Quaternion.Euler(swing*1.4f*Mathf.Rad2Deg,0,0);
    _color.SetColor("_BaseColor",Palette.ToColor(hit?0xffe5c1:BuildingModels.UpgradeColor(b.Level)));v.Helmet.SetPropertyBlock(_color);_color.SetColor("_BaseColor",Palette.ToColor(hit?0xffe5c1:0x526f68));v.Body.SetPropertyBlock(_color);
    if(health){var pos=Coords.World(a.X,a.Z,1.58f);var rot=camera.transform.rotation*Quaternion.Euler(90,0,0);v.Back.SetPositionAndRotation(pos,rot);v.Health.SetPositionAndRotation(pos-camera.transform.forward*.01f,rot);v.Health.localScale=new Vector3((float)(a.Hp/a.MaxHp),1,1);}
    bool first=true;for(int j=0;j<i;j++)if(s.Infantry.Soldiers[j].BarracksId==a.BarracksId&&s.Infantry.Soldiers[j].Hp>0){first=false;break;}
    if(!dead&&first&&s.Time<s.Infantry.PathUntil){int cell=JsMath.RoundToInt(a.Z)*GameConfig.Size+JsMath.RoundToInt(a.X),count=0;var field=s.Infantry.Field;v.Path.positionCount=GameConfig.Size*GameConfig.Size;for(int n=0;n<GameConfig.Size*GameConfig.Size;n++){v.Path.SetPosition(count++,Coords.World(cell%GameConfig.Size,cell/GameConfig.Size,.06f));if(field[cell]<=0)break;int next=cell,x=cell%GameConfig.Size,z=cell/GameConfig.Size;Check(x+1,z);Check(x-1,z);Check(x,z+1);Check(x,z-1);if(next==cell)break;cell=next;void Check(int nx,int nz){if(nx<0||nz<0||nx>=GameConfig.Size||nz>=GameConfig.Size)return;int k=nz*GameConfig.Size+nx;if(field[k]>=0&&field[k]<field[next])next=k;}}v.Path.positionCount=count;}
   }
  }
 }
}
