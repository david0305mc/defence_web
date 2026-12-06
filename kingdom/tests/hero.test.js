import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {witherFactor} from '../dist/hero.js';
import {HeroView} from '../dist/hero-view.js';
import * as THREE from '../dist/vendor/three.module.js';
const H=C.hero;
function arena(){const s=new Kingdom(null,{random:()=>.5});s.buildings=s.buildings.filter(b=>b.type==='keep');s.auto=false;s.setHeroAutoSkills(false);s.running=true;s.rebuildOccupancy();s.infantry.tick(0);s.hero.moveTo(8,6);advance(s,6);s.startWave();s.spawnTimer=Infinity;s.spawned=0;return s;}
function advance(s,seconds){for(let j=0;j<Math.ceil(seconds/C.tick);j++){s.tick(C.tick);s.events.length=0;}}
function enemy(s,x=s.hero.x+.6,z=s.hero.z,hp=1000,role='normal'){const i=s.free.at(-1);s.spawn(role==='boss',role==='siege',role==='ranged');s.units.x[i]=x;s.units.z[i]=z;s.units.hp[i]=s.units.maxHp[i]=hp;s.indexUnits();return {target:i,generation:s.units.generation[i]};}
function heroTick(s,seconds){for(let j=0;j<Math.ceil(seconds/C.tick);j++){s.time+=C.tick;s.hero.tick(C.tick);}}
function near(a,b){assert.ok(Math.abs(a-b)<.003,`${a} != ${b}`);}

