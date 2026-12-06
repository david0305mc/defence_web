import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {HeroView} from '../dist/hero-view.js';
import {DUELIST_PARTS,RANGER_PARTS} from '../dist/hero-models.js';
import * as THREE from '../dist/vendor/three.module.js';
function arena(id='duelist'){const s=new Kingdom();s.buildings=s.buildings.filter(b=>b.type==='keep');s.keep.x=18;s.keep.z=18;s.rebuildOccupancy();s.infantry.tick(0);s.selectHero(id);const h=s.hero;h.autoSkills=false;h.x=h.goalX=8;h.z=h.goalZ=8;h.revision=-1;h.ensureField();s.state='battle';s.running=true;s.spawnTimer=Infinity;return s;}
function enemy(s,x=8,z=8.8,hp=1000){const i=s.free.at(-1);s.spawn();s.units.x[i]=x;s.units.z[i]=z;s.units.hp[i]=s.units.maxHp[i]=hp;s.indexUnits();return i;}
function view(s){const scene=new THREE.Scene(),v=new HeroView(scene),camera=new THREE.PerspectiveCamera();v.update(s,camera,0);return {scene,v,camera};}
function frame(s,v,camera,dt){s.time+=dt;s.hero.tick(dt);v.update(s,camera,dt);}

test('a killing swing retains its attack facing through recovery while simulation immediately finds the next enemy',()=>{
 const s=arena(),h=s.hero,a=enemy(s,8,8.8,1),b=enemy(s,10.8,8),{v,camera}=view(s);h.tick(C.tick);v.update(s,camera,C.tick);const facing=h.attackFacing,start=h.lastAttack;
 for(let n=0;n<6;n++)frame(s,v,camera,C.tick);assert.equal(s.units.active[a],0);assert.equal(h.target,b);assert.equal(h.lastAttack,start);assert.notEqual(h.facing,facing);assert.ok(Math.abs(v.displayFacing-facing)<.02);
 const previous=v.displayFacing;frame(s,v,camera,.1);assert.ok(Math.abs(v.displayFacing-previous)<=C.heroPresentation.turnRate*.1+1e-8);
 for(let n=0;n<15;n++){const before=v.displayFacing;frame(s,v,camera,C.tick);assert.ok(Math.abs(v.displayFacing-before)<=C.heroPresentation.turnRate*C.tick+1e-8);}
});
test('manual movement cancels the finishing pose immediately without view changing combat state',()=>{
 const s=arena(),h=s.hero;enemy(s);h.tick(C.tick);const {v,camera}=view(s);assert.ok(h.lastAttack>=0);assert.deepEqual(s.moveHero(6,8),{});assert.ok(h.lastAttack<0);frame(s,v,camera,C.tick);const before=JSON.stringify({...h,sim:null});v.update(s,camera,.016);assert.equal(JSON.stringify({...h,sim:null}),before);assert.ok(v.displayFacing<0);
});
test('cast snapshots retain every simultaneous skill and fixed impact coordinates after slot recycling',()=>{
 const s=arena(),h=s.hero,i=enemy(s,8,8.8,20);h.acquire();h.cast('e');h.cast('r');h.cast('q');assert.equal(s.units.active[i],0);for(const key of ['q','e','r'])assert.equal(h.skillCasts[key].serial,1);const coords=Array.from(h.skillCasts.q.points),serial=h.skillCasts.q.serial;assert.ok(h.cast('q').error);assert.equal(h.skillCasts.q.serial,serial);assert.equal(enemy(s,22,22),i);assert.deepEqual(Array.from(h.skillCasts.q.points),coords);assert.equal(h.skillCasts.q.count,1);
});
test('attack motion captures accelerated windup and does not restart it on a render frame',()=>{
 const s=arena(),h=s.hero;enemy(s);h.cast('r');h.tick(C.tick);assert.equal(h.attackWindup,h.config.windup/h.config.r.attackSpeed);const {v,camera}=view(s),windup=h.windup,at=h.lastAttack;for(let j=0;j<10;j++)v.update(s,camera,1/144);assert.equal(h.windup,windup);assert.equal(h.lastAttack,at);
});
test('all QWER casts have distinct non-idle poses and visible effects with finite bounded instances',()=>{
 for(const id of ['duelist','ranger'])for(const key of ['q','w','e','r']){const s=arena(id),h=s.hero,i=enemy(s);h.acquire();const {scene,v,camera}=view(s),idle=Array.from(v.body.instanceMatrix.array);h.cast(key,{target:i,generation:s.units.generation[i]});s.time+=.16;v.update(s,camera,.08);assert.notDeepEqual(Array.from(v.body.instanceMatrix.array),idle,`${id} ${key} pose`);assert.ok(v.effects.batches.some(m=>m.count>0),`${id} ${key} effects`);assert.equal(scene.children.length,18);
  for(const m of [v.body,v.lenses,v.echoes,...v.effects.batches]){assert.ok(m.count<=m.instanceMatrix.count);assert.ok(m.instanceMatrix.array.every(Number.isFinite));}
 }
});
test('gold armor lenses and red cape use different silhouettes, with no allocation growth across casts',()=>{
 const s=arena(),h=s.hero;enemy(s);h.acquire();const {scene,v,camera}=view(s),objects=scene.children.slice(),geometries=objects.map(m=>m.geometry);assert.equal(v.body.count,DUELIST_PARTS.length);assert.equal(v.lenses.count,7);assert.notEqual(DUELIST_PARTS.length,RANGER_PARTS.length);
 for(let n=0;n<100;n++){for(const key of ['q','e','r']){h.cooldowns[key]=0;h.eTime=h.rTime=0;h.cast(key);}s.time+=.02;v.update(s,camera,.02);}assert.deepEqual(scene.children,objects);assert.deepEqual(scene.children.map(m=>m.geometry),geometries);assert.ok(v.effects.arcs.geometry.attributes.position.count>48);
});
test('presentation trails clear on death and revival while guardian field may persist',()=>{
 const s=arena('ranger'),h=s.hero;enemy(s);h.acquire();h.cast('q');h.cast('r');const {v,camera}=view(s);assert.ok(v.echoes.count>0);h.hurt(99999);s.time+=1;v.update(s,camera,.05);assert.equal(v.body.count,0);assert.equal(v.echoes.count,0);assert.ok(v.effects.batches.every(m=>m.count===0));h.respawn();assert.ok(h.skillCasts.q.at<0);assert.ok(h.lastShot<0);v.update(s,camera,.05);assert.equal(v.echoes.count,0);assert.ok(v.effects.batches.every(m=>m.count===0));
});
test('turning crosses the angle wrap by the shortest arc and frozen frames keep the same pose',()=>{
 const s=arena(),h=s.hero,{v,camera}=view(s);v.displayFacing=Math.PI-.02;h.facing=-Math.PI+.1;v.update(s,camera,.016);assert.ok(v.displayFacing>Math.PI-.02);assert.ok(v.displayFacing<Math.PI+.1);const before=Array.from(v.body.instanceMatrix.array);v.update(s,camera,0);assert.deepEqual(Array.from(v.body.instanceMatrix.array),before);
});
