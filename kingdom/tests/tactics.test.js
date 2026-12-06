import test from 'node:test';
import assert from 'node:assert/strict';
import * as THREE from '../dist/vendor/three.module.js';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {EnemyEffects} from '../dist/enemy-effects.js';

function arena({boss=false,ranged=true}={}){
  const s=new Kingdom(null,{random:()=>.5,heroEnabled:false});s.buildings=s.buildings.filter(b=>b.type==='keep');const wall=s.add('wall',10,8);s.rebuildOccupancy();s.updateField();
  s.auto=false;s.running=true;s.startWave();s.spawnTimer=Infinity;s.spawned=s.waveConfig.count;s.spawn(boss,false,ranged);const i=s.units.active.findIndex(Boolean);s.units.x[i]=10;s.units.z[i]=boss?7:4.5;s.units.scanCooldown[i]=0;
  if(boss)s.directions[7*C.size+10]=8*C.size+10;return {s,wall,i};
}
function until(s,condition,limit=300){for(let n=0;n<limit&&!condition();n++)s.tick(C.tick);assert.ok(condition(),'condition not reached');}
test('ranged enemy stops outside wall, warns, launches, and damages only on impact',()=>{
  const {s,wall,i}=arena(),hp=wall.hp,z=s.units.z[i];s.tick(C.tick);assert.ok(s.units.cast[i]>0);assert.equal(wall.hp,hp);assert.equal(s.units.attacking[i],1);
  for(let n=0;n<30;n++)s.tick(C.tick);assert.equal(s.pendingStones,0);assert.equal(wall.hp,hp);assert.equal(s.units.z[i],z);
  until(s,()=>s.pendingStones===1);assert.equal(wall.hp,hp);for(let n=0;n<10;n++)s.tick(C.tick);assert.equal(wall.hp,hp);
  until(s,()=>s.pendingStones===0);assert.equal(wall.hp,hp-C.rangedMonster.damage);assert.equal(s.units.z[i],z);
});
test('killing the thrower during windup cancels attack and slot reuse is clean',()=>{
  const {s,wall,i}=arena();s.tick(C.tick);assert.ok(s.units.cast[i]>0);s.damageUnit(i,1e6);s.spawn();assert.equal(s.units.ranged[i],0);assert.equal(s.units.cast[i],0);assert.equal(s.units.castTarget[i],0);
  s.units.x[i]=1;s.units.z[i]=1;for(let n=0;n<60;n++)s.tick(C.tick);assert.equal(wall.hp,wall.maxHp);assert.equal(s.pendingStones,0);
});
test('launched stone survives caster death and victory waits for impact',()=>{
  const {s,wall,i}=arena();until(s,()=>s.pendingStones===1);s.damageUnit(i,1e6);s.tick(C.tick);assert.equal(s.state,'battle');until(s,()=>s.state==='result');assert.equal(wall.hp,wall.maxHp-C.rangedMonster.damage);assert.equal(s.result.win,true);
});
test('last flying stone can defeat the keep instead of granting premature victory',()=>{
  const {s,i}=arena();s.buildings=s.buildings.filter(b=>b.type==='keep');s.rebuildOccupancy();s.units.x[i]=12;s.units.z[i]=8;s.units.scanCooldown[i]=0;s.keep.hp=C.rangedMonster.damage;
  until(s,()=>s.pendingStones===1);s.damageUnit(i,1e6);until(s,()=>s.state==='result');assert.equal(s.result.win,false);assert.equal(s.keep.hp,0);assert.equal(s.result.reward,0);
});
test('destroyed target cancels windup and flight does not retarget another building',()=>{
  for(const launched of [false,true]){const {s,wall}=arena();const other=s.add('wall',11,8);s.rebuildOccupancy();s.tick(C.tick);if(launched)until(s,()=>s.pendingStones===1);s.damageBuilding(wall,1e6);const before=other.hp;for(let n=0;n<65;n++)s.tick(C.tick);assert.equal(other.hp,before);assert.equal(wall.hp,0);}
});
test('projectile pool saturation delays release without losing or duplicating damage',()=>{
  const {s,wall,i}=arena();s.tick(C.tick);s.units.cast[i]=.001;
  for(const p of s.stones){p.active=true;p.age=0;p.target=0;}s.pendingStones=s.stones.length;s.tick(C.tick);assert.ok(s.units.cast[i]>0);assert.equal(s.pendingStones,s.stones.length);
  until(s,()=>s.pendingStones===1);assert.equal(wall.hp,wall.maxHp);until(s,()=>s.pendingStones===0);assert.equal(wall.hp,wall.maxHp-C.rangedMonster.damage);
});
test('boss warns before one area strike, hits each building once, then cools down',()=>{
  const {s,wall,i}=arena({boss:true,ranged:false}),near=s.add('wall',11,8),far=s.add('wall',15,8);s.rebuildOccupancy();s.updateField();s.directions[7*C.size+10]=8*C.size+10;s.units.specialCooldown[i]=0;s.tick(C.tick);assert.ok(s.units.cast[i]>0);
  for(let n=0;n<35;n++)s.tick(C.tick);assert.equal(wall.hp,wall.maxHp);assert.equal(near.hp,near.maxHp);
  until(s,()=>s.units.cast[i]===0);assert.equal(wall.hp,wall.maxHp-C.bossSlam.damage);assert.equal(near.hp,near.maxHp-C.bossSlam.damage);assert.equal(far.hp,far.maxHp);assert.equal(s.events.filter(e=>e.type==='slam').length,1);assert.ok(s.units.specialCooldown[i]>5.9);
  for(let n=0;n<100;n++)s.tick(C.tick);assert.equal(s.events.filter(e=>e.type==='slam').length,1);
});
test('killing a boss cancels its warning; retry clears remaining projectiles',()=>{
  const {s,wall,i}=arena({boss:true,ranged:false});s.units.specialCooldown[i]=0;s.tick(C.tick);s.damageUnit(i,1e6);for(let n=0;n<60;n++)s.tick(C.tick);assert.equal(wall.hp,wall.maxHp);assert.equal(s.events.filter(e=>e.type==='slam').length,0);
  const q=arena();until(q.s,()=>q.s.pendingStones===1);q.s.finish(false);q.s.continue();assert.equal(q.s.pendingStones,0);assert.ok(q.s.stones.every(p=>!p.active));
});
test('priority changes choose actual shots, reevaluate new threats, and respect range',()=>{
  const {s}=arena();s.units.active.fill(0);s.free=Array.from({length:C.capacity},(_,i)=>C.capacity-1-i);s.alive=0;const b=s.add('archer',8,8);s.rebuildOccupancy();
  const make=(x,z,hp,ranged=false)=>{s.spawn(false,false,ranged);const i=s.units.active.findLastIndex(Boolean);s.units.x[i]=x;s.units.z[i]=z;s.units.hp[i]=hp;s.units.maxHp[i]=hp;s.units.attack[i]=100;return i;};
  const close=make(8,6,100),strong=make(10,6,500),ranged=make(12,6,80,true),outside=make(1,1,9999,true);
  const fire=(mode,expected)=>{assert.ok(!s.setTargetPriority(b.id,mode).error);b.cooldown=0;const hp=s.units.hp[expected];s.tick(C.tick);assert.equal(b.target,expected);assert.equal(s.units.hp[expected],hp-C.buildings.archer.damage);};
  fire('nearest',close);fire('strongest',strong);fire('ranged',ranged);s.damageUnit(ranged,1e6);fire('ranged',close);assert.equal(s.units.hp[outside],9999);
  s.spawn(false,false,true);s.units.x[ranged]=9;s.units.z[ranged]=6;s.units.hp[ranged]=100;b.cooldown=0;s.tick(C.tick);assert.equal(b.target,ranged);
});
test('priority command validates atomically and does not reset attack cooldown',()=>{
  const s=new Kingdom(),b=s.buildings.find(b=>b.type==='archer');b.cooldown=.5;const before=s.serialize();for(const [id,p] of [[b.id,'toString'],[s.keep.id,'nearest'],[999,'nearest']])assert.ok(s.setTargetPriority(id,p).error);assert.deepEqual(s.serialize().buildings,before.buildings);
  assert.ok(!s.setTargetPriority(b.id,'ranged').error);assert.equal(b.cooldown,.5);s.startWave();assert.ok(!s.setTargetPriority(b.id,'strongest').error);s.finish(false);assert.ok(s.setTargetPriority(b.id,'nearest').error);assert.equal(b.targetPriority,'strongest');
});
test('optional v2 priority migrates, roundtrips, and survives fusion and movement',()=>{
  const s=new Kingdom(),[a,b]=s.buildings.filter(b=>b.type==='archer');const old=s.serialize();for(const b of old.buildings)delete b.targetPriority;assert.equal(new Kingdom(old).byId(a.id).targetPriority,'keep');
  s.setTargetPriority(a.id,'ranged');s.setTargetPriority(b.id,'strongest');s.fuse(a.id,b.id);assert.equal(a.targetPriority,'ranged');s.move(a.id,9,9,0);assert.equal(new Kingdom(s.serialize()).byId(a.id).targetPriority,'ranged');
  const invalid=s.serialize();invalid.buildings.find(b=>b.id===a.id).targetPriority='__proto__';assert.throws(()=>new Kingdom(invalid));
});
test('twenty waves contain exact siege and ranged quotas with no overlapping roles',()=>{
  for(let wave=1;wave<=C.maxWaves;wave++){const s=new Kingdom();s.wave=wave;s.running=true;s.startWave();const count={boss:0,siege:0,ranged:0,normal:0},spawn=s.spawn.bind(s);s.spawn=(b,g,r)=>{assert.ok(!(g&&r));assert.ok(!(b&&(g||r)));count[b?'boss':g?'siege':r?'ranged':'normal']++;return spawn(b,g,r);};
    for(let n=0;n<4000&&s.spawned<s.waveConfig.count+Number(s.waveConfig.boss);n++){s.tick(C.tick);s.units.active.fill(0);s.alive=0;s.free=Array.from({length:C.capacity},(_,i)=>C.capacity-1-i);s.events.length=0;}
    assert.equal(count.ranged,s.waveConfig.rangedCount);assert.equal(count.siege,s.waveConfig.siegeCount);assert.equal(count.boss,Number(s.waveConfig.boss));assert.equal(count.ranged+count.siege+count.normal,s.waveConfig.count);
  }
});
test('warning and projectile renderer uses bounded batches and never changes combat',()=>{
  const {s}=arena();s.tick(C.tick);const fx=new EnemyEffects(new THREE.Scene()),before=s.serialize();fx.update(s);assert.equal(fx.rings.count,1);assert.deepEqual(s.serialize().buildings,before.buildings);assert.equal(fx.stones.count,0);
  until(s,()=>s.pendingStones===1);fx.update(s);assert.equal(fx.stones.count,1);assert.ok(fx.stones.instanceMatrix.array.every(Number.isFinite));s.finish(false);fx.update(s);assert.equal(fx.rings.count,0);assert.equal(fx.stones.count,0);
});
