import test from 'node:test';
import assert from 'node:assert/strict';
import * as THREE from '../dist/vendor/three.module.js';
import {CONFIG as C} from '../dist/config.js';
import {Kingdom} from '../dist/simulation.js';
import {EnemyEffects} from '../dist/enemy-effects.js';

function arena(wave){const s=new Kingdom(null,{random:()=>.5,heroEnabled:false});s.wave=wave;s.buildings=s.buildings.filter(b=>b.type==='keep');const wall=s.add('wall',12,8);s.rebuildOccupancy();s.running=true;s.auto=false;s.startWave();s.spawned=s.waveSpawns.length;s.spawnTimer=Infinity;const i=s.free.at(-1);s.spawn(true);s.units.x[i]=12;s.units.z[i]=7;s.units.specialCooldown[i]=0;return {s,i,wall};}
function ticks(s,n){for(let t=0;t<n;t++)s.tick(C.tick);}

test('each boss wave selects its own pattern and warnings; pooled slots reset every field',()=>{
  for(const wave of [5,10,15,20]){const {s,i,wall}=arena(wave);assert.equal(s.units.bossKind[i],wave/5);assert.ok(s.bosses.start(i,wall.x,wall.z,wall.id));const d=s.bosses.definition(i);assert.equal(s.bosses.duration(i),d.windup);assert.equal(s.bosses.count(i,true),[1,3,2,5][wave/5-1]);s.damageUnit(i,1e6);s.spawn();for(const key of ['bossKind','bossStage','bossTargets','bossDX','bossDZ','bossX2','bossZ2','cast'])assert.equal(s.units[key][i],0,key);}
});
test('wave 5 preserves a single delayed heavy slam and its cooldown',()=>{
  const {s,i,wall}=arena(5);s.bosses.start(i,12,8,wall.id);ticks(s,44);assert.equal(wall.hp,wall.maxHp);ticks(s,2);assert.equal(wall.maxHp-wall.hp,180);assert.equal(s.events.filter(e=>e.type==='slam').length,1);assert.ok(s.units.specialCooldown[i]>5.9);
});
test('wave 10 sends three timed impacts forward while a side position is safe',()=>{
  const {s,i,wall}=arena(10),side=s.add('wall',15,8);s.rebuildOccupancy();s.bosses.start(i,12,8,wall.id);ticks(s,47);assert.equal(wall.hp,wall.maxHp);ticks(s,45);const hits=s.events.filter(e=>e.type==='slam');assert.equal(hits.length,3);assert.deepEqual(hits.map(e=>e.x),[12,12,12]);assert.ok(Math.abs(hits[1].z-hits[0].z-1.8)<1e-6);assert.ok(Math.abs(hits[2].z-hits[1].z-1.8)<1e-6);assert.equal(side.hp,side.maxHp);assert.equal(s.units.bossStage[i],0);assert.ok(s.units.specialCooldown[i]>0);
});
test('wave 15 locks two targets, does not track moved towers and never double-hits overlap',()=>{
  const {s,i,wall}=arena(15),tower=s.add('archer',13,8);tower.cooldown=100;s.rebuildOccupancy();s.bosses.start(i,12,8,wall.id);assert.equal(s.bosses.x(i,1),13);const hp=wall.hp;ticks(s,59);assert.equal(wall.hp,hp);ticks(s,2);assert.equal(hp-wall.hp,150);assert.equal(tower.maxHp-tower.hp,150);assert.equal(s.events.filter(e=>e.type==='slam').length,2);
  const a=arena(15),t=a.s.add('archer',14,8);t.cooldown=100;a.s.rebuildOccupancy();a.s.bosses.start(a.i,12,8,a.wall.id);t.x=19;a.s.rebuildOccupancy();ticks(a.s,61);assert.equal(t.hp,t.maxHp);assert.equal(a.s.bosses.x(a.i,1),14);
});
test('wave 20 rotates the second warning and limits a large building to one hit per beat',()=>{
  const {s,i}=arena(20);s.bosses.start(i,12,12,s.keep.id);assert.equal(s.bosses.x(i,1),14.3);assert.equal(s.bosses.z(i,1),12);ticks(s,59);assert.equal(s.keep.hp,s.keep.maxHp);ticks(s,2);assert.equal(s.keep.maxHp-s.keep.hp,100);assert.equal(s.units.bossStage[i],1);assert.ok(s.bosses.x(i,1)>12&&s.bosses.z(i,1)>12);ticks(s,36);assert.equal(s.keep.maxHp-s.keep.hp,200);assert.equal(s.events.filter(e=>e.type==='slam').length,10);
});
test('death or stun cancels pending beats; retry starts with fresh boss state',()=>{
  for(const wave of [10,20])for(const cancel of ['death','stun']){const {s,i,wall}=arena(wave);s.bosses.start(i,12,8,wall.id);ticks(s,Math.ceil(s.bosses.definition(i).windup/C.tick)+1);const n=s.events.filter(e=>e.type==='slam').length;if(cancel==='death')s.damageUnit(i,1e6);else s.units.stun[i]=4;ticks(s,50);assert.equal(s.events.filter(e=>e.type==='slam').length,n);s.finish(false);s.continue();assert.equal(s.units.active[i],0);s.startWave();s.spawn(true);assert.equal(s.units.bossStage[i],0);assert.equal(s.units.cast[i],0);}
});
test('warning circles use the same centers and radii as damage, and clear on death',()=>{
  const fx=new EnemyEffects(new THREE.Scene()),m=new THREE.Matrix4();
  for(const wave of [5,10,15,20]){const {s,i,wall}=arena(wave);s.bosses.start(i,12,8,wall.id);fx.update(s);assert.equal(fx.rings.count,s.bosses.count(i,true));for(let n=0;n<fx.rings.count;n++){fx.rings.getMatrixAt(n,m);assert.ok(Math.abs(m.elements[12]-(s.bosses.x(i,n)-12)*C.cellSize)<1e-5);assert.ok(Math.abs(m.elements[14]-(s.bosses.z(i,n)-12)*C.cellSize)<1e-5);assert.ok(Math.abs(m.elements[0]-s.bosses.definition(i).radius*C.cellSize)<1e-5);}s.damageUnit(i,1e6);fx.update(s);assert.equal(fx.rings.count,0);}
});
