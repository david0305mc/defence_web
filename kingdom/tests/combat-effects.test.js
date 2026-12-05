import test from 'node:test';
import assert from 'node:assert/strict';
import * as THREE from '../dist/vendor/three.module.js';
import {CombatEffects,COMBAT_FX,hitStrength,recoilDistance} from '../dist/combat-effects.js';
import {CannonAudio} from '../dist/combat-audio.js';
import {Kingdom} from '../dist/simulation.js';
import {BattleFixture} from '../dist/benchmark.js';

test('damage feedback records the hit and resets when the enemy slot is reused',()=>{
  const s=new Kingdom();s.spawn();const i=s.units.active.findIndex(Boolean);s.time=10;s.damageUnit(i,1);
  assert.equal(s.units.lastHit[i],10);assert.equal(hitStrength(10,s.units.lastHit[i]),1);
  assert.equal(hitStrength(10.3,s.units.lastHit[i]),0);
  s.damageUnit(i,99999);s.spawn();assert.equal(s.units.lastHit[i],-1);assert.equal(hitStrength(10,s.units.lastHit[i]),0);
  assert.ok(!JSON.stringify(s.serialize()).includes('lastHit'));
});
test('a mass casualty cannon volley retains its firing event and source building',()=>{
  const f=new BattleFixture('splash'),s=f.sim;s.events.length=0;
  for(let i=0;i<500;i++){s.units.x[i]=10;s.units.z[i]=7;s.units.hp[i]=1;}
  for(const b of s.buildings)b.cooldown=0;
  s.tick(1/30);
  assert.ok(s.kills>100);assert.ok(s.events.length<=140);
  const shot=s.events.find(e=>e.kind==='cannon');assert.ok(shot);assert.equal(s.byId(shot.buildingId).type,'cannon');
});
test('effects stay bounded and reuse geometry, materials and slots across bursts',()=>{
  const scene=new THREE.Scene(),fx=new CombatEffects(scene),geometry=fx.flash.mesh.geometry,material=fx.flash.mesh.material;
  for(let i=0;i<1000;i++){fx.cannon(0,1.5,0,4,4,2.32);fx.death(4,4);}
  assert.ok(fx.stats().active<=fx.stats().capacity);assert.equal(scene.children.length,7);assert.ok(fx.stats().dropped>0);
  fx.update(1/60);for(let i=0;i<50;i++)fx.update(1/30);
  assert.equal(fx.stats().active,0);fx.cannon(0,1.5,0,4,4,2.32);fx.update(1/60);
  assert.ok(fx.stats().active>0);assert.equal(fx.flash.mesh.geometry,geometry);assert.equal(fx.flash.mesh.material,material);
  fx.clear();assert.equal(fx.stats().active,0);assert.equal(fx.flash.mesh.count,0);fx.dispose();assert.equal(scene.children.length,0);
});
test('new effects survive their first frame and recoil returns to rest',()=>{
  const fx=new CombatEffects(new THREE.Scene());fx.cannon(0,1.5,0,0,0,2.32);fx.update(.15);
  assert.ok(fx.flash.mesh.count>0);assert.ok(Array.from(fx.flash.mesh.instanceMatrix.array).every(Number.isFinite));
  assert.equal(recoilDistance(-1),0);assert.ok(recoilDistance(.04)>0);assert.equal(recoilDistance(COMBAT_FX.recoilSeconds),0);fx.dispose();
});
test('disabling or saturating presentation does not alter combat, resources or rewards',()=>{
  for(const scenario of ['splash','archer']){
  const a=new BattleFixture(scenario,7),b=new BattleFixture(scenario,7),fx=new CombatEffects(new THREE.Scene());
  for(let tick=0;tick<600;tick++){
    a.tick();b.tick();fx.enabled=tick%2===0;
    for(const e of a.sim.events){if(e.kind==='cannon')fx.cannon(e.from.x,1,e.from.z,e.x,e.z,2);if(e.kind==='archer')fx.arrow(e.from.x,2.3,e.from.z,e.x,e.z);if(e.type==='death')fx.death(e.x,e.z);}
    fx.update(1/30);a.sim.events.length=0;b.sim.events.length=0;
  }
  assert.deepEqual(a.sim.units,b.sim.units);assert.deepEqual(a.sim.resources,b.sim.resources);assert.equal(a.sim.kills,b.sim.kills);fx.dispose();
  }
});
test('a visible cannon shell travels from muzzle to impact with a trailing arc',()=>{
  const fx=new CombatEffects(new THREE.Scene()),matrix=new THREE.Matrix4(),position=new THREE.Vector3();
  fx.cannon(0,1.5,0,8,0,2);fx.update(.15);
  assert.equal(fx.shells.count,1);assert.equal(fx.tails.count,3);assert.equal(fx.ring.count,0);
  fx.shells.getMatrixAt(0,matrix);position.setFromMatrixPosition(matrix);assert.equal(position.x,0);
  const p=fx.projectiles.find(p=>p.active),half=p.duration/2;
  fx.update(half);fx.shells.getMatrixAt(0,matrix);position.setFromMatrixPosition(matrix);
  assert.ok(Math.abs(position.x-4)<.001);assert.ok(position.y>1.5);
  const tailPosition=new THREE.Vector3();fx.tails.getMatrixAt(0,matrix);tailPosition.setFromMatrixPosition(matrix);assert.ok(tailPosition.x<position.x);
  assert.equal(fx.ring.count,0);fx.update(half+.001);
  assert.equal(fx.projectileCount,0);assert.equal(fx.shells.count,0);assert.equal(fx.ring.count,1);
  assert.equal(fx.ring.items[fx.ring.active[0]].x,8);
  fx.cannon(0,1,0,2,2,2);fx.clear();fx.update(1);assert.equal(fx.stats().active,0);fx.dispose();
});