test('one living original hero starts by the keep; legacy saves gain zero stacks',()=>{
  const s=new Kingdom();assert.equal(s.hero.hp,H.hp);assert.equal(s.occupancy[Math.round(s.hero.z)*C.size+Math.round(s.hero.x)],0);const raw=s.serialize();assert.equal(raw.saveVersion,6);raw.saveVersion=4;delete raw.hero;assert.equal(new Kingdom(raw).hero.stacks,0);
});
test('Q adds damage on the next actual hit and only its killing blow earns permanent stacks',()=>{
  const s=arena(),h=s.hero,p=enemy(s,undefined,undefined,80);assert.deepEqual(s.heroSkill('q'),{});heroTick(s,.2);assert.equal(s.units.hp[p.target],80);heroTick(s,.2);assert.equal(s.units.active[p.target],0);assert.equal(h.stacks,H.q.normalStacks);assert.equal(h.qReady,0);assert.equal(s.kills,1);s.damageUnit(p.target,9999);assert.equal(h.stacks,3);assert.equal(s.kills,1);
  assert.equal(new Kingdom(s.serialize()).hero.stacks,3);
});
test('Q elite last hits grant larger stacks and growth is capped safely',()=>{
  for(const role of ['siege','ranged','boss']){const s=arena(),h=s.hero;enemy(s,undefined,undefined,80,role);h.cast('q');heroTick(s,.5);assert.equal(h.stacks,9);}
  const s=arena();s.hero.stacks=H.maxStacks-1;enemy(s,undefined,undefined,80);s.hero.cast('q');heroTick(s,.5);assert.equal(s.hero.stacks,H.maxStacks);assert.equal(s.hero.lastStackGain,1);
});
test('ordinary hits, another tower last hit and E/R kills do not grant Q stacks',()=>{
  const s=arena(),h=s.hero,p=enemy(s,undefined,undefined,20);heroTick(s,.5);assert.equal(h.stacks,0);const p2=enemy(s,undefined,undefined,20);h.cast('q');s.damageUnit(p2.target,100,0);heroTick(s,.5);assert.equal(h.stacks,0);assert.ok(h.qReady>0);
  const p3=enemy(s,undefined,undefined,20);h.cast('e',{x:s.units.x[p3.target],z:s.units.z[p3.target]});assert.equal(h.stacks,0);assert.equal(s.units.active[p3.target],0);assert.equal(s.units.active[p.target],0);
});
test('Q cannot be stacked by repeated casts; expired buff and stale target cannot hit a reused slot',()=>{
  const s=arena(),h=s.hero;h.cast('q');assert.ok(h.cast('q').error);heroTick(s,8.1);assert.equal(h.qReady,0);assert.equal(h.stacks,0);
  const p=enemy(s,undefined,undefined,1000);h.cast('q');heroTick(s,.1);assert.ok(h.windup>0);s.damageUnit(p.target,9999);const next=enemy(s,20,20,1000);assert.equal(next.target,p.target);heroTick(s,.4);assert.equal(s.units.hp[next.target],1000);assert.equal(h.stacks,0);
});
test('basic attack lifesteal uses actual health lost rather than overkill damage',()=>{
  const s=arena(),h=s.hero;h.hp=100;enemy(s,undefined,undefined,10);heroTick(s,.5);near(h.hp,100+10*H.lifesteal);
});
test('W validates target generation and range before consuming cooldown',()=>{
  const s=arena(),h=s.hero,p=enemy(s,20,20);assert.ok(h.cast('w',p).error);assert.equal(h.cooldowns.w,0);assert.ok(h.cast('w',{target:0,generation:999}).error);const q=enemy(s,h.x+2,h.z);assert.deepEqual(h.cast('w',q),{});assert.equal(s.units.wither[q.target],H.w.duration);assert.ok(h.cast('w',q).error);
});
test('W progressively reduces movement and attack recovery, with half strength on bosses',()=>{
  const s=arena(),p=enemy(s),u=s.units,i=p.target;u.wither[i]=5;const early=witherFactor(u,i,'moveFactor');u.wither[i]=1;assert.ok(witherFactor(u,i,'moveFactor')<early);const normal=witherFactor(u,i,'attackFactor');u.boss[i]=1;assert.ok(witherFactor(u,i,'attackFactor')>normal);u.wither[i]=0;assert.equal(witherFactor(u,i,'moveFactor'),1);
  const a=arena(),b=arena(),pa=enemy(a,8,2),pb=enemy(b,8,2);a.hero.hurt(9999);b.hero.hurt(9999);b.units.wither[pb.target]=5;a.units.attack[pa.target]=b.units.attack[pb.target]=1;advance(a,.5);advance(b,.5);assert.ok(Math.hypot(b.units.x[pb.target]-8,b.units.z[pb.target]-2)<Math.hypot(a.units.x[pa.target]-8,a.units.z[pa.target]-2));assert.ok(b.units.attack[pb.target]>a.units.attack[pa.target]);
});
test('W slows actual enemy melee cadence against a building and expires independently of hero death',()=>{
  function run(wither){const s=arena();const p=enemy(s,10.4,12);s.hero.hurt(99999);s.units.wither[p.target]=wither?5:0;advance(s,4);return s.keep.hp;}
  assert.ok(run(true)>run(false));const s=arena(),p=enemy(s);s.hero.cast('w',p);s.hero.hurt(9999);advance(s,5.1);assert.equal(s.units.wither[p.target],0);
});
test('strong frost and W use the stronger movement slow without multiplying debuffs',()=>{
  const a=arena(),b=arena(),pa=enemy(a,8,2),pb=enemy(b,8,2);for(const [s,p] of [[a,pa],[b,pb]]){s.hero.hurt(9999);s.units.slow[p.target]=4;s.units.slowFactor[p.target]=.18;}b.units.wither[pb.target]=5;advance(a,.5);advance(b,.5);near(a.units.z[pa.target],b.units.z[pb.target]);
});
test('enemy slot reuse removes wither and does not transfer the visual target generation',()=>{
  const s=arena(),p=enemy(s);s.hero.cast('w',p);s.damageUnit(p.target,99999);const next=enemy(s);assert.equal(next.target,p.target);assert.equal(s.units.wither[next.target],0);assert.notEqual(next.generation,s.hero.wGeneration);
});
test('E deals initial and timed damage, increases incoming damage only inside its live area',()=>{
  const s=arena(),h=s.hero,p=enemy(s,h.x+4,h.z,1000);const x=s.units.x[p.target],z=s.units.z[p.target];h.cast('e',{x,z});near(s.units.hp[p.target],1000-H.e.impact*1.2);h.marching=true;h.goalX=4;h.goalZ=4;h.revision=-1;heroTick(s,1);near(s.units.hp[p.target],1000-(H.e.impact+H.e.dps)*1.2);
  const before=s.units.hp[p.target];s.damageUnit(p.target,10);near(before-s.units.hp[p.target],12);s.units.x[p.target]=20;const outside=s.units.hp[p.target];s.damageUnit(p.target,10);near(outside-s.units.hp[p.target],10);heroTick(s,4.1);assert.equal(h.zone.remaining,0);assert.equal(h.damageMultiplier(x,z),1);
});
test('E range/coordinates fail atomically, and an existing field survives caster death until expiry',()=>{
  const s=arena(),h=s.hero;assert.ok(h.cast('e',{x:24,z:24}).error);assert.ok(h.cast('e',{x:NaN,z:6}).error);assert.equal(h.cooldowns.e,0);const p=enemy(s,h.x+3,h.z,1000);h.cast('e',{x:s.units.x[p.target],z:s.units.z[p.target]});const hp=s.units.hp[p.target];h.hurt(99999);heroTick(s,1);assert.ok(s.units.hp[p.target]<hp);heroTick(s,5);assert.equal(h.zone.remaining,0);
});
test('R grants temporary health, damage reduction, aura and double Q recovery without permanent healing',()=>{
  const s=arena(),h=s.hero;h.hp=200;h.cooldowns.q=6;h.cast('r');assert.equal(h.hp,550);assert.equal(h.maxHp,1000);assert.ok(h.cast('r').error);h.hurt(100);assert.equal(h.hp,475);const p=enemy(s,h.x+2,h.z,1000);h.marching=true;h.goalX=Math.round(h.x);h.goalZ=Math.round(h.z);s.time+=.1;h.tick(.1);near(s.units.hp[p.target],1000-H.r.dps*.1);near(h.cooldowns.q,5.8);h.endR();assert.equal(h.hp,125);assert.equal(h.maxHp,H.hp);
});
test('R expiry cannot kill or revive the hero; death cancels Q/R and preserves stacks',()=>{
  const s=arena(),h=s.hero;h.hp=10;h.cast('r');h.hp=5;h.rTime=.01;h.tick(.02);assert.equal(h.hp,1);assert.equal(h.maxHp,H.hp);h.cooldowns.r=0;h.cast('r');h.stacks=18;h.cast('q');h.hurt(99999);assert.equal(h.hp,0);assert.equal(h.rTime,0);assert.equal(h.qReady,0);heroTick(s,21.9);assert.equal(h.hp,0);heroTick(s,.2);assert.equal(h.hp,H.hp);assert.equal(h.stacks,18);assert.equal(s.occupancy[Math.round(h.z)*C.size+Math.round(h.x)],0);
});
test('dead keep or fully occupied keep exits delay revival without deleting growth',()=>{
  const s=arena(),h=s.hero;h.hurt(9999);s.keep.hp=0;heroTick(s,23);assert.equal(h.hp,0);s.keep.hp=s.keep.maxHp;for(let x=11;x<=13;x++){s.add('wall',x,10);s.add('wall',x,14);}for(let z=11;z<=13;z++){s.add('wall',10,z);s.add('wall',14,z);}s.rebuildOccupancy();heroTick(s,.1);assert.equal(h.hp,0);const wall=s.buildings.find(b=>b.type==='wall');s.damageBuilding(wall,99999);heroTick(s,.1);assert.equal(h.hp,H.hp);
});
test('hero walks around walls, never teleports, and unreachable orders preserve state',()=>{
  const s=arena(),h=s.hero;s.state='preparation';for(let z=3;z<10;z++)s.add('wall',10,z);s.rebuildOccupancy();assert.deepEqual(s.moveHero(14,7),{});const start={x:h.x,z:h.z};assert.deepEqual({x:h.x,z:h.z},start);for(let j=0;j<500;j++){const x=h.x,z=h.z;s.tick(C.tick);assert.ok(Math.hypot(h.x-x,h.z-z)<=H.speed*C.tick+1e-6);assert.equal(s.occupancy[Math.round(h.z)*C.size+Math.round(h.x)],0);}assert.ok(Math.hypot(h.x-14,h.z-7)<.1);assert.ok(h.fieldBuilds<8);
  for(const [x,z] of [[13,7],[15,7],[14,6],[14,8]])s.add('wall',x,z);s.rebuildOccupancy();const goal=[h.goalX,h.goalZ];assert.ok(h.moveTo(5,5).error);assert.deepEqual([h.goalX,h.goalZ],goal);
});
test('movement cancels windup and blocking but does not grant invulnerability',()=>{
  const s=arena(),h=s.hero,p=enemy(s);heroTick(s,.1);assert.ok(h.windup>0);h.moveTo(8,8);assert.equal(h.windup,0);assert.equal(h.target,-1);const hp=h.hp;h.receiveAttacks();assert.equal(h.hp,hp-C.monster.damage);assert.equal(h.blocks(p.target),false);
});
test('hero blocks at most three ordinary enemies and never body-blocks siege/ranged/boss roles',()=>{
  const s=arena(),h=s.hero,ids=[];for(let i=0;i<5;i++)ids.push(enemy(s,h.x+.6,h.z+i*.02));for(const role of ['siege','ranged','boss'])ids.push(enemy(s,h.x+.5,h.z,1000,role));heroTick(s,.01);assert.equal(ids.filter(p=>h.blocks(p.target)).length,3);for(const p of ids.slice(5))assert.equal(h.blocks(p.target),false);
});
test('focus attack keeps a generation-safe selected target without resetting attack cooldown',()=>{
  const s=arena(),h=s.hero,a=enemy(s,h.x+.5,h.z,10),b=enemy(s,h.x+.8,h.z,1000);h.attack=.7;assert.deepEqual(h.attackOrder(b),{});assert.equal(h.target,b.target);assert.equal(h.attack,.7);s.damageUnit(b.target,9999);const stale=h.attackOrder(b);assert.ok(stale.error);assert.equal(s.units.active[a.target],1);
});
test('hero occupies placement/ruin-repair cells and cannot cast outside battle or while dead',()=>{
  const s=arena(),h=s.hero;s.state='preparation';const x=Math.round(h.x),z=Math.round(h.z),before={...s.resources};assert.match(s.build('wall',x,z).error,/영웅/);assert.deepEqual(s.resources,before);assert.ok(h.cast('q').error);s.state='battle';h.hurt(99999);for(const k of ['q','w','e','r'])assert.ok(h.cast(k).error);
});
test('save v5 preserves only earned growth and rejects malformed hero data; restart uses preparation',()=>{
  const s=arena();s.hero.stacks=123;s.hero.cast('r');const raw=s.serialize(),restored=new Kingdom(raw);assert.deepEqual(raw.hero,{selected:'guardian',stacks:123,autoSkills:false});assert.equal(restored.state,'preparation');assert.equal(restored.hero.stacks,123);assert.equal(restored.hero.rTime,0);assert.equal(restored.hero.hp,H.hp);
  for(const hero of [null,{}, {stacks:-1},{stacks:1.5},{stacks:H.maxStacks+1},{stacks:Infinity}])assert.throws(()=>new Kingdom({...raw,hero}));
});
test('bounded hero rendering shows spells, clears recycled targets and never changes simulation',()=>{
  const s=arena(),h=s.hero,scene=new THREE.Scene(),camera=new THREE.PerspectiveCamera(),view=new HeroView(scene),p=enemy(s);h.cast('w',p);h.cast('e',{x:h.x,z:h.z});h.cast('r');const snapshot=()=>JSON.stringify({...s.serialize(),lastSavedAt:0}),before=snapshot();view.update(s,camera);assert.equal(snapshot(),before);assert.equal(view.body.count,22);assert.equal(view.flames.count,24);assert.equal(scene.children.length,18);assert.equal(view.wither.visible,true);s.damageUnit(p.target,99999);enemy(s);view.update(s,camera);assert.equal(view.wither.visible,false);h.hurt(99999);s.time+=1;view.update(s,camera);assert.equal(view.body.count,0);assert.equal(view.aura.visible,false);assert.equal(view.zone.visible,true);assert.equal(view.health.visible,false);
});

