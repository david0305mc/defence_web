import { CONFIG as C } from './config.js';
import {EnemyTactics} from './enemy-tactics.js';
import {DamageFeed} from './damage-feedback.js';
import {RetaliationRoutes} from './retaliation-routes.js';
import {planWave} from './wave-spawns.js';
import {Infantry} from './infantry.js';
import {Hero,HERO_IDS,validateHeroSave,witherFactor} from './hero.js';
import {repairCost} from './recovery.js';
import {towerLimit,demolitionRefund,trimTowerExcess} from './tower-limits.js';
import {isFusionTower,rankOf,maxHealth,towerStats,upgradeInvestment} from './tower-growth.js';
const DIRS=[[1,0],[-1,0],[0,1],[0,-1]];
export class MinHeap {
  constructor(){this.nodes=[];}
  push(cell,cost){const a=this.nodes;let i=a.length;const n={cell,cost};a.push(n);while(i){const p=(i-1)>>1;if(a[p].cost<=cost)break;a[i]=a[p];i=p;}a[i]=n;}
  pop(){const a=this.nodes,r=a[0],n=a.pop();if(a.length){let i=0;while(i*2+1<a.length){let c=i*2+1;if(c+1<a.length&&a[c+1].cost<a[c].cost)c++;if(a[c].cost>=n.cost)break;a[i]=a[c];i=c;}a[i]=n;}return r;}
  get size(){return this.nodes.length;}
}
export class Kingdom {
  constructor(save=null,{random=Math.random,heroEnabled=true}={}){
    this.random=random;
    this.damageFeed=new DamageFeed();
    this.occupancyRevision=0;this.retaliationRoutes=new RetaliationRoutes(C.size,C.retaliation);
    this.resources={...C.initialResources};this.buildings=[];this.nextId=1;this.wave=1;this.territory=C.initialTerritory;
    this.state='preparation';this.preparation=C.preparationSeconds;this.running=false;this.time=0;this.spawnTimer=0;this.spawned=0;this.alive=0;this.kills=0;this.waveKills=0;this.result=null;
    this.cooldowns={meteor:0,repair:0};this.events=[];this.occupancy=new Int32Array(C.size*C.size);this.field=new Float32Array(C.size*C.size);this.directions=new Int32Array(C.size*C.size);this.dirty=true;this.version=0;this.savedVersion=0;
    this.units={};for(const k of ['x','z','hp','maxHp','slow','slowFactor','attack','phase','lastHit','lastAttack','facing'])this.units[k]=new Float32Array(C.capacity);
    this.units.siege=new Uint8Array(C.capacity);this.units.attacking=new Uint8Array(C.capacity);this.units.ranged=new Uint8Array(C.capacity);
    for(const k of ['cast','castX','castZ','specialCooldown','scanCooldown','wither','stun'])this.units[k]=new Float32Array(C.capacity);
    this.units.castTarget=new Int32Array(C.capacity);
    this.units.retaliateTarget=new Int32Array(C.capacity);this.units.retaliateUntil=new Float64Array(C.capacity);this.units.retaliateReadyAt=new Float64Array(C.capacity);
    this.stones=Array.from({length:C.enemyProjectileCapacity},()=>({active:false,age:0,target:0,x:0,z:0,fromX:0,fromZ:0}));this.pendingStones=0;
    this.buildingLookup=new Map();
    this.units.active=new Uint8Array(C.capacity);this.units.boss=new Uint8Array(C.capacity);this.units.generation=new Uint32Array(C.capacity);
    this.tactics=new EnemyTactics(this);
    this.free=Array.from({length:C.capacity},(_,i)=>C.capacity-1-i);
    this.bucketSide=Math.ceil(C.size/2);this.head=new Int32Array(this.bucketSide**2).fill(-1);this.next=new Int32Array(C.capacity);
    this.rally={x:12,z:7};this.auto=true;this.campaignComplete=false;this.offlineReward=null;
    if(save)this.restore(save);else this.initialKingdom();this.rebuildOccupancy();this.updateField();this.infantry=new Infantry(this);this.hero=new Hero(this,{stacks:this.heroStacks||0,enabled:heroEnabled,autoSkills:this.heroAutoSkills??true,selected:this.heroSelected||'guardian'});
  }
  initialKingdom(){
    for(const [type,x,z] of [['keep',11,11],['archer',8,8],['archer',16,8],['cannon',16,15],['frost',8,15],['mine',9,16],['lumber',5,12],['quarry',17,12],['barracks',11,7]])this.add(type,x,z);
    for(const x of [8,9,10,14,15,16])this.add('wall',x,6);
    for(const z of [7,8,9,10,11]){this.add('wall',6,z);this.add('wall',18,z);}
    this.version++;
  }
  add(type,x,z,rotation=0){const d=C.buildings[type];const b={id:this.nextId++,type,x,z,rotation,level:1,rank:1,specialization:null,hp:d.hp,maxHp:d.hp,cooldown:this.random()*.6,target:-1,targetGeneration:0};this.buildings.push(b);this.dirty=true;return b;}
  byId(id){return this.buildings.find(b=>b.id===id);}
  cells(b,fn){const s=C.buildings[b.type].size;for(let z=b.z;z<b.z+s;z++)for(let x=b.x;x<b.x+s;x++)fn(x,z);}
  center(b){const s=C.buildings[b.type].size;return {x:b.x+(s-1)/2,z:b.z+(s-1)/2};}
  rebuildOccupancy(){this.occupancyRevision++;this.occupancy.fill(0);this.buildingLookup.clear();for(const b of this.buildings){this.buildingLookup.set(b.id,b);if(b.hp>0)this.cells(b,(x,z)=>this.occupancy[z*C.size+x]=b.id);}this.dirty=true;}
  affordable(cost){return Object.entries(cost).every(([r,v])=>this.resources[r]>=v);}
  pay(cost){if(!this.affordable(cost))return false;for(const [r,v] of Object.entries(cost))this.resources[r]-=v;return true;}
  validate(type,x,z,ignore=0){
    if(this.state!=='preparation')return '전투가 끝나면 건설할 수 있어요';
    const d=C.buildings[type];if(!d)return '알 수 없는 건물입니다';
    const s=d.size;if(!Number.isInteger(x)||!Number.isInteger(z)||x<0||z<0||x+s>C.size||z+s>C.size)return '지도를 벗어났어요';
    if(x<C.entranceBorder||z<C.entranceBorder||x+s>C.size-C.entranceBorder||z+s>C.size-C.entranceBorder)return '적 진입로에는 건설·이동할 수 없어요';
    for(let dz=0;dz<s;dz++)for(let dx=0;dx<s;dx++){
      if(Math.abs(x+dx-12)>this.territory||Math.abs(z+dz-12)>this.territory)return '영토를 확장하면 지을 수 있어요';
      if(this.hero?.occupies(x+dx,z+dz))return '영웅이 서 있는 자리예요. 먼저 이동해 주세요';
      if(this.infantry?.soldiers.some(a=>a.hp>0&&a.barracksId&&Math.round(a.x)===x+dx&&Math.round(a.z)===z+dz))return '보병이 서 있는 자리예요. 집결지를 옮겨 주세요';
      const id=this.occupancy[(z+dz)*C.size+x+dx];if(id&&id!==ignore)return '다른 건물이 있는 자리예요';
      if(this.buildings.some(b=>b.hp<=0&&b.id!==ignore&&x+dx>=b.x&&x+dx<b.x+C.buildings[b.type].size&&z+dz>=b.z&&z+dz<b.z+C.buildings[b.type].size))return '복구할 건물의 자리예요';
    }return null;
  }
  towerCount(type){return this.buildings.filter(b=>b.type===type).length;}
  towerLimit(type){return towerLimit(type,this.keep.level);}
  buildError(type,x,z){return this.validate(type,x,z)||this.limitError(type)||(!this.affordable(C.buildings[type].cost)?'자원이 부족해요':null);}
  limitError(type){return this.towerCount(type)>=this.towerLimit(type)?`${C.buildings[type].name} ${this.towerCount(type)}/${this.towerLimit(type)} · ${this.keep.level<2?'성 Lv.2 강화로 한도 증가':'최대 건설 한도'}`:null;}
  selectHero(id){
    if(this.state!=='preparation')return {error:'영웅 교체는 준비 중에만 가능해요'};
    if(!HERO_IDS.includes(id))return {error:'알 수 없는 영웅입니다'};
    if(id===this.hero.id)return {};
    if(!this.hero.enabled)return {error:'시험 모드에서는 영웅을 배치할 수 없어요'};
    if(this.hero.home()<0)return {error:'본부 옆에 영웅이 출전할 빈칸이 필요해요'};
    this.hero=new Hero(this,{selected:id,stacks:this.hero.stacks,autoSkills:this.hero.autoSkills});this.version++;return {};
  }
  moveHero(x,z){return this.hero.moveTo(x,z);}
  heroSkill(key,p){return this.hero.cast(key,p);}
  setHeroAutoSkills(enabled){return this.hero.setAutoSkills(enabled);}
  setRally(x,z){return this.infantry.setRally(x,z);}
  build(type,x,z,rotation=0){const error=this.validate(type,x,z);if(error)return {error};if(type==='keep')return {error:'본부는 하나만 지을 수 있어요'};const limit=this.limitError(type);if(limit)return {error:limit};
    if(['mine','lumber','quarry','barracks'].includes(type)&&this.buildings.filter(b=>b.type===type).length>=this.keep.level+1)return {error:'본부 레벨에 따른 건설 한도예요'};
    if(!this.pay(C.buildings[type].cost))return {error:'자원이 부족해요'};const b=this.add(type,x,z,rotation);this.rebuildOccupancy();this.version++;return {building:b};}
  move(id,x,z,rotation){const b=this.byId(id);if(!b||b.type==='keep'||b.hp<=0)return {error:'이 건물은 이동할 수 없어요'};const error=this.validate(b.type,x,z,id);if(error)return {error};Object.assign(b,{x,z,rotation});this.rebuildOccupancy();this.version++;return {building:b};}
  upgradeCost(b){return Object.fromEntries(Object.entries(b.type==='keep'?{gold:300,wood:200,stone:150}:C.buildings[b.type].cost).map(([k,v])=>[k,Math.ceil(v*(.8+b.level*.45))]));}
  upgrade(id){const b=this.byId(id);if(this.state!=='preparation')return {error:'준비 중에만 강화할 수 있어요'};if(!b||b.hp<=0)return {error:'먼저 건물을 복구해 주세요'};if(b.type==='keep'&&(b.level>=2||this.wave<6))return {error:b.level>=2?'본부 최대 레벨입니다':'5번째 보스를 물리치면 해금돼요'};
    if(b.level>=5)return {error:'최대 레벨입니다'};if(!this.pay(this.upgradeCost(b)))return {error:'자원이 부족해요'};b.level++;b.maxHp=maxHealth(b);b.hp=b.maxHp;this.version++;return {};}
  fusionCandidates(id){const b=this.byId(id);if(!b||!isFusionTower(b.type)||b.hp<=0||rankOf(b)>=C.fusion.maxRank||this.state!=='preparation')return [];return this.buildings.filter(v=>v.id!==id&&v.type===b.type&&v.hp>0&&rankOf(v)===rankOf(b));}
  fusionPreview(id,materialId,specialization=null){
    if(this.state!=='preparation')return {error:'준비 중에만 합성할 수 있어요'};
    const b=this.byId(id),m=this.byId(materialId);
    if(!b||!m||b.id===m.id||!isFusionTower(b.type)||b.type!==m.type)return {error:'같은 종류의 다른 타워를 선택해 주세요'};
    if(b.hp<=0||m.hp<=0)return {error:'두 타워를 먼저 복구해 주세요'};
    if(rankOf(b)!==rankOf(m))return {error:'같은 등급의 타워끼리 합성할 수 있어요'};
    if(rankOf(b)>=C.fusion.maxRank)return {error:'최대 합성 등급입니다'};
    const rank=rankOf(b)+1,branches=C.fusion.branches[b.type];
    if(rank===C.fusion.maxRank&&!Object.hasOwn(branches,specialization))return {error:'마지막 등급의 특화를 선택해 주세요'};
    if(rank<C.fusion.maxRank&&specialization!==null)return {error:'특화는 3등급 합성 때 선택해요'};
    const result={...b,level:Math.max(b.level,m.level),rank,specialization};result.maxHp=maxHealth(result);
    // Preserve damage proportion; fusion must not provide a free full repair.
    result.hp=Math.max(1,Math.round(result.maxHp*(b.hp+m.hp)/(b.maxHp+m.maxHp)));
    const refund=upgradeInvestment(b.type,Math.min(b.level,m.level));
    if(Object.entries(refund).some(([r,v])=>!Number.isFinite(this.resources[r]+v)||this.resources[r]+v>Number.MAX_SAFE_INTEGER))return {error:'자원 한도를 초과해 합성할 수 없어요'};
    return {result,refund,stats:towerStats(result)};
  }
  fuse(id,materialId,specialization=null){
    const preview=this.fusionPreview(id,materialId,specialization);if(preview.error)return preview;
    const b=this.byId(id),{result,refund}=preview;
    Object.assign(b,{level:result.level,rank:result.rank,specialization:result.specialization,hp:result.hp,maxHp:result.maxHp,cooldown:0,target:-1,targetGeneration:0});
    for(const [r,v] of Object.entries(refund))this.resources[r]+=v;
    this.buildings=this.buildings.filter(v=>v.id!==materialId);this.rebuildOccupancy();this.version++;
    return {building:b,refund};
  }
  combatStats(b){if(!b.combat||b.combatLevel!==b.level||b.combatRank!==rankOf(b)||b.combatBranch!==b.specialization){b.combatLevel=b.level;b.combatRank=rankOf(b);b.combatBranch=b.specialization;b.combat=towerStats(b);}return b.combat;}
  setTargetPriority(id,priority){const b=this.byId(id);if(!b||!isFusionTower(b.type)||b.hp<=0||!['preparation','battle'].includes(this.state)||!Object.hasOwn(C.targeting,priority))return {error:'살아 있는 타워에서 유효한 우선순위를 선택해 주세요'};b.targetPriority=priority;b.target=-1;b.targetGeneration=0;this.version++;return {};}
  selectTarget(b,p,range){const u=this.units,priority=b.targetPriority||'keep';let target=-1,best=Infinity,tie=Infinity;
    this.nearby(p.x,p.z,range,i=>{const distance=(u.x[i]-p.x)**2+(u.z[i]-p.z)**2,score=priority==='strongest'?-u.hp[i]:priority==='ranged'?(u.ranged[i]||u.role[i]===1?0:1):priority==='nearest'?distance:(u.x[i]-12)**2+(u.z[i]-12)**2;
      if(score<best||(score===best&&(distance<tie||(distance===tie&&i<target)))){target=i;best=score;tie=distance;}});return target;}
  buildingDistanceSquared(b,x,z){const size=C.buildings[b.type].size,dx=Math.max(b.x-.5-x,0,x-(b.x+size-.5)),dz=Math.max(b.z-.5-z,0,z-(b.z+size-.5));return dx*dx+dz*dz;}
  rangedTarget(x,z){const r=C.rangedMonster.range;let target=null,best=r*r;
    // Search the existing occupancy grid locally, not every building per enemy.
    for(let cz=Math.max(0,Math.floor(z-r));cz<=Math.min(C.size-1,Math.ceil(z+r));cz++)for(let cx=Math.max(0,Math.floor(x-r));cx<=Math.min(C.size-1,Math.ceil(x+r));cx++){
      const b=this.buildingLookup.get(this.occupancy[cz*C.size+cx]);if(!b||b.hp<=0)continue;const distance=this.buildingDistanceSquared(b,x,z);
      if(distance<best||(distance===best&&(!target||b.id<target.id))){target=b;best=distance;}
    }return target;
  }
  launchStone(i,b){const p=this.stones.find(p=>!p.active);if(!p)return false;const u=this.units;p.active=true;p.age=0;p.target=b.id;p.fromX=u.x[i];p.fromZ=u.z[i];p.x=u.castX[i];p.z=u.castZ[i];this.pendingStones++;return true;}
  tickStones(dt){for(const p of this.stones)if(p.active){p.age+=dt;if(p.age+1e-6<C.rangedMonster.flight)continue;p.active=false;this.pendingStones--;const b=this.buildingLookup.get(p.target);if(b?.hp>0)this.damageBuilding(b,C.rangedMonster.damage);if(this.events.length<140)this.events.push({type:'stoneImpact',x:p.x,z:p.z});}}
  tickSpecial(i,dt){const u=this.units;u.specialCooldown[i]=Math.max(0,u.specialCooldown[i]-dt);u.scanCooldown[i]=Math.max(0,u.scanCooldown[i]-dt);
    if(u.ranged[i]&&u.cast[i]>0&&!(this.buildingLookup.get(u.castTarget[i])?.hp>0)){u.cast[i]=0;u.castTarget[i]=0;u.attack[i]=C.rangedMonster.interval;}
    if(u.cast[i]>0){u.attacking[i]=1;u.cast[i]=Math.max(0,u.cast[i]-dt);if(u.cast[i]>1e-6)return true;u.cast[i]=0;
      if(u.ranged[i]){const b=this.buildingLookup.get(u.castTarget[i]);if(b?.hp>0&&!this.launchStone(i,b)){u.cast[i]=C.tick;return true;}u.attack[i]=C.rangedMonster.interval;}
      else {this.infantry?.blast(u.castX[i],u.castZ[i],C.bossSlam.radius,C.bossSlam.damage);if(this.hero&&Math.hypot(this.hero.x-u.castX[i],this.hero.z-u.castZ[i])<=C.bossSlam.radius)this.hero.hurt(C.bossSlam.damage);for(const b of this.buildings)if(b.hp>0&&this.buildingDistanceSquared(b,u.castX[i],u.castZ[i])<=C.bossSlam.radius**2)this.damageBuilding(b,C.bossSlam.damage);u.specialCooldown[i]=C.bossSlam.cooldown;u.attack[i]=C.monster.attackInterval;if(this.events.length<140)this.events.push({type:'slam',x:u.castX[i],z:u.castZ[i]});}
      u.lastAttack[i]=this.time;return true;
    }
    if(!u.ranged[i])return false;
    let b=this.buildingLookup.get(u.castTarget[i]);if(!b||b.hp<=0||this.buildingDistanceSquared(b,u.x[i],u.z[i])>C.rangedMonster.range**2){b=null;if(u.scanCooldown[i]<=0){b=this.rangedTarget(u.x[i],u.z[i]);u.castTarget[i]=b?.id||0;u.scanCooldown[i]=C.rangedMonster.scanInterval;}}
    if(!b)return false;const size=C.buildings[b.type].size;u.attacking[i]=1;u.facing[i]=Math.atan2(b.x+(size-1)/2-u.x[i],b.z+(size-1)/2-u.z[i]);
    if(u.attack[i]<=0){u.cast[i]=C.rangedMonster.windup;u.castX[i]=b.x+(size-1)/2;u.castZ[i]=b.z+(size-1)/2;}return true;
  }
  repairCost(b){return repairCost(b);}
  repairError(b){
    if(!b)return '건물이 없어요';if(b.hp>=b.maxHp)return '이미 완전한 상태예요';
    if(!['preparation','battle'].includes(this.state))return '결과를 확인한 뒤 정비하세요';
    if(b.hp>0)return null;if(this.state!=='preparation')return '파괴된 건물은 준비 단계에 복구할 수 있어요';
    const inside=(x,z)=>Math.round(x)>=b.x&&Math.round(x)<b.x+C.buildings[b.type].size&&Math.round(z)>=b.z&&Math.round(z)<b.z+C.buildings[b.type].size;
    if(this.hero?.enabled&&this.hero.hp>0&&inside(this.hero.x,this.hero.z))return '영웅이 지나가는 중이에요. 이동 후 복구해 주세요';
    if(this.infantry?.soldiers.some(a=>a.hp>0&&a.barracksId&&inside(a.x,a.z)))return '보병이 지나가는 중이에요. 집결지를 옮기거나 잠시 뒤 복구해 주세요';
    for(let i=0;i<C.capacity;i++)if(this.units.active[i]&&inside(this.units.x[i],this.units.z[i]))return '적이 있는 자리에는 복구할 수 없어요';return null;
  }
  repair(id){const b=this.byId(id),error=this.repairError(b);if(error)return {error};const cost=repairCost(b);if(!this.pay(cost))return {error:'정비에 필요한 자원이 부족해요'};b.hp=b.maxHp;this.rebuildOccupancy();this.version++;return {};}
  recoveryPlan(){const buildings=this.buildings.filter(b=>b.hp<=0&&b.type!=='keep'),cost={};let error=this.state!=='preparation'?'전체 복구는 준비 단계에 가능해요':buildings.length?null:'복구할 폐허가 없어요';
    for(const b of buildings){for(const [r,v]of Object.entries(repairCost(b)))cost[r]=(cost[r]||0)+v;if(!error)error=this.repairError(b);}
    if(!error&&!this.affordable(cost))error='전체 복구에 필요한 자원이 부족해요';return {buildings,cost,error};
  }
  recoverAll(){const plan=this.recoveryPlan();if(plan.error)return {error:plan.error};if(!this.pay(plan.cost))return {error:'전체 복구에 필요한 자원이 부족해요'};for(const b of plan.buildings)b.hp=b.maxHp;this.rebuildOccupancy();this.version++;return {count:plan.buildings.length};}
  demolish(id){const b=this.byId(id);if(this.state!=='preparation'||!b||b.type==='keep')return {error:'이 건물은 지금 철거할 수 없어요'};const refund=demolitionRefund(b);if(Object.entries(refund).some(([r,v])=>this.resources[r]+v>Number.MAX_SAFE_INTEGER))return {error:'자원 한도를 초과해 철거할 수 없어요'};for(const [r,v]of Object.entries(refund))this.resources[r]+=v;this.buildings=this.buildings.filter(v=>v.id!==id);this.rebuildOccupancy();this.version++;return {};}
  expand(){if(this.state!=='preparation')return {error:'준비 중에 확장할 수 있어요'};if(this.territory>=10)return {error:'현재 버전의 최대 영토입니다'};if(!this.pay(C.expansion))return {error:'확장 비용: 골드 250 · 목재 180 · 석재 100'};this.territory=Math.min(10,this.territory+2);this.version++;return {};}
  get keep(){return this.buildings.find(b=>b.type==='keep');}
  get waveConfig(){return C.waves[Math.min(this.wave-1,C.maxWaves-1)];}
  get direction(){return this.waveConfig.fronts.join('·');}
  updateField(){
    const n=C.size,d=this.field,heap=new MinHeap();d.fill(Infinity);this.directions.fill(-1);
    this.cells(this.keep,(x,z)=>{d[z*n+x]=0;heap.push(z*n+x,0);});
    while(heap.size){const {cell,cost}=heap.pop();if(cost!==d[cell])continue;const x=cell%n,z=(cell/n)|0;
      const b=this.byId(this.occupancy[cell]);const step=b&&b.type!=='keep'?C.buildings[b.type].siege:1;
      for(const [dx,dz]of DIRS){const nx=x+dx,nz=z+dz;if(nx<0||nz<0||nx>=n||nz>=n)continue;const ni=nz*n+nx,nd=cost+step;if(nd<d[ni]){d[ni]=nd;this.directions[ni]=cell;heap.push(ni,nd);}}
    }this.dirty=false;
  }
  startWave(){if(this.state!=='preparation'||this.campaignComplete||this.wave>C.maxWaves)return false;this.waveSpawns=planWave(this.waveConfig,this.random);this.state='battle';this.result=null;this.spawned=0;this.spawnTimer=0;this.waveKills=0;this.version++;return true;}
  spawn(boss=false,siege=false,ranged=false,lane=null,front=this.waveConfig.fronts[0],role=0){if(!this.free.length||(role===4&&this.tactics.reserved+2>C.capacity*2))return false;const i=this.free.pop(),u=this.units;u.active[i]=1;u.wither[i]=0;u.stun[i]=0;u.boss[i]=boss?1:0;u.siege[i]=!boss&&siege?1:0;u.ranged[i]=!boss&&!siege&&ranged?1:0;u.retaliateTarget[i]=0;u.retaliateUntil[i]=0;u.retaliateReadyAt[i]=0;u.cast[i]=0;u.castTarget[i]=0;u.castX[i]=0;u.castZ[i]=0;u.specialCooldown[i]=C.bossSlam.initialCooldown;u.scanCooldown[i]=i%12*C.tick;u.attacking[i]=0;u.lastAttack[i]=-1e6;u.facing[i]=0;u.generation[i]++;const spread=lane??(6+this.random()*12);
    u.x[i]=front==='서쪽'?1:front==='동쪽'?23:spread;u.z[i]=front==='북쪽'?1:spread;
    u.maxHp[i]=(boss||u.siege[i]||u.ranged[i]?C.specialMonsterBase.hp:C.monster.hp)*this.waveConfig.hpScale*(boss?16:u.siege[i]?C.siegeMonster.hpMultiplier:u.ranged[i]?C.rangedMonster.hpMultiplier:1);u.hp[i]=u.maxHp[i];u.lastHit[i]=-1;u.slow[i]=0;u.slowFactor[i]=1;u.attack[i]=0;u.phase[i]=this.random()*6.28;this.tactics.configure(i,boss||siege||ranged?0:role);this.alive++;return true;}
  indexUnits(){this.head.fill(-1);const u=this.units,s=this.bucketSide;for(let i=0;i<C.capacity;i++)if(u.active[i]){const x=Math.max(0,Math.min(s-1,(u.x[i]/2)|0)),z=Math.max(0,Math.min(s-1,(u.z[i]/2)|0)),b=z*s+x;this.next[i]=this.head[b];this.head[b]=i;}}
  nearby(x,z,r,fn){const s=this.bucketSide,u=this.units;for(let bz=Math.max(0,Math.floor((z-r)/2));bz<=Math.min(s-1,Math.floor((z+r)/2));bz++)for(let bx=Math.max(0,Math.floor((x-r)/2));bx<=Math.min(s-1,Math.floor((x+r)/2));bx++){let i=this.head[bz*s+bx];while(i!==-1){const next=this.next[i];if(u.active[i]&&(u.x[i]-x)**2+(u.z[i]-z)**2<=r*r)fn(i);i=next;}}}
  damageUnit(i,damage,sourceId=0,sourceX=null,sourceZ=null){const u=this.units;if(!u.active[i]||!Number.isFinite(damage)||damage<=0)return;damage=this.tactics.damage(i,damage,sourceId,sourceX,sourceZ);damage*=this.hero?.damageMultiplier(u.x[i],u.z[i])??1;if(damage>0){u.lastHit[i]=this.time;this.damageFeed.record(u,i,Math.min(u.hp[i],damage),u.hp[i]-damage,this.time);}u.hp[i]-=damage;if(u.hp[i]>0&&damage>0&&sourceId)this.provoke(i,sourceId);if(u.hp[i]<=0){this.tactics.died(i);u.active[i]=0;this.free.push(i);this.alive--;this.kills++;this.waveKills++;this.resources.gold+=u.role[i]?C.enemyRoles[u.role[i]].gold:C.monster.gold*(u.boss[i]?12:u.siege[i]?C.siegeMonster.goldMultiplier:u.ranged[i]?C.rangedMonster.goldMultiplier:1);if(this.events.length<100)this.events.push({type:'death',x:u.x[i],z:u.z[i],boss:!!u.boss[i]});}}
  damageBuilding(b,damage){if(b.hp<=0||!Number.isFinite(damage)||damage<=0)return;b.lastHit=this.time;b.hp=Math.max(0,b.hp-damage);if(b.hp===0){this.rebuildOccupancy();this.version++;this.events.push({type:'ruin',...this.center(b)});}}
  provoke(i,sourceId){const u=this.units,b=this.buildingLookup.get(sourceId);if(!u.active[i]||u.boss[i]||u.siege[i]||u.ranged[i]||u.role[i]||u.retaliateTarget[i]||this.time<u.retaliateReadyAt[i]||!b||b.hp<=0||!isFusionTower(b.type)||this.buildingDistanceSquared(b,u.x[i],u.z[i])>C.retaliation.radius**2)return;
    u.retaliateTarget[i]=b.id;u.retaliateUntil[i]=this.time+C.retaliation.duration;
  }
  retaliationStep(i,cell,fallback){const u=this.units,id=u.retaliateTarget[i];if(!id)return fallback;const b=this.buildingLookup.get(id);
    if(b?.hp>0&&this.time<u.retaliateUntil[i]&&this.buildingDistanceSquared(b,u.x[i],u.z[i])<=C.retaliation.radius**2){
      const route=this.retaliationRoutes.get(b,C.buildings[b.type].size,this.occupancy,this.occupancyRevision);
      if(!route)return fallback; // Rebuild budget exhausted: retry next tick without using stale occupancy.
      if(route.directions[cell]>=0)return route.directions[cell];
    }
    u.retaliateTarget[i]=0;u.retaliateReadyAt[i]=this.time+C.retaliation.cooldown;return fallback;
  }
  tick(dt){
    this.time+=dt;if(!this.running||this.state==='result')return;
    for(const k of Object.keys(this.cooldowns))this.cooldowns[k]=Math.max(0,this.cooldowns[k]-dt);
    for(const b of this.buildings){const p=C.buildings[b.type].production;if(p&&b.hp>0)for(const [r,v] of Object.entries(p))this.resources[r]+=v*b.level*dt;}
    // A small passive income guarantees repair and economy recovery after defeat.
    this.resources.gold+=.35*dt;this.resources.wood+=.2*dt;this.resources.stone+=.12*dt;
    if(this.state==='preparation'){this.infantry.tick(dt);this.hero.tick(dt);if(!this.campaignComplete&&!this.waveConfig.boss&&this.auto){this.preparation-=dt;if(this.preparation<=0)this.startWave();}return;}
    if(this.state!=='battle')return;if(this.dirty)this.updateField();
    this.retaliationRoutes.beginTick();
    this.tickStones(dt);const w=this.waveConfig;this.spawnTimer-=dt;
    while(this.spawnTimer<=0&&this.spawned<this.waveSpawns.length){const entry=this.waveSpawns[this.spawned];if(!this.spawn(entry.boss,entry.siege,entry.ranged,entry.lane,entry.front,entry.role||0)){this.spawnTimer=0;break;}this.spawned++;this.spawnTimer+=entry.delay;}
    this.indexUnits();this.infantry.tick(dt);this.hero.tick(dt);
    const u=this.units,n=C.size;
    for(let i=0;i<C.capacity;i++)if(u.active[i]){
      u.slow[i]=Math.max(0,u.slow[i]-dt);u.attack[i]=Math.max(0,u.attack[i]-dt*witherFactor(u,i,'attackFactor'));u.wither[i]=Math.max(0,u.wither[i]-dt);u.attacking[i]=0;
      if(u.stun[i]>0){u.stun[i]=Math.max(0,u.stun[i]-dt);this.tactics.interrupt(i);continue;}
      if(this.infantry.blocks(i)||this.hero.blocks(i)){this.tactics.interrupt(i);continue;}
      if(this.tactics.tick(i,dt))continue;
      if((u.ranged[i]||u.boss[i])&&this.tickSpecial(i,dt))continue;
      const cx=Math.max(0,Math.min(n-1,Math.round(u.x[i]))),cz=Math.max(0,Math.min(n-1,Math.round(u.z[i]))),cell=cz*n+cx;
      let next=this.retaliationStep(i,cell,this.directions[cell]);if(next<0)next=cell;const tx=next%n,tz=(next/n)|0;
      const blocking=this.byId(this.occupancy[next]||this.occupancy[cell]);
      if(blocking&&blocking.hp>0){const s=C.buildings[blocking.type].size;
        const ax=Math.max(blocking.x-.5,Math.min(blocking.x+s-.5,u.x[i])),az=Math.max(blocking.z-.5,Math.min(blocking.z+s-.5,u.z[i]));
        const dx=ax-u.x[i],dz=az-u.z[i],dist=Math.hypot(dx,dz);
        if(dist<.66){if(u.ranged[i])continue;u.attacking[i]=1;u.facing[i]=Math.atan2(blocking.x+(s-1)/2-u.x[i],blocking.z+(s-1)/2-u.z[i]);if(u.boss[i]&&u.specialCooldown[i]<=0){u.cast[i]=C.bossSlam.windup;u.castX[i]=blocking.x+(s-1)/2;u.castZ[i]=blocking.z+(s-1)/2;u.castTarget[i]=blocking.id;continue;}if(u.attack[i]<=0){this.damageBuilding(blocking,C.monster.damage*(u.boss[i]?7:u.siege[i]?(blocking.type==='wall'?C.siegeMonster.wallDamageMultiplier:C.siegeMonster.damageMultiplier):1));u.attack[i]=u.siege[i]?C.siegeMonster.attackInterval:C.monster.attackInterval;u.lastAttack[i]=this.time;}continue;}
      }
      let dx=tx-u.x[i],dz=tz-u.z[i],length=Math.hypot(dx,dz);if(length<.01)continue;
      u.facing[i]=Math.atan2(dx,dz);
      let speed=(u.role[i]?C.enemyRoles[u.role[i]].speed:(u.boss[i]||u.siege[i]||u.ranged[i]?C.specialMonsterBase.speed:C.monster.speed)*(u.boss[i]?.68:u.siege[i]?C.siegeMonster.speedMultiplier:u.ranged[i]?C.rangedMonster.speedMultiplier:1))*Math.min(u.slow[i]>0?u.slowFactor[i]:1,witherFactor(u,i,'moveFactor')),step=Math.min(length,speed*dt);
      // Occupancy is checked even when the shared field is stale after a destruction.
      const px=u.x[i]+dx/length*step,pz=u.z[i]+dz/length*step;
      const idx=Math.round(pz)*n+Math.round(px),occ=this.byId(this.occupancy[idx]);
      if(!occ||occ.hp<=0){u.x[i]=px;u.z[i]=pz;}
    }
    this.indexUnits();this.hero.receiveAttacks();this.infantry.receiveAttacks();
    for(const b of this.buildings){if(b.type==='barracks'||!C.buildings[b.type].range||b.hp<=0)continue;b.cooldown-=dt;if(b.cooldown>0)continue;const d=this.combatStats(b),p=b.type==='barracks'?this.rally:this.center(b),range=d.range;
      const target=this.selectTarget(b,p,range);
      if(target<0){b.cooldown=.12;continue;}b.target=target;b.targetGeneration=u.generation[target];b.cooldown=d.interval;const x=u.x[target],z=u.z[target];
      const hit=i=>{this.damageUnit(i,d.damage,b.id);if(u.active[i]&&d.slow&&(u.slow[i]<=0||d.slow<=u.slowFactor[i]+1e-6)){u.slow[i]=d.slowDuration;u.slowFactor[i]=d.slow;}};
      if(d.pierce){
        hit(target);let remaining=d.pierce-1;const length=Math.hypot(x-p.x,z-p.z),dx=length?(x-p.x)/length:0,dz=length?(z-p.z)/length:1;
        this.nearby(p.x,p.z,range,i=>{if(i===target||remaining<=0)return;const rx=u.x[i]-p.x,rz=u.z[i]-p.z,along=rx*dx+rz*dz;if(along>=0&&Math.abs(rx*dz-rz*dx)<=d.pierceWidth){hit(i);remaining--;}});
      }else if(d.splash)this.nearby(x,z,d.splash,hit);else hit(target);
      if(this.events.length<140)this.events.push({type:'shot',kind:b.type,buildingId:b.id,from:p,x,z,rank:rankOf(b),specialization:b.specialization,splash:d.splash});
    }
    this.tactics.flush();
    if(this.keep.hp<=0)this.finish(false);else if(this.spawned>=w.count+(w.boss?1:0)&&this.alive===0&&this.tactics.pending===0&&this.pendingStones===0)this.finish(true);
  }
  finish(win){if(this.state!=='battle')return;this.state='result';const reward=win?this.waveConfig.reward:0;if(win)this.resources.gold+=reward;else{this.resources.gold=Math.max(60,Math.floor(this.resources.gold*.9));this.resources.wood=Math.max(40,this.resources.wood);this.resources.stone=Math.max(25,this.resources.stone);}
    if(win&&this.wave===C.maxWaves)this.campaignComplete=true;this.result={win,reward,kills:this.waveKills,wave:this.wave,complete:win&&this.wave===C.maxWaves};this.version++;}
  continue(){if(this.state!=='result')return;const win=this.result.win;if(win){if(this.wave===10||this.campaignComplete)this.auto=false;this.wave=Math.min(C.maxWaves,this.wave+1);}
    if(!win){for(const b of this.buildings)if(b.type==='keep')b.hp=b.maxHp;}
    this.tactics.reset();this.units.active.fill(0);for(const p of this.stones)p.active=false;this.pendingStones=0;this.free=Array.from({length:C.capacity},(_,i)=>C.capacity-1-i);this.alive=0;this.spawned=0;this.state='preparation';this.preparation=C.preparationSeconds;this.result=null;this.rebuildOccupancy();this.infantry.preparation();this.hero.preparation();this.version++;}
  skill(type,x,z){if(this.state!=='battle')return {error:'전투 중에 사용할 수 있어요'};if(!C.skills[type])return {error:'알 수 없는 스킬입니다'};if(this.cooldowns[type]>0)return {error:'스킬이 아직 준비 중이에요'};
    if(type==='meteor'){if(!Number.isFinite(x)||!Number.isFinite(z)||x<0||z<0||x>=C.size||z>=C.size)return {error:'지도 안을 선택해 주세요'};this.indexUnits();this.nearby(x,z,C.skills.meteor.radius,i=>this.damageUnit(i,C.skills.meteor.damage));this.events.push({type:'meteor',x,z});}
    else {for(const b of this.buildings)if(b.hp>0)b.hp=Math.min(b.maxHp,b.hp+b.maxHp*C.skills.repair.heal);this.events.push({type:'repair',x:12,z:12});}
    this.cooldowns[type]=C.skills[type].cooldown;this.version++;return {};}
  serialize(){return {saveVersion:6,hero:{selected:this.hero.id,stacks:this.hero.stacks,autoSkills:this.hero.autoSkills},campaignComplete:this.campaignComplete,lastSavedAt:Date.now(),resources:{...this.resources},buildings:this.buildings.map(({id,type,x,z,rotation,level,hp,maxHp,rank=1,specialization=null,targetPriority='keep'})=>({id,type,x,z,rotation,level,hp,maxHp,rank,specialization,targetPriority})),wave:this.wave,territory:this.territory,rally:{...this.rally},auto:this.auto,battleInterrupted:this.state==='battle'||(this.state==='result'&&!this.result.win),pendingResult:this.state==='result'&&this.result.win?this.result:null};}
  restore(s){
    if(!s||![1,2,3,4,5,6].includes(s.saveVersion)||!Array.isArray(s.buildings)||s.buildings.length>625)throw Error('저장 형식 오류');
    if(!s.resources||!Object.keys(C.initialResources).every(k=>Number.isFinite(s.resources[k])&&s.resources[k]>=0&&s.resources[k]<=Number.MAX_SAFE_INTEGER))throw Error('자원 오류');
    if(s.saveVersion>=6&&!HERO_IDS.includes(s.hero?.selected))throw Error('영웅 선택 저장 오류');this.heroSelected=s.saveVersion>=6?s.hero.selected:'guardian';
    if(s.saveVersion>=5)validateHeroSave(s.hero);this.heroStacks=s.saveVersion>=5?s.hero.stacks:0;this.heroAutoSkills=s.saveVersion>=5?s.hero.autoSkills??true:true;
    const ids=new Set(),occupied=new Set();let keeps=0;
    for(const b of s.buildings){const d=C.buildings[b.type];if(!d||!Number.isInteger(b.id)||b.id<=0||ids.has(b.id)||![b.x,b.z,b.rotation,b.level].every(Number.isInteger)||b.x<0||b.z<0||b.x+d.size>C.size||b.z+d.size>C.size||b.level<1||b.level>5||!Number.isFinite(b.hp)||!Number.isFinite(b.maxHp)||b.maxHp<=0||b.hp<0||b.hp>b.maxHp)throw Error('건물 오류');ids.add(b.id);if(b.type==='keep')keeps++;for(let z=b.z;z<b.z+d.size;z++)for(let x=b.x;x<b.x+d.size;x++){const i=z*C.size+x;if(occupied.has(i))throw Error('중복 점유');occupied.add(i);}}
    if(keeps!==1||!Number.isInteger(s.wave)||s.wave<1||s.wave>C.maxWaves||!Number.isInteger(s.territory)||s.territory<7||s.territory>10||!Number.isFinite(s.lastSavedAt))throw Error('진행 오류');
    const restored=s.buildings.map(({id,type,x,z,rotation,level,hp,maxHp,rank,specialization,targetPriority='keep'})=>{
      if(s.saveVersion===1){rank=1;specialization=null;}
      if(!Number.isInteger(rank)||rank<1||rank>C.fusion.maxRank||(!isFusionTower(type)&&rank!==1))throw Error('합성 등급 오류');
      if(rank===C.fusion.maxRank?!Object.hasOwn(C.fusion.branches[type]||{},specialization):specialization!==null)throw Error('타워 특화 오류');
      if(!Object.hasOwn(C.targeting,targetPriority)||(!isFusionTower(type)&&targetPriority!=='keep'))throw Error('표적 우선순위 오류');
      const b={id,type,x,z,rotation,level,hp,maxHp,rank,specialization,targetPriority,cooldown:0,target:-1,targetGeneration:0};
      if(s.saveVersion>=2&&maxHp!==maxHealth(b))throw Error('건물 최대 체력 오류');return b;
    });
    this.resources={...s.resources};this.buildings=restored;this.nextId=Math.max(...s.buildings.map(b=>b.id))+1;this.wave=s.wave;this.territory=s.territory;this.auto=s.auto!==false;
    if(s.rally&&Number.isFinite(s.rally.x)&&Number.isFinite(s.rally.z)&&s.rally.x>=0&&s.rally.z>=0&&s.rally.x<C.size&&s.rally.z<C.size)this.rally={...s.rally};
    // Prototype interruption policy: retry the same wave, preserve damage, restore keep only.
    if(s.battleInterrupted||this.keep.hp<=0)this.keep.hp=this.keep.maxHp;
    if(s.saveVersion>=3&&typeof s.campaignComplete!=='boolean')throw Error('완료 상태 오류');
    this.campaignComplete=s.saveVersion>=3&&s.campaignComplete;if(this.campaignComplete&&this.wave!==C.maxWaves)throw Error('완료 웨이브 오류');
    if(s.pendingResult?.win&&s.pendingResult.wave===this.wave){if(this.wave===10)this.auto=false;if(this.wave===C.maxWaves)this.campaignComplete=true;else this.wave++;}
    if(this.campaignComplete)this.auto=false;
    const migration=trimTowerExcess(this.buildings,this.resources,this.keep.level);if(migration.removed.length){this.buildings=migration.buildings;for(const [r,v] of Object.entries(migration.refund))this.resources[r]+=v;this.towerMigration={removed:migration.removed,refund:migration.refund};}
    const elapsed=Math.min(C.offlineCap,Math.max(0,(Date.now()-s.lastSavedAt)/1000));const earned={gold:0,wood:0,stone:0};
    for(const b of this.buildings)if(b.hp>0){const p=C.buildings[b.type].production;if(p)for(const [r,v]of Object.entries(p))earned[r]+=v*b.level*elapsed;}
    for(const [r,v] of Object.entries(earned))this.resources[r]+=v;if(elapsed>60)this.offlineReward=earned;
  }
}
