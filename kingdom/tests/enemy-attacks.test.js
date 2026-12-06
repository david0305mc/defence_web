import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';

function arena(type='wall',siege=false,boss=false){
  const s=new Kingdom(null,{random:()=>.5});s.buildings=s.buildings.filter(b=>b.type==='keep');
  const b=type==='keep'?s.keep:s.add(type,12,8);s.rebuildOccupancy();s.updateField();s.running=true;s.auto=false;s.startWave();s.spawnTimer=Infinity;s.spawned=s.waveConfig.count;
  s.spawn(boss,siege);const i=s.units.active.findIndex(Boolean);s.units.x[i]=b.x;s.units.z[i]=b.z-1;
  // Force the contact edge, independently of the route's preference for a gap.
  s.directions[(b.z-1)*C.size+b.x]=b.z*C.size+b.x;
  return {s,b,i};
}
test('ordinary enemy stops, faces and strikes a building at its attack cadence',()=>{
  const {s,b,i}=arena();const u=s.units,hp=b.hp,z=u.z[i];s.tick(C.tick);
  assert.equal(hp-b.hp,C.monster.damage);assert.equal(u.attacking[i],1);assert.equal(u.z[i],z);assert.equal(u.facing[i],0);assert.ok(Math.abs(u.lastAttack[i]-s.time)<1e-6);assert.equal(b.lastHit,s.time);
  for(let n=0;n<28;n++)s.tick(C.tick);assert.equal(hp-b.hp,C.monster.damage);
  for(let n=0;n<4;n++)s.tick(C.tick);assert.equal(hp-b.hp,2*C.monster.damage);
});
test('siege wall bonus is restricted to walls; boss keeps its original damage',()=>{
  for(const [type,siege,boss,mult] of [['wall',true,false,6],['archer',true,false,2],['keep',true,false,2],['wall',false,true,7]]){
    const {s,b,i}=arena(type,siege,boss),hp=b.hp;s.tick(C.tick);assert.equal(hp-b.hp,C.monster.damage*mult);
    assert.ok(Math.abs(s.units.attack[i]-(siege?C.siegeMonster.attackInterval:C.monster.attackInterval))<1e-6);
  }
});
test('siege moves slowly, has extra health and remains affected by frost',()=>{
  const sample=(siege,slow)=>{const {s,i}=arena('wall',siege);s.units.x[i]=12;s.units.z[i]=2;if(slow){s.units.slow[i]=2;s.units.slowFactor[i]=.18;}const x=s.units.x[i],z=s.units.z[i];s.tick(C.tick);return {distance:Math.hypot(s.units.x[i]-x,s.units.z[i]-z),hp:s.units.maxHp[i]};};
  const normal=sample(false,false),siege=sample(true,false),slow=sample(true,true);
  assert.ok(Math.abs(siege.distance/normal.distance-C.specialMonsterBase.speed*.6/C.monster.speed)<.001);assert.ok(Math.abs(slow.distance/siege.distance-.18)<.001);assert.equal(siege.hp,C.specialMonsterBase.hp*3);
});
test('all twenty waves replace exactly the announced count; bosses are separate',()=>{
  for(let wave=1;wave<=C.maxWaves;wave++){
    const s=new Kingdom(null,{random:()=>.5});s.wave=wave;s.running=true;s.startWave();let siege=0,boss=0,ordinary=0;
    const original=s.spawn.bind(s);s.spawn=(b,g)=>{if(b)boss++;else if(g)siege++;else ordinary++;return original(b,g);};
    // Capture actual schedule without letting units move, attack or die.
    for(let n=0;n<4000&&s.spawned<s.waveConfig.count+Number(s.waveConfig.boss);n++){s.tick(C.tick);s.units.active.fill(0);s.alive=0;s.free=Array.from({length:C.capacity},(_,i)=>C.capacity-1-i);s.events.length=0;}
    assert.equal(siege,s.waveConfig.siegeCount);assert.equal(boss,Number(s.waveConfig.boss));assert.equal(ordinary+siege,s.waveConfig.count);
    if(wave<3)assert.equal(siege,0);
  }
});
test('slot reuse resets attack presentation and siege identity; reward settles once',()=>{
  const {s,b,i}=arena('wall',true);s.tick(C.tick);const gold=s.resources.gold,generation=s.units.generation[i];s.damageUnit(i,1e6);s.damageUnit(i,1e6);assert.equal(s.resources.gold,gold+C.monster.gold*3);
  s.spawn();assert.equal(s.units.generation[i],generation+1);assert.equal(s.units.siege[i],0);assert.equal(s.units.attacking[i],0);assert.ok(s.units.lastAttack[i]<0);assert.equal(s.units.attack[i],0);
  const save=s.serialize();assert.equal(Object.hasOwn(save.buildings.find(v=>v.id===b.id),'lastHit'),false);const restored=new Kingdom(save);assert.equal(restored.byId(b.id).hp,b.hp);assert.equal(restored.byId(b.id).lastHit,undefined);
});
test('siege breaks a sealed wall then advances without entering a live footprint',()=>{
  const s=new Kingdom(null,{random:()=>.5});s.buildings=s.buildings.filter(b=>b.type==='keep');
  for(let x=10;x<=14;x++){s.add('wall',x,10);s.add('wall',x,14);}for(let z=11;z<=13;z++){s.add('wall',10,z);s.add('wall',14,z);}s.rebuildOccupancy();s.updateField();s.running=true;s.startWave();s.spawnTimer=Infinity;s.spawned=s.waveConfig.count;s.spawn(false,true);const i=s.units.active.findIndex(Boolean);s.units.x[i]=12;s.units.z[i]=8;
  for(let n=0;n<900;n++){s.tick(C.tick);assert.equal(s.occupancy[Math.round(s.units.z[i])*C.size+Math.round(s.units.x[i])],0);}
  assert.ok(s.buildings.some(b=>b.type==='wall'&&b.hp===0));assert.ok(s.units.z[i]>9.5);assert.ok(s.keep.hp<s.keep.maxHp);
});
test('destroyed structures stop taking damage; repairs clear critical health condition',()=>{
  const {s,b}=arena();s.damageBuilding(b,1e6);const count=s.events.filter(e=>e.type==='ruin').length;s.tick(C.tick);s.damageBuilding(b,15);assert.equal(s.events.filter(e=>e.type==='ruin').length,count);assert.equal(b.hp,0);
  assert.match(s.repair(b.id).error,/준비/);s.finish(false);s.continue();assert.ok(!s.repair(b.id).error);assert.equal(b.hp,b.maxHp);assert.equal(s.occupancy[b.z*C.size+b.x],b.id);
});
