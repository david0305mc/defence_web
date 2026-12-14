using System;

namespace DefenceWeb.Simulation
{
    public partial class Kingdom
    {
        private void ConfigureBoss(int i)
        {
            var u=Units;u.BossKind[i]=(byte)(u.Boss[i]!=0?Math.Min(4,Math.Max(1,(Wave+4)/5)):0);
            u.BossStage[i]=u.BossTargets[i]=0;u.BossDX[i]=u.BossDZ[i]=u.BossX2[i]=u.BossZ2[i]=0;
        }
        public BossPatternDef BossDefinition(int i)=>GameConfig.BossPatterns[Units.BossKind[i]==0?1:Units.BossKind[i]];
        public double BossDuration(int i)=>Units.BossStage[i]!=0?BossDefinition(i).Follow:BossDefinition(i).Windup;
        public int BossZoneCount(int i,bool preview=false)
        {
            var u=Units;return u.BossKind[i]==2?(preview?3-u.BossStage[i]:1):u.BossKind[i]==3?Math.Max(1,(int)u.BossTargets[i]):u.BossKind[i]==4?5:1;
        }
        public double BossZoneX(int i,int n=0)
        {
            var u=Units;var d=BossDefinition(i);int kind=u.BossKind[i];
            if(kind==2)return u.CastX[i]+u.BossDX[i]*(u.BossStage[i]+n)*d.Spacing;
            if(kind==3&&n!=0)return u.BossX2[i];
            if(kind==4&&n!=0){if(u.BossStage[i]!=0)return u.CastX[i]+(n<=2?1:-1)*d.Spacing/Math.Sqrt(2);return u.CastX[i]+(n==1?d.Spacing:n==2?-d.Spacing:0);}
            return u.CastX[i];
        }
        public double BossZoneZ(int i,int n=0)
        {
            var u=Units;var d=BossDefinition(i);int kind=u.BossKind[i];
            if(kind==2)return u.CastZ[i]+u.BossDZ[i]*(u.BossStage[i]+n)*d.Spacing;
            if(kind==3&&n!=0)return u.BossZ2[i];
            if(kind==4&&n!=0){if(u.BossStage[i]!=0)return u.CastZ[i]+(n%2!=0?1:-1)*d.Spacing/Math.Sqrt(2);return u.CastZ[i]+(n==3?d.Spacing:n==4?-d.Spacing:0);}
            return u.CastZ[i];
        }
        public bool StartBossAttack(int i,double x,double z,int target=0)
        {
            var u=Units;if(u.Active[i]==0||u.Boss[i]==0||u.Cast[i]>0||u.SpecialCooldown[i]>0)return false;
            var d=BossDefinition(i);u.BossStage[i]=0;u.BossTargets[i]=1;u.CastTarget[i]=target;u.CastX[i]=x;u.CastZ[i]=z;
            double dx=x-u.X[i],dz=z-u.Z[i],len=JsMath.Hypot(dx,dz);u.BossDX[i]=len!=0?dx/len:0;u.BossDZ[i]=len!=0?dz/len:1;
            if(u.BossKind[i]==3)
            {
                u.BossTargets[i]=2;u.BossX2[i]=Math.Max(0,Math.Min(GameConfig.Size-1,x+u.BossDZ[i]*d.Spacing));u.BossZ2[i]=Math.Max(0,Math.Min(GameConfig.Size-1,z-u.BossDX[i]*d.Spacing));
                Building second=null;double best=d.Range*d.Range;
                foreach(var b in Buildings)
                {
                    if(b.Hp<=0||b.Id==target||!(b.Type==BuildingType.Archer||b.Type==BuildingType.Cannon||b.Type==BuildingType.Frost))continue;
                    double px=b.X+(b.Size-1)/2d,pz=b.Z+(b.Size-1)/2d,dist=(px-x)*(px-x)+(pz-z)*(pz-z);
                    if(dist>0&&dist<best){second=b;best=dist;}
                }
                if(second!=null){u.BossX2[i]=second.X+(second.Size-1)/2d;u.BossZ2[i]=second.Z+(second.Size-1)/2d;}
            }
            u.Cast[i]=d.Windup;return true;
        }
        private void InterruptBoss(int i)
        {
            var u=Units;if(u.Boss[i]==0||u.Cast[i]<=0)return;u.Cast[i]=0;u.CastTarget[i]=0;u.BossStage[i]=0;u.SpecialCooldown[i]=BossDefinition(i).Cooldown;
        }
        public bool BossContains(int i,double x,double z)
        {
            var d=BossDefinition(i);for(int n=0;n<BossZoneCount(i);n++)if(JsMath.Hypot(x-BossZoneX(i,n),z-BossZoneZ(i,n))<=d.Radius)return true;return false;
        }
        private void HitBossAttack(int i)
        {
            var d=BossDefinition(i);int count=BossZoneCount(i);
            foreach(var a in Infantry.Soldiers)if(a.BarracksId!=0&&a.Hp>0&&BossContains(i,a.X,a.Z))Infantry.Hurt(a,d.Damage);
            if(Hero!=null&&BossContains(i,Hero.X,Hero.Z))Hero.Hurt(d.Damage);
            foreach(var b in Buildings)if(b.Hp>0)for(int n=0;n<count;n++)if(BuildingDistanceSquared(b,BossZoneX(i,n),BossZoneZ(i,n))<=d.Radius*d.Radius){DamageBuilding(b,d.Damage);break;}
            for(int n=0;n<count;n++)if(Events.Count<140)Events.Add(new SimEvent {Type=SimEventType.Slam,X=BossZoneX(i,n),Z=BossZoneZ(i,n),Radius=d.Radius});
        }
        private bool TickBossAttack(int i,double dt)
        {
            var u=Units;u.SpecialCooldown[i]=Math.Max(0,u.SpecialCooldown[i]-dt);if(u.Cast[i]<=0)return false;
            u.Attacking[i]=1;u.Cast[i]=Math.Max(0,u.Cast[i]-dt);if(u.Cast[i]>1e-6)return true;
            u.Cast[i]=0;HitBossAttack(i);u.LastAttack[i]=Time;var d=BossDefinition(i);
            if(u.BossStage[i]+1<d.Beats){u.BossStage[i]++;u.Cast[i]=d.Follow;}else{u.BossStage[i]=0;u.SpecialCooldown[i]=d.Cooldown;u.Attack[i]=GameConfig.Monster.AttackInterval;}
            return true;
        }
    }
}
