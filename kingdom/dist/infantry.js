import {CONFIG as C} from './config.js';
const N=C.size,K=C.infantry,DIRS=[[1,0],[-1,0],[0,1],[0,-1]];
const cell=(x,z)=>Math.round(z)*N+Math.round(x);
export class Infantry {
  constructor(sim){
    this.sim=sim;this.revision=-1;this.rallyX=-1;this.rallyZ=-1;this.pathUntil=0;this.fieldBuilds=0;
    this.field=new Int16Array(N*N);this.scratch=new Int16Array(N*N);this.queue=new Int16Array(N*N);
    this.owner=new Int16Array(C.capacity).fill(-1);this.enemyGeneration=new Uint32Array(C.capacity);
    this.squads=new Map();this.soldiers=Array.from({length:K.capacity},(_,slot)=>({slot,barracksId:0,generation:0,hp:0,maxHp:K.hp,x:0,z:0,facing:0,moving:false,marching:true,blocked:false,target:-1,targetGeneration:0,cooldown:0,windup:0,lastAttack:-1e6,lastHit:-1e6,deathAt:-1e6}));
    this.normalizeRally();this.ensureField();this.sync();
  }
  empty(x,z){return Number.isInteger(x)&&Number.isInteger(z)&&x>=0&&z>=0&&x<N&&z<N&&!this.sim.occupancy[z*N+x];}
  normalizeRally(){const r=this.sim.rally;let x=Math.round(r.x),z=Math.round(r.z);if(!this.empty(x,z)){let best=Infinity;for(let i=0;i<N*N;i++)if(!this.sim.occupancy[i]){const d=(i%N-r.x)**2+(Math.floor(i/N)-r.z)**2;if(d<best){best=d;x=i%N;z=Math.floor(i/N);}}}this.sim.rally={x,z};}
  fill(field,x,z){field.fill(-1);if(!this.empty(x,z))return;let read=0,write=0;const start=z*N+x;field[start]=0;this.queue[write++]=start;
    while(read<write){const i=this.queue[read++],cx=i%N,cz=Math.floor(i/N);for(const [dx,dz] of DIRS){const nx=cx+dx,nz=cz+dz,j=nz*N+nx;if(this.empty(nx,nz)&&field[j]<0){field[j]=field[i]+1;this.queue[write++]=j;}}}
  }
  ensureField(){const s=this.sim,r=s.rally;if(this.revision===s.occupancyRevision&&this.rallyX===r.x&&this.rallyZ===r.z)return;this.fill(this.field,r.x,r.z);this.revision=s.occupancyRevision;this.rallyX=r.x;this.rallyZ=r.z;this.fieldBuilds++;}
  exit(b,field=this.field){let best=-1,cost=Infinity;const size=C.buildings.barracks.size;for(let z=b.z-1;z<=b.z+size;z++)for(let x=b.x-1;x<=b.x+size;x++){
    if(x!==b.x-1&&x!==b.x+size&&z!==b.z-1&&z!==b.z+size)continue;
    // Only side-adjacent exits; diagonal corners cannot be crossed through walls.
    if((x<b.x||x>=b.x+size)&&(z<b.z||z>=b.z+size))continue;
    const i=z*N+x;if(this.empty(x,z)&&field[i]>=0&&field[i]<cost){cost=field[i];best=i;}
  }return best;}
  rallyError(x,z){if(!this.empty(x,z))return '집결지는 지도 안의 빈 땅을 선택해 주세요';this.fill(this.scratch,x,z);let any=false;
    for(const b of this.sim.buildings)if(b.type==='barracks'&&b.hp>0){any=true;if(this.exit(b,this.scratch)<0)return '병영에서 갈 수 없는 곳이에요. 성벽 안쪽이나 열린 길을 선택하세요';}
    for(const a of this.soldiers)if(a.barracksId&&a.hp>0){any=true;if(this.scratch[cell(a.x,a.z)]<0)return '현재 보병이 갈 수 없는 집결지예요';}
    return any?null:'먼저 병영을 건설하거나 복구해 주세요';
  }
  setRally(x,z){if(!['preparation','battle'].includes(this.sim.state))return {error:'전투 결과를 확인한 뒤 명령해 주세요'};const error=this.rallyError(x,z);if(error)return {error};this.sim.rally={x,z};this.sim.version++;this.ensureField();this.pathUntil=this.sim.time+3;for(const a of this.soldiers){this.release(a);a.marching=true;}return {};}
  release(a){if(a.target>=0&&this.owner[a.target]===a.slot)this.owner[a.target]=-1;a.target=-1;a.windup=0;}
  sync(){const sim=this.sim;
    for(const [id] of this.squads)if(sim.buildingLookup.get(id)?.type!=='barracks'){this.squads.delete(id);for(const a of this.soldiers)if(a.barracksId===id){this.release(a);a.barracksId=0;a.hp=0;}}
    for(const b of sim.buildings)if(b.type==='barracks'){
      if(!this.squads.has(b.id)){this.squads.set(b.id,{remaining:K.reinforceSeconds,initialized:false});let left=K.perBarracks;for(const a of this.soldiers)if(!a.barracksId&&left){a.barracksId=b.id;a.hp=0;a.deathAt=-1e6;left--;}}
      const squad=this.squads.get(b.id);if(!squad.initialized&&b.hp>0){const i=this.exit(b);if(i>=0){for(const a of this.soldiers)if(a.barracksId===b.id)this.spawn(a,b,i);squad.initialized=true;}}
      for(const a of this.soldiers)if(a.barracksId===b.id){const max=K.hp*(1+(b.level-1)*K.hpPerLevel);if(max!==a.maxHp){a.hp=a.hp/a.maxHp*max;a.maxHp=max;}}
    }
  }
  spawn(a,b,i){this.release(a);a.generation++;a.maxHp=K.hp*(1+(b.level-1)*K.hpPerLevel);a.hp=a.maxHp;a.x=i%N;a.z=Math.floor(i/N);a.marching=true;a.cooldown=0;a.lastHit=-1e6;a.lastAttack=-1e6;a.deathAt=-1e6;a.blocked=false;}
  clearSegment(x,z,tx,tz){const steps=Math.max(1,Math.ceil(Math.hypot(tx-x,tz-z)/.18));for(let j=0;j<=steps;j++)if(!this.empty(Math.round(x+(tx-x)*j/steps),Math.round(z+(tz-z)*j/steps)))return false;return true;}
  move(a,x,z,dt){const dx=x-a.x,dz=z-a.z,length=Math.hypot(dx,dz);if(length<.025)return true;const step=Math.min(length,K.speed*dt),nx=a.x+dx/length*step,nz=a.z+dz/length*step;
    if(!this.clearSegment(a.x,a.z,nx,nz)){a.blocked=true;return false;}a.x=nx;a.z=nz;a.facing=Math.atan2(dx,dz);a.moving=true;return length<=step+.025;
  }
  route(a,dt){const i=cell(a.x,a.z),distance=this.field[i];if(distance<0){a.blocked=true;return;}let next=i,best=distance;const x=i%N,z=Math.floor(i/N);for(const [dx,dz] of DIRS){const nx=x+dx,nz=z+dz,j=nz*N+nx;if(this.empty(nx,nz)&&this.field[j]>=0&&this.field[j]<best){best=this.field[j];next=j;}}
    // Center on the current cell before turning, avoiding diagonals across corners.
    const centered=Math.abs(a.x-x)<.03&&Math.abs(a.z-z)<.03;
    const straight=next===i||((next%N===x&&Math.abs(a.x-x)<.03)||(Math.floor(next/N)===z&&Math.abs(a.z-z)<.03));
    const goal=centered||straight?next:i,angle=a.slot*2.39996,ox=distance===0?Math.cos(angle)*.33:0,oz=distance===0?Math.sin(angle)*.33:0;
    if(this.move(a,goal%N+ox,Math.floor(goal/N)+oz,dt)&&distance===0)a.marching=false;
  }
  targetValid(a){const u=this.sim.units,i=a.target;return i>=0&&u.active[i]&&u.generation[i]===a.targetGeneration&&this.owner[i]===a.slot&&Math.hypot(u.x[i]-this.sim.rally.x,u.z[i]-this.sim.rally.z)<=C.buildings.barracks.range&&this.clearSegment(a.x,a.z,u.x[i],u.z[i]);}
  acquire(a){const s=this.sim,u=s.units;let best=Infinity,target=-1;s.nearby(a.x,a.z,K.acquire,i=>{if(this.owner[i]>=0&&this.enemyGeneration[i]===u.generation[i]){const other=this.soldiers[this.owner[i]];if(other?.hp>0&&other.target===i)return;}const d=(u.x[i]-a.x)**2+(u.z[i]-a.z)**2;if(d<best&&Math.hypot(u.x[i]-s.rally.x,u.z[i]-s.rally.z)<=C.buildings.barracks.range&&this.clearSegment(a.x,a.z,u.x[i],u.z[i])){best=d;target=i;}});
    if(target>=0){a.target=target;a.targetGeneration=u.generation[target];this.owner[target]=a.slot;this.enemyGeneration[target]=u.generation[target];}
  }
  tick(dt){this.ensureField();this.sync();const s=this.sim,u=s.units;
    for(const [id,squad] of this.squads){const b=s.buildingLookup.get(id);if(!b||b.hp<=0)continue;let dead=null;for(const a of this.soldiers)if(a.barracksId===id&&a.hp<=0&&(!dead||a.deathAt<dead.deathAt))dead=a;
      if(dead&&squad.initialized){squad.remaining=Math.max(0,squad.remaining-dt);if(squad.remaining<=0){const i=this.exit(b);if(i>=0){this.spawn(dead,b,i);squad.remaining=K.reinforceSeconds;}}}else squad.remaining=K.reinforceSeconds;
    }
    for(const a of this.soldiers)if(a.barracksId&&a.hp>0){a.moving=false;a.blocked=false;a.cooldown=Math.max(0,a.cooldown-dt);
      if(s.state!=='battle'||a.marching){this.release(a);this.route(a,dt);continue;}
      if(!this.targetValid(a))this.release(a);if(a.target<0)this.acquire(a);if(a.target<0){this.route(a,dt);continue;}
      const i=a.target,dist=Math.hypot(u.x[i]-a.x,u.z[i]-a.z);a.facing=Math.atan2(u.x[i]-a.x,u.z[i]-a.z);
      if(dist>K.reach){a.windup=0;this.move(a,u.x[i],u.z[i],dt);continue;}
      if(a.windup>0){a.windup=Math.max(0,a.windup-dt);if(a.windup===0){const b=s.buildingLookup.get(a.barracksId);if(b)s.damageUnit(i,s.combatStats(b).damage/K.perBarracks);}}
      else if(a.cooldown<=0){const b=s.buildingLookup.get(a.barracksId);a.cooldown=s.combatStats(b).interval;a.windup=K.windup;a.lastAttack=s.time;}
    }
  }
  blocks(i){const s=this.sim,u=s.units,slot=this.owner[i];if(slot<0||this.enemyGeneration[i]!==u.generation[i]||u.boss[i]||u.siege[i]||u.ranged[i])return false;const a=this.soldiers[slot];if(!a||a.hp<=0||a.marching||a.target!==i||!this.targetValid(a)||Math.hypot(u.x[i]-a.x,u.z[i]-a.z)>K.reach)return false;u.attacking[i]=1;u.facing[i]=Math.atan2(a.x-u.x[i],a.z-u.z[i]);return true;}
  hurt(a,damage){if(a.hp<=0)return;a.hp=Math.max(0,a.hp-damage);a.lastHit=this.sim.time;if(a.hp<=0){a.deathAt=this.sim.time;this.release(a);}}
  receiveAttacks(){const s=this.sim,u=s.units;for(const a of this.soldiers)if(a.barracksId&&a.hp>0){let target=-1,best=Infinity;s.nearby(a.x,a.z,K.reach,i=>{const d=(u.x[i]-a.x)**2+(u.z[i]-a.z)**2;if(u.attack[i]<=0&&u.cast[i]<=0&&d<best&&this.clearSegment(a.x,a.z,u.x[i],u.z[i])){target=i;best=d;}});if(target>=0){const i=target;this.hurt(a,C.monster.damage*(u.boss[i]?7:u.siege[i]?C.siegeMonster.damageMultiplier:1));u.attack[i]=u.siege[i]?C.siegeMonster.attackInterval:C.monster.attackInterval;u.lastAttack[i]=s.time;u.attacking[i]=1;u.facing[i]=Math.atan2(a.x-u.x[i],a.z-u.z[i]);}}}
  blast(x,z,radius,damage){for(const a of this.soldiers)if(a.barracksId&&a.hp>0&&Math.hypot(a.x-x,a.z-z)<=radius)this.hurt(a,damage);}
  preparation(){this.owner.fill(-1);for(const a of this.soldiers){this.release(a);if(a.hp>0)a.hp=a.maxHp;a.marching=true;}}
  status(){let alive=0,total=0,blocked=0;for(const a of this.soldiers)if(a.barracksId){total++;if(a.hp>0)alive++;if(a.blocked)blocked++;}let next=Infinity;for(const [id,squad] of this.squads)if(this.sim.buildingLookup.get(id)?.hp>0&&this.soldiers.some(a=>a.barracksId===id&&a.hp<=0))next=Math.min(next,squad.remaining);return {alive,total,blocked,next};}
}