test('arrows face their flight direction and produce a small impact only on arrival',()=>{
  const fx=new CombatEffects(new THREE.Scene()),matrix=new THREE.Matrix4(),position=new THREE.Vector3(),direction=new THREE.Vector3();
  fx.arrow(0,2.3,0,8,0);fx.update(.15);assert.equal(fx.arrows.shafts.count,1);assert.equal(fx.flash.count,0);
  const p=fx.arrows.items.find(p=>p.active);fx.update(p.duration/2);
  fx.arrows.heads.getMatrixAt(0,matrix);position.setFromMatrixPosition(matrix);direction.set(0,0,1).transformDirection(matrix);
  assert.ok(Math.abs(position.x-4)<.001);assert.ok(direction.x>.9);assert.ok(direction.y<0);
  fx.update(p.duration/2+.001);assert.equal(fx.arrows.count,0);assert.equal(fx.flash.count,4);assert.equal(fx.ring.count,0);
  fx.update(1);assert.equal(fx.stats().active,0);fx.dispose();
});

test('arrow volleys reuse a bounded pool without consuming cannon capacity or leaving stale impacts',()=>{
  const scene=new THREE.Scene(),fx=new CombatEffects(scene),geometry=fx.arrows.heads.geometry;
  for(let i=0;i<500;i++)fx.arrow(0,2.3,0,5,5);
  assert.equal(fx.arrows.count,COMBAT_FX.arrowCapacity);assert.equal(fx.arrows.dropped,500-COMBAT_FX.arrowCapacity);
  fx.cannon(0,1,0,5,5,2);assert.equal(fx.projectileCount,1);assert.ok(fx.stats().active<=fx.stats().capacity);
  fx.clear();fx.update(1);assert.equal(fx.stats().active,0);
  fx.arrow(0,2.3,0,0,0);fx.update(.15);assert.ok(Array.from(fx.arrows.heads.instanceMatrix.array).every(Number.isFinite));
  assert.equal(fx.arrows.heads.geometry,geometry);fx.dispose();assert.equal(scene.children.length,0);
});

test('cannon audio rate limits voices, disconnects them and obeys mute',()=>{
  const parameter=()=>({setValueAtTime(v){this.value=v;},exponentialRampToValueAtTime(v){this.value=v;},cancelScheduledValues(){}});
  const nodes=[];const node=()=>{const n={frequency:parameter(),gain:parameter(),connect(){},disconnect(){this.disconnected=true;},start(){},stop(){}};nodes.push(n);return n;};
  const c={sampleRate:100,currentTime:0,state:'running',createBuffer:()=>({getChannelData:()=>new Float32Array(20)}),createOscillator:node,createGain:node,createBufferSource:node,createBiquadFilter:node,destination:{}};
  const audio=new CannonAudio(c);assert.ok(audio.play());assert.equal(audio.play(),false);
  for(let i=1;i<4;i++){c.currentTime=i*.1;assert.ok(audio.play());}c.currentTime=1;assert.equal(audio.play(),false);
  audio.stop();for(const v of audio.voices){assert.equal(v.gain.gain.value,0);assert.equal(v.noiseGain.gain.value,0);}
  for(const v of [...audio.voices])v.bass.onended();assert.equal(audio.active,0);assert.ok(nodes.every(n=>n.disconnected));
  c.state='suspended';assert.equal(audio.play(),false);
});