test('automatic skills default on, preserve preference and accept older v5 saves',()=>{
 const s=new Kingdom();assert.equal(s.hero.autoSkills,true);s.setHeroAutoSkills(false);assert.equal(new Kingdom(s.serialize()).hero.autoSkills,false);const raw=s.serialize();delete raw.hero.autoSkills;assert.equal(new Kingdom(raw).hero.autoSkills,true);assert.throws(()=>new Kingdom({...raw,hero:{stacks:0,autoSkills:'yes'}}));assert.ok(s.setHeroAutoSkills(1).error);assert.equal(s.hero.autoSkills,false);
});
test('automatic Q switches to a nearby killable target and earns stacks without input',()=>{
 const s=arena(),h=s.hero,a=enemy(s,h.x+.4,h.z,500),b=enemy(s,h.x+.7,h.z,80);h.target=a.target;h.targetGeneration=a.generation;s.setHeroAutoSkills(true);heroTick(s,.5);assert.equal(s.units.active[b.target],0);assert.equal(h.stacks,3);assert.ok(s.units.hp[a.target]>0);
});
test('automatic Q holds for a last hit but is used against bosses',()=>{
 const s=arena(),h=s.hero,p=enemy(s,undefined,undefined,500);s.setHeroAutoSkills(true);heroTick(s,.1);assert.equal(h.cooldowns.q,0);s.units.boss[p.target]=1;heroTick(s,.3);assert.ok(h.cooldowns.q>0);assert.ok(h.rTime>0);
});
test('automatic W prioritizes nearby special enemies and E finds a crowd',()=>{
 const s=arena(),h=s.hero;enemy(s,h.x+.7,h.z,1000);const special=enemy(s,h.x+2,h.z,1000,'siege');enemy(s,h.x+2.3,h.z,1000);s.setHeroAutoSkills(true);heroTick(s,.04);assert.equal(h.wTarget,special.target);assert.ok(s.units.wither[special.target]>0);assert.ok(h.zone.remaining>0);assert.equal(h.rTime,0);
});
test('automatic E and R are conserved for isolation, used when surrounded or wounded',()=>{
 const s=arena(),h=s.hero;enemy(s,undefined,undefined,1000);s.setHeroAutoSkills(true);heroTick(s,.04);assert.equal(h.zone.remaining,0);assert.equal(h.rTime,0);h.hp=H.hp*.3;heroTick(s,.3);assert.ok(h.rTime>0);
 const t=arena(),g=t.hero;for(let j=0;j<4;j++)enemy(t,g.x+.6+j*.15,g.z,1000);t.setHeroAutoSkills(true);heroTick(t,.04);assert.ok(g.rTime>0);assert.ok(g.zone.remaining>0);
});
test('movement cancels the attack and suppresses automatic pursuit and new skill casts',()=>{
 const s=arena(),h=s.hero;enemy(s,undefined,undefined,80);s.setHeroAutoSkills(true);h.windup=.2;h.lastAttack=s.time;assert.deepEqual(s.moveHero(4,6),{});assert.equal(h.windup,0);assert.ok(h.lastAttack<0);heroTick(s,.5);assert.ok(h.x<7);assert.equal(h.target,-1);assert.deepEqual(h.cooldowns,{q:0,w:0,e:0,r:0});assert.equal(h.stacks,0);
});
test('automatic OFF still permits basic attacks, while preparation and death never auto-cast',()=>{
 const s=arena(),h=s.hero,p=enemy(s,undefined,undefined,1000);heroTick(s,.5);assert.ok(s.units.hp[p.target]<1000);assert.deepEqual(h.cooldowns,{q:0,w:0,e:0,r:0});s.setHeroAutoSkills(true);s.state='preparation';heroTick(s,.2);assert.deepEqual(h.cooldowns,{q:0,w:0,e:0,r:0});s.state='battle';h.hurt(99999);heroTick(s,.2);assert.deepEqual(h.cooldowns,{q:0,w:0,e:0,r:0});
});
test('weapon stays rigid through anticipation and recovery; display motion preserves simulation',()=>{
 const s=arena(),h=s.hero,view=new HeroView(new THREE.Scene()),camera=new THREE.PerspectiveCamera(),a=new THREE.Matrix4(),b=new THREE.Matrix4(),pa=new THREE.Vector3(),pb=new THREE.Vector3();view.update(s,camera);let distance;
 h.lastAttack=s.time;for(const elapsed of [0,.12,.28,.4,.65]){s.time=h.lastAttack+elapsed;view.update(s,camera);view.body.getMatrixAt(19,a);view.body.getMatrixAt(20,b);pa.setFromMatrixPosition(a);pb.setFromMatrixPosition(b);const d=pa.distanceTo(pb);if(distance===undefined)distance=d;else assert.ok(Math.abs(d-distance)<.0001);}
 const x=h.x;h.x+=.1;h.facing=-Math.PI+.05;view.displayFacing=Math.PI-.05;view.update(s,camera,1/60);assert.ok(view.displayX>x&&view.displayX<h.x);assert.ok(Math.abs(view.displayFacing-Math.PI)<.1);assert.equal(h.x,x+.1);const pose=view.displayX;view.update(s,camera,0);assert.equal(view.displayX,pose);
});
