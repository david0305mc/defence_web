import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {RetaliationRoutes} from '../dist/retaliation-routes.js';

function arena(){const s=new Kingdom(null,{random:()=>.5});s.buildings=s.buildings.filter(b=>b.type==='keep');s.territory=10;s.resources={gold:10000,wood:10000,stone:10000};s.rebuildOccupancy();return s;}
function battle(){const s=arena(),b=s.add('archer',5,5);s.rebuildOccupancy();s.running=true;s.startWave();s.spawnTimer=Infinity;s.spawned=s.waveConfig.count;const i=s.free.at(-1);s.spawn();s.units.x[i]=8;s.units.z[i]=4;s.units.hp[i]=s.units.maxHp[i]=10000;b.cooldown=100;return {s,b,i};}
function advance(s,seconds){for(let t=0;t<seconds;t+=C.tick){s.tick(C.tick);s.events.length=0;}}

test('all entrance borders and multi-cell footprints reject construction atomically',()=>{
  const s=arena();for(const [type,x,z] of [['archer',2,12],['wall',22,12],['archer',12,2],['archer',12,22],['mine',21,5],['mine',5,21]]){
    const resources={...s.resources},occupancy=s.occupancy.slice(),count=s.buildings.length;
    assert.match(s.build(type,x,z).error,/진입로/);assert.deepEqual(s.resources,resources);assert.deepEqual(s.occupancy,occupancy);assert.equal(s.buildings.length,count);
  }
  for(const [x,z] of [[3,3],[21,3],[3,21],[21,21]])assert.ok(s.build('archer',x,z).building);
  assert.ok(s.build('mine',20,5).building);
});
test('failed movement preserves building identity, growth, resources and occupancy',()=>{
  const s=arena(),b=s.build('archer',5,5).building;s.upgrade(b.id);const before={...b},cells=s.occupancy.slice(),resources={...s.resources};
  assert.match(s.move(b.id,2,5,1).error,/진입로/);assert.deepEqual(b,before);assert.deepEqual(s.occupancy,cells);assert.deepEqual(s.resources,resources);
});
test('legacy border buildings survive v1/v2 load, repair, upgrade, fusion and free move out',()=>{
  const original=arena(),a=original.add('archer',2,5),m=original.add('archer',3,5);original.rebuildOccupancy();
  for(const version of [1,2]){const save=original.serialize();save.saveVersion=version;const s=new Kingdom(save),b=s.byId(a.id);assert.equal(b.x,2);
    b.hp=10;assert.deepEqual(s.repair(b.id),{});assert.deepEqual(s.upgrade(b.id),{});assert.ok(s.fuse(b.id,m.id).building);const hp=b.hp,rank=b.rank,level=b.level,resources={...s.resources};
    assert.ok(s.move(b.id,5,5,0).building);assert.equal(b.hp,hp);assert.equal(b.rank,rank);assert.equal(b.level,level);assert.deepEqual(s.resources,resources);assert.match(s.move(b.id,2,5,0).error,/진입로/);
  }
});
test('actual tower hit provokes ordinary enemy and it reaches and damages the side tower',()=>{
  const {s,b,i}=battle();b.cooldown=0;s.tick(C.tick);assert.equal(s.units.retaliateTarget[i],b.id);b.cooldown=100;advance(s,5);
  assert.ok(b.hp<b.maxHp);assert.equal(s.keep.hp,s.keep.maxHp);assert.equal(s.occupancy[Math.round(s.units.z[i])*C.size+Math.round(s.units.x[i])],0);
});
test('attacker lock cannot be refreshed or switched; timeout and cooldown resume keep advance',()=>{
  const {s,b,i}=battle(),other=s.add('cannon',7,5);other.cooldown=100;s.rebuildOccupancy();s.damageUnit(i,1,b.id);const until=s.units.retaliateUntil[i];
  s.time=2;s.damageUnit(i,1,other.id);s.damageUnit(i,1,b.id);assert.equal(s.units.retaliateTarget[i],b.id);assert.equal(s.units.retaliateUntil[i],until);
  s.time=until;s.tick(C.tick);assert.equal(s.units.retaliateTarget[i],0);s.damageUnit(i,1,b.id);assert.equal(s.units.retaliateTarget[i],0);
  s.time=s.units.retaliateReadyAt[i];s.damageUnit(i,1,other.id);assert.equal(s.units.retaliateTarget[i],other.id);
});
test('sealed or destroyed target abandons retaliation without crossing buildings',()=>{
  const {s,b,i}=battle();for(const [x,z] of [[4,5],[6,5],[5,4],[5,6]])s.add('wall',x,z);s.rebuildOccupancy();s.damageUnit(i,1,b.id);s.tick(C.tick);assert.equal(s.units.retaliateTarget[i],0);
  for(let tick=0;tick<180;tick++){s.tick(C.tick);assert.equal(s.occupancy[Math.round(s.units.z[i])*C.size+Math.round(s.units.x[i])],0);}
  const other=battle();other.s.damageUnit(other.i,1,other.b.id);other.s.damageBuilding(other.b,other.b.hp);other.s.tick(C.tick);assert.equal(other.s.units.retaliateTarget[other.i],0);
});
test('skills, barracks, distant hits and special roles do not provoke; recycled slots reset',()=>{
  const {s,b,i}=battle();s.damageUnit(i,1);assert.equal(s.units.retaliateTarget[i],0);
  const barracks=s.add('barracks',7,6);s.rebuildOccupancy();s.damageUnit(i,1,barracks.id);assert.equal(s.units.retaliateTarget[i],0);
  s.units.x[i]=20;s.damageUnit(i,1,b.id);assert.equal(s.units.retaliateTarget[i],0);s.units.x[i]=8;
  for(const role of ['boss','siege','ranged']){s.units[role][i]=1;s.damageUnit(i,1,b.id);assert.equal(s.units.retaliateTarget[i],0);s.units[role][i]=0;}
  s.damageUnit(i,1,b.id);assert.equal(s.units.retaliateTarget[i],b.id);s.damageUnit(i,100000);s.spawn();assert.equal(s.units.retaliateTarget[i],0);assert.equal(s.units.retaliateUntil[i],0);assert.equal(s.units.retaliateReadyAt[i],0);
});
test('shared fields reuse occupancy revisions, enforce rebuild budget and never use stale routes',()=>{
  const routes=new RetaliationRoutes(25,C.retaliation),occupancy=new Int32Array(625),a={id:1,x:5,z:5},b={id:2,x:15,z:5};occupancy[130]=1;occupancy[140]=2;
  routes.beginTick();const route=routes.get(a,1,occupancy,1);for(let i=0;i<2000;i++)assert.equal(routes.get(a,1,occupancy,1),route);assert.equal(routes.buildCount,1);
  routes.get(b,1,occupancy,1);occupancy[129]=3;assert.equal(routes.get(a,1,occupancy,2),null);
  routes.beginTick();const fresh=routes.get(a,1,occupancy,2);assert.equal(fresh.distance[129],-1);assert.equal(routes.buildCount,3);
});
