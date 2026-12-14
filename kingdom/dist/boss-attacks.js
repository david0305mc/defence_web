import {CONFIG as C} from './config.js';

// Fixed slot data; no projectiles, summons, terrain changes or per-tick allocations.
export class BossAttacks {
  constructor(sim){this.sim=sim;const u=sim.units;
    for(const k of ['bossKind','bossStage','bossTargets'])u[k]=new Uint8Array(C.capacity);
    for(const k of ['bossDX','bossDZ','bossX2','bossZ2'])u[k]=new Float32Array(C.capacity);
  }
  configure(i){const s=this.sim,u=s.units;u.bossKind[i]=u.boss[i]?Math.min(4,Math.max(1,Math.ceil(s.wave/5))):0;u.bossStage[i]=u.bossTargets[i]=0;u.bossDX[i]=u.bossDZ[i]=u.bossX2[i]=u.bossZ2[i]=0;}
  definition(i){return C.bossPatterns[this.sim.units.bossKind[i]||1];}
  duration(i){return this.sim.units.bossStage[i]?this.definition(i).follow:this.definition(i).windup;}
  count(i,preview=false){const u=this.sim.units;return u.bossKind[i]===2?(preview?3-u.bossStage[i]:1):u.bossKind[i]===3?Math.max(1,u.bossTargets[i]):u.bossKind[i]===4?5:1;}
  x(i,n=0){const u=this.sim.units,d=this.definition(i),kind=u.bossKind[i];
    if(kind===2)return u.castX[i]+u.bossDX[i]*(u.bossStage[i]+n)*d.spacing;
    if(kind===3&&n)return u.bossX2[i];
    if(kind===4&&n){if(u.bossStage[i])return u.castX[i]+(n<=2?1:-1)*d.spacing/Math.SQRT2;return u.castX[i]+(n===1?d.spacing:n===2?-d.spacing:0);}
    return u.castX[i];
  }
  z(i,n=0){const u=this.sim.units,d=this.definition(i),kind=u.bossKind[i];
    if(kind===2)return u.castZ[i]+u.bossDZ[i]*(u.bossStage[i]+n)*d.spacing;
    if(kind===3&&n)return u.bossZ2[i];
    if(kind===4&&n){if(u.bossStage[i])return u.castZ[i]+(n%2?1:-1)*d.spacing/Math.SQRT2;return u.castZ[i]+(n===3?d.spacing:n===4?-d.spacing:0);}
    return u.castZ[i];
  }
  start(i,x,z,target=0){const s=this.sim,u=s.units;if(!u.active[i]||!u.boss[i]||u.cast[i]>0||u.specialCooldown[i]>0)return false;
    const d=this.definition(i);u.bossStage[i]=0;u.bossTargets[i]=1;u.castTarget[i]=target;u.castX[i]=x;u.castZ[i]=z;
    const dx=x-u.x[i],dz=z-u.z[i],len=Math.hypot(dx,dz);u.bossDX[i]=len?dx/len:0;u.bossDZ[i]=len?dz/len:1;
    if(u.bossKind[i]===3){u.bossTargets[i]=2;u.bossX2[i]=Math.max(0,Math.min(C.size-1,x+u.bossDZ[i]*d.spacing));u.bossZ2[i]=Math.max(0,Math.min(C.size-1,z-u.bossDX[i]*d.spacing));let second=null,best=d.range*d.range;for(const b of s.buildings){if(b.hp<=0||b.id===target||!C.fusion.branches[b.type])continue;const p=s.center(b),dist=(p.x-x)**2+(p.z-z)**2;if(dist>0&&dist<best){second=b;best=dist;}}
      if(second){const p=s.center(second);u.bossX2[i]=p.x;u.bossZ2[i]=p.z;u.bossTargets[i]=2;}
    }
    u.cast[i]=d.windup;return true;
  }
  interrupt(i){const u=this.sim.units;if(!u.boss[i]||u.cast[i]<=0)return;u.cast[i]=0;u.castTarget[i]=0;u.bossStage[i]=0;u.specialCooldown[i]=this.definition(i).cooldown;}
  contains(i,x,z){const d=this.definition(i);for(let n=0;n<this.count(i);n++)if(Math.hypot(x-this.x(i,n),z-this.z(i,n))<=d.radius)return true;return false;}
  hit(i){const s=this.sim,d=this.definition(i),count=this.count(i);
    for(const a of s.infantry.soldiers)if(a.barracksId&&a.hp>0&&this.contains(i,a.x,a.z))s.infantry.hurt(a,d.damage);
    if(s.hero&&this.contains(i,s.hero.x,s.hero.z))s.hero.hurt(d.damage);
    for(const b of s.buildings)if(b.hp>0)for(let n=0;n<count;n++)if(s.buildingDistanceSquared(b,this.x(i,n),this.z(i,n))<=d.radius*d.radius){s.damageBuilding(b,d.damage);break;}
    for(let n=0;n<count;n++)if(s.events.length<140)s.events.push({type:'slam',x:this.x(i,n),z:this.z(i,n),radius:d.radius});
  }
  tick(i,dt){const s=this.sim,u=s.units;u.specialCooldown[i]=Math.max(0,u.specialCooldown[i]-dt);if(u.cast[i]<=0)return false;
    u.attacking[i]=1;u.cast[i]=Math.max(0,u.cast[i]-dt);if(u.cast[i]>1e-6)return true;
    u.cast[i]=0;this.hit(i);u.lastAttack[i]=s.time;const d=this.definition(i);
    if(u.bossStage[i]+1<d.beats){u.bossStage[i]++;u.cast[i]=d.follow;}else{u.bossStage[i]=0;u.specialCooldown[i]=d.cooldown;u.attack[i]=C.monster.attackInterval;}
    return true;
  }
}
