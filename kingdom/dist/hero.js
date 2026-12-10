import {CONFIG as C} from './config.js';
import {WALK_DIRS,walkable,fillWalkField,clearWalkSegment} from './walk-field.js';
const H=C.hero,N=C.size,cell=(x,z)=>Math.round(z)*N+Math.round(x);
const HERO_SKILLS=['q','w','e','r'];
export const HERO_IDS=Object.keys(C.heroRoster);
const HERO_CONFIGS=Object.fromEntries(HERO_IDS.map(id=>[id,{...H,...C.heroRoster[id]}]));
export function validateHeroSave(value){if(!value||!Number.isInteger(value.stacks)||value.stacks<0||value.stacks>H.maxStacks||value.autoSkills!==undefined&&typeof value.autoSkills!=='boolean')throw Error('영웅 성장 저장 오류');if(value.selected!==undefined&&!HERO_IDS.includes(value.selected))throw Error('영웅 선택 저장 오류');}
export function witherFactor(units,i,kind){if(units.wither[i]<=0)return 1;const progress=.35+.65*(1-units.wither[i]/H.w.duration),strength=units.boss[i]?H.w.bossStrength:1;return 1-(1-H.w[kind])*progress*strength;}
export class Hero {
  constructor(sim,{stacks=0,enabled=true,autoSkills=true,selected='guardian'}={}){
    this.id=selected;const H=this.config;this.wTime=0;this.eTime=0;this.comboTarget=-1;this.comboGeneration=0;this.comboHits=0;this.lastShot=-1e6;this.shotX=0;this.shotZ=0;
    this.autoSkills=autoSkills;this.autoTimer=0;this.zoneCandidates=new Int32Array(H.auto.zoneCandidates);
    this.sim=sim;this.enabled=enabled;this.stacks=stacks;this.hp=0;this.maxHp=H.hp;this.x=12;this.z=10;this.goalX=12;this.goalZ=10;this.facing=0;this.moving=false;this.marching=false;this.blocked=false;
    this.target=-1;this.targetGeneration=0;this.attack=0;this.windup=0;this.qReady=0;this.rTime=0;this.revive=0;this.lastAttack=-1e6;this.lastHit=-1e6;this.deathAt=-1e6;this.lastEmpowered=-1e6;this.lastStackAt=-1e6;this.lastStackGain=0;this.wTarget=-1;this.wGeneration=0;
    this.cooldowns={q:0,w:0,e:0,r:0};this.zone={remaining:0,x:0,z:0};this.field=new Int16Array(N*N).fill(-1);this.scratch=new Int16Array(N*N);this.queue=new Int16Array(N*N);this.revision=-1;this.fieldBuilds=0;this.pathUntil=0;this.blockIds=new Int32Array(H.blockCount).fill(-1);this.blockGenerations=new Uint32Array(H.blockCount);
    // Bounded presentation snapshots: never retain a live target slot for an old impact.
    this.attackFacing=0;this.attackWindup=H.windup;this.lastImpact=-1e6;this.lastProc=-1e6;this.procX=0;this.procZ=0;
    this.skillCasts=Object.fromEntries(HERO_SKILLS.map(key=>[key,{at:-1e6,serial:0,x:0,z:0,endX:0,endZ:0,facing:0,target:-1,generation:0,wall:false,count:0,points:new Float32Array(10)}]));
    if(enabled)this.respawn();
  }
  get config(){return HERO_CONFIGS[this.id];}
  get skillKeys(){return HERO_SKILLS;}
  skillTarget(key){return this.id==='guardian'?(key==='w'?'enemy':key==='e'?'point':'self'):this.id==='ranger'&&key==='e'?'enemy':'self';}
  skillRemaining(key){return key==='q'?this.qReady:key==='r'?this.rTime:key==='w'?this.wTime:key==='e'?this.eTime:0;}
  recordCast(key,p={}){const v=this.skillCasts[key],u=this.sim.units,i=this.skillTarget(key)==='enemy'?p.target:key==='q'&&this.targetValid()?this.target:-1;v.at=this.sim.time;v.serial++;v.x=this.x;v.z=this.z;v.endX=i>=0?u.x[i]:p.x??this.x;v.endZ=i>=0?u.z[i]:p.z??this.z;v.facing=i>=0||this.skillTarget(key)==='point'?Math.atan2(v.endX-this.x,v.endZ-this.z):this.facing;v.target=i;v.generation=i>=0?u.generation[i]:0;v.wall=false;v.count=0;return v;}
  resetPresentation(){this.lastAttack=this.lastImpact=this.lastProc=this.lastShot=this.lastEmpowered=-1e6;for(const key of HERO_SKILLS)this.skillCasts[key].at=-1e6;}
  home(){const k=this.sim.keep;if(!k||k.hp<=0)return -1;const size=C.buildings.keep.size,frontX=k.x+size-1,frontZ=k.z+size;let best=-1,distance=Infinity;
    // The fixed camera looks from +X/+Z: prefer the foreground edge, clear of the keep roof.
    for(let z=k.z-1;z<=k.z+size;z++)for(let x=k.x-1;x<=k.x+size;x++){if((x<k.x||x>=k.x+size)&&(z<k.z||z>=k.z+size))continue;if(x>=k.x&&x<k.x+size&&z>=k.z&&z<k.z+size)continue;const d=(x-frontX)**2+(z-frontZ)**2;if(walkable(this.sim,x,z)&&d<distance){best=z*N+x;distance=d;}}
    return best;
  }
  respawn(){const H=this.config;const i=this.home();if(i<0){this.blocked=true;return false;}this.x=this.goalX=i%N;this.z=this.goalZ=Math.floor(i/N);this.hp=this.maxHp=H.hp;this.resetPresentation();this.comboTarget=-1;this.comboHits=0;this.revive=0;this.rTime=0;this.wTime=0;this.eTime=0;this.qReady=0;this.moving=this.marching=this.blocked=false;this.target=-1;this.windup=0;this.attack=0;this.revision=-1;this.ensureField();return true;}
  ensureField(){if(this.revision===this.sim.occupancyRevision)return;fillWalkField(this.sim,this.field,this.queue,this.goalX,this.goalZ);this.revision=this.sim.occupancyRevision;this.fieldBuilds++;}
  moveError(x,z){if(!this.enabled||this.hp<=0)return '영웅이 부활 중입니다';if(!['preparation','battle'].includes(this.sim.state))return '결과를 확인한 뒤 이동하세요';if(!walkable(this.sim,x,z))return '영웅은 빈 땅으로 이동할 수 있어요';fillWalkField(this.sim,this.scratch,this.queue,x,z);return this.scratch[cell(this.x,this.z)]<0?'벽으로 막혀 갈 수 없는 곳이에요':null;}
  moveTo(x,z){const error=this.moveError(x,z);if(error)return {error};if(this.id==='duelist')this.wTime=0;this.goalX=x;this.goalZ=z;this.field.set(this.scratch);this.fieldBuilds++;this.revision=this.sim.occupancyRevision;this.marching=true;this.target=-1;this.windup=0;this.lastAttack=-1e6;this.blockIds.fill(-1);this.pathUntil=this.sim.time+3;return {};}
  step(x,z,dt){const H=this.config;const dx=x-this.x,dz=z-this.z,d=Math.hypot(dx,dz);if(d<.025)return true;const step=Math.min(d,H.speed*(this.rTime>0?H.r.moveSpeed??1:1)*dt),nx=this.x+dx/d*step,nz=this.z+dz/d*step;if(!clearWalkSegment(this.sim,this.x,this.z,nx,nz)){this.blocked=true;return false;}this.x=nx;this.z=nz;this.facing=Math.atan2(dx,dz);this.moving=true;return step>=d-.025;}
  route(dt){const i=cell(this.x,this.z),distance=this.field[i];if(distance<0){this.blocked=true;return;}const x=i%N,z=Math.floor(i/N);let next=i;for(const [dx,dz] of WALK_DIRS){const nx=x+dx,nz=z+dz,j=nz*N+nx;if(walkable(this.sim,nx,nz)&&this.field[j]>=0&&this.field[j]<this.field[next])next=j;}
    const straight=(next%N===x&&Math.abs(this.x-x)<.03)||(Math.floor(next/N)===z&&Math.abs(this.z-z)<.03),centered=Math.abs(this.x-x)<.03&&Math.abs(this.z-z)<.03,goal=straight||centered?next:i;
    if(this.step(goal%N,Math.floor(goal/N),dt)&&distance===0)this.marching=false;
  }
  skillError(key,p={}){const H=this.config;if(!this.skillKeys.includes(key))return '이 영웅에게 없는 스킬입니다';if(!this.enabled||this.hp<=0)return '영웅이 부활 중입니다';if(this.sim.state!=='battle')return '영웅 스킬은 전투 중에 사용할 수 있어요';if(this.cooldowns[key]>1e-6)return '스킬이 아직 준비 중이에요';if(this.skillRemaining(key)>0)return '이미 스킬 효과가 적용 중입니다';if(this.id!=='guardian'&&key==='q'&&(!this.targetValid()||Math.hypot(this.sim.units.x[this.target]-this.x,this.sim.units.z[this.target]-this.z)>this.reach()))return '공격 거리 안에 적이 필요해요';
    if(this.skillTarget(key)==='enemy'){const u=this.sim.units,i=p.target;if(!Number.isInteger(i)||i<0||i>=C.capacity||!u.active[i]||u.generation[i]!==p.generation)return '살아 있는 적을 선택해 주세요';if(Math.hypot(u.x[i]-this.x,u.z[i]-this.z)>H[key].range)return '적이 '+key.toUpperCase()+' 사거리 밖에 있어요';if(this.id==='ranger'&&!clearWalkSegment(this.sim,this.x,this.z,u.x[i],u.z[i]))return '벽 너머의 적에게는 사용할 수 없어요';}
    if(this.skillTarget(key)==='point'){if(!Number.isFinite(p.x)||!Number.isFinite(p.z)||p.x<0||p.z<0||p.x>=N||p.z>=N)return '지도 안을 선택해 주세요';if(Math.hypot(p.x-this.x,p.z-this.z)>H[key].range)return 'E 사거리 안의 지점을 선택하세요';}return null;
  }
  cast(key,p={}){if(this.id!=='guardian')return this.castSpecial(key,p);const error=this.skillError(key,p);if(error)return {error};const s=this.sim,u=s.units;this.cooldowns[key]=H[key].cooldown;this.recordCast(key,p);
    if(key==='q'){this.qReady=H.q.duration;this.attack=0;}
    if(key==='w'){u.wither[p.target]=H.w.duration;this.wTarget=p.target;this.wGeneration=p.generation;}
    if(key==='e'){this.zone.x=p.x;this.zone.z=p.z;this.zone.remaining=H.e.duration;s.indexUnits();s.nearby(p.x,p.z,H.e.radius,i=>s.damageUnit(i,H.e.impact));}
    if(key==='r'){this.rTime=H.r.duration;this.maxHp=H.hp+H.r.health;this.hp+=H.r.health;}
    return {};
  }
  targetAt(x,z){const s=this.sim,u=s.units;let target=-1,best=1.3**2;s.indexUnits();s.nearby(x,z,1.3,i=>{const d=(u.x[i]-x)**2+(u.z[i]-z)**2;if(d<best){best=d;target=i;}});return {target,generation:target>=0?u.generation[target]:0};}
  attackOrder(p){const H=this.config;const u=this.sim.units,i=p.target;if(!this.enabled||this.hp<=0||this.sim.state!=='battle')return {error:'전투 중 살아 있는 영웅에게 명령하세요'};if(!Number.isInteger(i)||i<0||i>=C.capacity||!u.active[i]||u.generation[i]!==p.generation)return {error:'대상이 사라졌어요'};if(Math.hypot(u.x[i]-this.x,u.z[i]-this.z)>H.leash||!clearWalkSegment(this.sim,this.x,this.z,u.x[i],u.z[i]))return {error:'영웅을 적 가까이 이동시킨 뒤 선택하세요'};if(this.id==='duelist')this.wTime=0;this.goalX=Math.round(this.x);this.goalZ=Math.round(this.z);this.revision=-1;this.target=i;this.targetGeneration=p.generation;this.marching=false;this.windup=0;return {};}
  damageMultiplier(x,z){return this.enabled&&this.zone.remaining>0&&Math.hypot(x-this.zone.x,z-this.zone.z)<=H.e.radius?1+H.e.vulnerability:1;}
  reach(){const H=this.config;return H.reach+(this.rTime>0?H.r.reachBonus??0:0);}
  targetValid(){const H=this.config;const s=this.sim,u=s.units,i=this.target;return i>=0&&u.active[i]&&u.generation[i]===this.targetGeneration&&Math.hypot(u.x[i]-this.goalX,u.z[i]-this.goalZ)<=H.leash&&clearWalkSegment(s,this.x,this.z,u.x[i],u.z[i]);}
  acquire(){const H=this.config;const s=this.sim,u=s.units;let target=-1,best=Infinity;s.nearby(this.x,this.z,H.leash,i=>{if(Math.hypot(u.x[i]-this.goalX,u.z[i]-this.goalZ)>H.leash||!clearWalkSegment(s,this.x,this.z,u.x[i],u.z[i]))return;const d=(u.x[i]-this.x)**2+(u.z[i]-this.z)**2,score=this.id==='ranger'?d-(u.boss[i]?300:u.siege[i]?200:u.ranged[i]?100:0):this.qReady>0?u.hp[i]+d*.01:d;if(score<best){best=score;target=i;}});this.target=target;this.targetGeneration=target>=0?u.generation[target]:0;}
  endR(){this.rTime=0;if(this.id!=='guardian')return;this.maxHp=H.hp;if(this.hp>0)this.hp=Math.max(1,Math.min(H.hp,this.hp-H.r.health));}
  setAutoSkills(enabled){if(typeof enabled!=='boolean')return {error:'자동 스킬 설정 오류'};this.autoSkills=enabled;this.autoTimer=0;return {};}
  autoCast(dt){
    if(!this.autoSkills||this.marching||this.hp<=0||this.sim.state!=='battle')return;
    if(this.id!=='guardian'){this.autoSpecial(dt);return;}
    this.autoTimer-=dt;if(this.autoTimer>0)return;this.autoTimer=H.auto.interval;
    const s=this.sim,u=s.units,reach=this.reach();let close=0,boss=-1,special=-1,specialScore=-Infinity,qTarget=-1,qHp=Infinity,candidates=0;
    s.nearby(this.x,this.z,H.e.range,i=>{const d=Math.hypot(u.x[i]-this.x,u.z[i]-this.z);
      if(d<=H.r.radius)close++;
      if(d<=H.leash){const score=(u.boss[i]?3:u.siege[i]?2:u.ranged[i]?1:0)*100-d;if((u.boss[i]||u.siege[i]||u.ranged[i])&&score>specialScore){special=i;specialScore=score;}if(u.boss[i])boss=i;}
      if(d<=reach&&u.hp[i]<qHp&&u.hp[i]<=(H.damage+H.q.bonus+this.stacks)*this.damageMultiplier(u.x[i],u.z[i])&&clearWalkSegment(s,this.x,this.z,u.x[i],u.z[i])){qTarget=i;qHp=u.hp[i];}
      if(candidates<H.auto.zoneCandidates)this.zoneCandidates[candidates++]=i;
    });
    if(!this.skillError('r')&&(close>=H.auto.surrounded||close>0&&this.hp/this.maxHp<=H.auto.lowHealth||boss>=0&&Math.hypot(u.x[boss]-this.x,u.z[boss]-this.z)<=reach))this.cast('r');
    if(!this.skillError('q')){if(qTarget>=0&&this.windup===0){this.target=qTarget;this.targetGeneration=u.generation[qTarget];this.cast('q');}else if(this.targetValid()&&Math.hypot(u.x[this.target]-this.x,u.z[this.target]-this.z)<=this.reach()&&(u.boss[this.target]||u.hp[this.target]<=(H.damage+H.q.bonus+this.stacks)*this.damageMultiplier(u.x[this.target],u.z[this.target])))this.cast('q');}
    const wi=special>=0?special:this.targetValid()?this.target:-1;
    if(wi>=0&&!this.skillError('w',{target:wi,generation:u.generation[wi]}))this.cast('w',{target:wi,generation:u.generation[wi]});
    if(this.cooldowns.e<=0){let best=-1,bestCount=0;
      for(let j=0;j<candidates;j++){const i=this.zoneCandidates[j];if(!u.active[i])continue;let count=0;s.nearby(u.x[i],u.z[i],H.e.radius,()=>count++);if(count>bestCount){best=i;bestCount=count;}}
      if(boss>=0&&bestCount<H.auto.cluster)best=boss;
      const reserveQ=this.qReady>0&&this.targetValid()&&u.hp[this.target]<=(H.damage+H.q.bonus+this.stacks)*this.damageMultiplier(u.x[this.target],u.z[this.target]);
      if(!reserveQ&&best>=0&&(bestCount>=H.auto.cluster||best===boss))this.cast('e',{x:u.x[best],z:u.z[best]});
    }
  }
  autoSpecial(dt){
    this.autoTimer-=dt;if(this.autoTimer>0)return;const H=this.config;this.autoTimer=H.auto.interval;
    if(this.id==='duelist'&&this.wTime>0)return;
    if(this.id==='duelist'&&this.hp/this.maxHp<=H.auto.lowHealth&&!this.skillError('w')){this.castSpecial('w');return;}
    if(!this.targetValid())return;const u=this.sim.units,i=this.target,d=Math.hypot(u.x[i]-this.x,u.z[i]-this.z);if(d>this.reach())return;
    let close=0;this.sim.nearby(this.x,this.z,H.reach,()=>close++);
    if((u.boss[i]||u.siege[i]||close>=H.auto.cluster||this.hp/this.maxHp<=H.auto.lowHealth)&&!this.skillError('r'))this.castSpecial('r');
    const buff=this.id==='duelist'?'e':'w';if(!this.skillError(buff))this.castSpecial(buff);
    // Push only a nearby threat; do not waste the ranger's defensive shot on distant enemies.
    if(this.id==='ranger'&&d<=2){const p={target:i,generation:u.generation[i]};if(!this.skillError('e',p))this.castSpecial('e',p);}
    if(!this.skillError('q'))this.castSpecial('q');
  }
  tick(dt){const H=this.config;if(!this.enabled)return;const s=this.sim,u=s.units;
    for(const k of HERO_SKILLS)this.cooldowns[k]=Math.max(0,this.cooldowns[k]-dt*(k==='q'&&this.rTime>0?H.r.qRecovery:1));
    this.qReady=Math.max(0,this.qReady-dt);this.attack=Math.max(0,this.attack-dt);this.moving=false;this.blocked=false;this.blockIds.fill(-1);
    const channel=this.id==='duelist'&&this.wTime>0&&this.hp>0;
    if(channel&&s.state==='battle')this.hp=Math.min(this.maxHp,this.hp+H.w.healPerSecond*Math.min(dt,this.wTime));
    this.wTime=Math.max(0,this.wTime-dt);this.eTime=Math.max(0,this.eTime-dt);
    if(this.zone.remaining>0){const elapsed=Math.min(dt,this.zone.remaining);if(s.state==='battle')s.nearby(this.zone.x,this.zone.z,H.e.radius,i=>s.damageUnit(i,H.e.dps*elapsed));this.zone.remaining=Math.max(0,this.zone.remaining-dt);}
    if(this.rTime>0){const elapsed=Math.min(dt,this.rTime);if(this.id==='guardian'&&s.state==='battle')s.nearby(this.x,this.z,H.r.radius,i=>s.damageUnit(i,H.r.dps*elapsed));this.rTime=Math.max(0,this.rTime-dt);if(this.rTime===0)this.endR();}
    if(this.hp<=0){this.revive=Math.max(0,this.revive-dt);if(this.revive<=0)this.respawn();return;}
    if(channel){this.windup=0;return;}
    this.ensureField();if(s.state!=='battle'||this.marching){this.target=-1;this.windup=0;this.route(dt);return;}
    if(!this.targetValid()){if(this.windup>0)this.lastAttack=-1e6;this.target=-1;this.windup=0;}if(this.target<0)this.acquire();
    this.autoCast(dt);if(!this.targetValid()){this.target=-1;this.windup=0;this.acquire();}
    if(this.id==='duelist'&&this.wTime>0)return;
    if(this.target>=0){const i=this.target,d=Math.hypot(u.x[i]-this.x,u.z[i]-this.z);this.facing=Math.atan2(u.x[i]-this.x,u.z[i]-this.z);
      if(d>this.reach()){if(this.windup>0)this.lastAttack=-1e6;this.windup=0;this.step(u.x[i],u.z[i],dt);}
      else if(this.windup>0){this.windup=Math.max(0,this.windup-dt);if(this.windup===0){this.hit(i);}}
      else if(this.attack<=0){const speed=this.rTime>0?H.r.attackSpeed??1:1;this.attack=H.interval/speed;this.windup=this.attackWindup=H.windup/speed;this.attackFacing=this.facing;this.lastAttack=s.time;}
    }else this.route(dt);
    if(!this.marching&&H.blockCount>0){let count=0;s.nearby(this.x,this.z,this.reach(),i=>{if(count>=H.blockCount||u.boss[i]||u.siege[i]||u.ranged[i]||!clearWalkSegment(s,this.x,this.z,u.x[i],u.z[i]))return;const slot=s.infantry.owner[i],soldier=s.infantry.soldiers[slot];if(soldier?.hp>0&&soldier.target===i&&soldier.targetGeneration===u.generation[i])return;this.blockIds[count]=i;this.blockGenerations[count++]=u.generation[i];});}
  }
  hit(i){
    const s=this.sim,u=s.units,H=this.config;
    this.lastImpact=s.time;this.impactX=u.x[i];this.impactZ=u.z[i];
    if(this.id==='ranger'){
      if(this.comboTarget!==i||this.comboGeneration!==u.generation[i]){this.comboTarget=i;this.comboGeneration=u.generation[i];this.comboHits=0;}
      this.comboHits++;const proc=this.comboHits>=(this.wTime>0?H.w.hits:H.passive.hits);
      s.damageUnit(i,H.damage+(this.rTime>0?H.r.bonus:0)+(proc?Math.min(H.passive.maxBonus,H.passive.flat+u.maxHp[i]*H.passive.healthFraction)*(this.wTime>0?H.w.bonusMultiplier:1):0),0,this.x,this.z);
      this.recordShot(i);if(proc){this.comboHits=0;this.lastEmpowered=this.lastProc=s.time;this.procX=u.x[i];this.procZ=u.z[i];}return;
    }
    if(this.id==='duelist'){s.damageUnit(i,H.damage+(this.eTime>0?H.e.bonus:0),0,this.x,this.z);return;}
    const q=this.qReady>0,before=u.hp[i],elite=u.boss[i]||u.siege[i]||u.ranged[i]||u.role[i];s.damageUnit(i,H.damage+(q?H.q.bonus+this.stacks:0),0,this.x,this.z);const actual=Math.min(before,Math.max(0,before-u.hp[i]));this.hp=Math.min(this.maxHp,this.hp+actual*H.lifesteal);
    if(q){this.qReady=0;this.lastEmpowered=s.time;this.impactX=u.x[i];this.impactZ=u.z[i];if(!u.active[i]){const gain=u.role[i]===5?0:elite?H.q.eliteStacks:H.q.normalStacks;this.lastStackGain=Math.min(gain,H.maxStacks-this.stacks);this.stacks+=this.lastStackGain;this.lastStackAt=s.time;}}
  }
  recordShot(i){this.lastShot=this.sim.time;this.shotStartX=this.x;this.shotStartZ=this.z;this.shotX=this.sim.units.x[i];this.shotZ=this.sim.units.z[i];}
  castSpecial(key,p={}){
    const error=this.skillError(key,p);if(error)return {error};const s=this.sim,u=s.units,H=this.config,i=this.target;
    this.cooldowns[key]=H[key].cooldown;const visual=this.recordCast(key,p);
    if(this.id==='duelist')this.wTime=0;
    if(key==='w'){this.wTime=H.w.duration;if(this.id==='duelist'){this.marching=false;this.windup=0;this.lastAttack=-1e6;}return {};}
    if(key==='r'){this.rTime=H.r.duration;this.attack=0;return {};}
    if(key==='e'&&this.id==='duelist'){this.eTime=H.e.duration;return {};}
    if(key==='e'){this.pushShot(p.target);return {};}
    this.lastEmpowered=s.time;this.impactX=this.x;this.impactZ=this.z;
    if(this.id==='duelist'){
      // Damage the selected target first, then bounded nearby targets through the same damage path.
      let count=1;visual.points[0]=u.x[i];visual.points[1]=u.z[i];s.damageUnit(i,H.q.damage,0,this.x,this.z);
      s.nearby(this.x,this.z,H.q.radius,j=>{if(j===i||count>=H.q.maxTargets||!clearWalkSegment(s,this.x,this.z,u.x[j],u.z[j]))return;visual.points[count*2]=u.x[j];visual.points[count*2+1]=u.z[j];s.damageUnit(j,H.q.damage,0,this.x,this.z);count++;});visual.count=count;
    }else{
      const dx=this.x-u.x[i],dz=this.z-u.z[i],length=Math.hypot(dx,dz),nx=length>.001?dx/length:-Math.sin(this.facing),nz=length>.001?dz/length:-Math.cos(this.facing);
      const x=this.x,z=this.z;for(let d=.1;d<=H.q.distance+.001;d+=.1){const px=x+nx*d,pz=z+nz*d;if(!clearWalkSegment(s,this.x,this.z,px,pz))break;this.x=px;this.z=pz;}
      this.goalX=Math.round(this.x);this.goalZ=Math.round(this.z);this.revision=-1;this.facing=Math.atan2(u.x[i]-this.x,u.z[i]-this.z);this.recordShot(i);s.damageUnit(i,H.q.damage,0,this.x,this.z);
      visual.endX=this.x;visual.endZ=this.z;
      this.impactX=u.x[i];this.impactZ=u.z[i];
    }
    return {};
  }
  pushShot(i){
    const s=this.sim,u=s.units,E=this.config.e;this.recordShot(i);s.damageUnit(i,E.damage,0,this.x,this.z);if(!u.active[i])return;
    if(u.boss[i]){if(u.slow[i]<=0||E.bossSlow<=u.slowFactor[i]){u.slow[i]=Math.max(u.slow[i],E.bossSlowDuration);u.slowFactor[i]=E.bossSlow;}return;}
    const x=u.x[i],z=u.z[i],dx=x-this.x,dz=z-this.z,length=Math.hypot(dx,dz),nx=length>.001?dx/length:Math.sin(this.facing),nz=length>.001?dz/length:Math.cos(this.facing);let wall=false;
    for(let d=.1;d<=E.distance+.001;d+=.1){const px=x+nx*d,pz=z+nz*d;if(!clearWalkSegment(s,u.x[i],u.z[i],px,pz)){const cx=Math.round(px),cz=Math.round(pz);wall=cx>=0&&cz>=0&&cx<N&&cz<N&&s.occupancy[cz*N+cx]!==0;break;}u.x[i]=px;u.z[i]=pz;}
    this.skillCasts.e.endX=u.x[i];this.skillCasts.e.endZ=u.z[i];this.skillCasts.e.wall=wall;
    if(wall){s.damageUnit(i,E.wallDamage);if(u.active[i]){u.stun[i]=Math.max(u.stun[i],E.stun);u.cast[i]=0;u.castTarget[i]=0;u.attacking[i]=0;}}
    this.lastEmpowered=s.time;this.impactX=u.x[i];this.impactZ=u.z[i];s.indexUnits();
  }
  blocks(i){const H=this.config;const u=this.sim.units;if(!this.enabled||this.hp<=0||this.marching)return false;for(let j=0;j<H.blockCount;j++)if(this.blockIds[j]===i&&this.blockGenerations[j]===u.generation[i]&&Math.hypot(u.x[i]-this.x,u.z[i]-this.z)<=this.reach()){u.attacking[i]=1;u.facing[i]=Math.atan2(this.x-u.x[i],this.z-u.z[i]);return true;}return false;}
  hurt(damage){const H=this.config;if(!this.enabled||this.hp<=0||!Number.isFinite(damage)||damage<=0)return;this.hp=Math.max(0,this.hp-damage*(this.id==='duelist'&&this.wTime>0?1-H.w.damageReduction:this.id==='guardian'&&this.rTime>0?1-H.r.damageReduction:1));this.lastHit=this.sim.time;if(this.hp===0){this.deathAt=this.sim.time;this.revive=H.reviveSeconds;this.rTime=0;this.wTime=0;this.eTime=0;this.comboHits=0;this.maxHp=H.hp;this.qReady=0;this.windup=0;this.target=-1;this.blockIds.fill(-1);}}
  receiveAttacks(){if(!this.enabled||this.hp<=0)return;const s=this.sim,u=s.units;s.nearby(this.x,this.z,H.reach,i=>{if(this.hp<=0||u.attack[i]>0||u.cast[i]>0||u.stun[i]>0||!clearWalkSegment(s,this.x,this.z,u.x[i],u.z[i]))return;const a=s.infantry.soldiers[s.infantry.owner[i]];if(a?.hp>0&&a.target===i&&a.targetGeneration===u.generation[i]&&Math.hypot(a.x-u.x[i],a.z-u.z[i])<=C.infantry.reach)return;this.hurt(C.monster.damage*(u.boss[i]?7:u.siege[i]?C.siegeMonster.damageMultiplier:1));u.attack[i]=u.siege[i]?C.siegeMonster.attackInterval:C.monster.attackInterval;u.lastAttack[i]=s.time;u.attacking[i]=1;u.facing[i]=Math.atan2(this.x-u.x[i],this.z-u.z[i]);});}
  preparation(){this.resetPresentation();if(this.rTime>0)this.endR();this.zone.remaining=0;this.wTime=0;this.eTime=0;this.comboHits=0;this.qReady=0;this.target=-1;this.windup=0;this.blockIds.fill(-1);if(this.hp>0)this.hp=this.maxHp;}
  occupies(x,z){return this.enabled&&this.hp>0&&Math.round(this.x)===x&&Math.round(this.z)===z;}
}
