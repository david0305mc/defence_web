import test from 'node:test';
import assert from 'node:assert/strict';
import * as THREE from '../dist/vendor/three.module.js';
import {Kingdom} from '../dist/simulation.js';
import {BattleFixture} from '../dist/benchmark.js';
import {DamageFeed,DamageFeedback,FEEDBACK,trailRatio} from '../dist/damage-feedback.js';
import {CombatOverlay} from '../dist/combat-overlay.js';

function enemy(){const s=new Kingdom();s.spawn();const i=s.units.active.findIndex(Boolean);s.units.hp[i]=s.units.maxHp[i]=100;return {s,i};}
test('damage feed records actual loss including lethal hits once and is not saved',()=>{
  const {s,i}=enemy();s.damageUnit(i,20);s.damageUnit(i,999);s.damageUnit(i,99);
  assert.equal(s.damageFeed.count,2);assert.equal(s.damageFeed.items[0].amount,20);assert.equal(s.damageFeed.items[1].amount,80);
  assert.equal(s.damageFeed.items[1].hp,0);assert.equal(s.kills,1);assert.ok(!JSON.stringify(s.serialize()).includes('damageFeed'));
});
test('damage numbers merge per enemy within a fixed window, then create a new total',()=>{
  const {s,i}=enemy(),m=new DamageFeedback();s.damageUnit(i,10);m.update(s,0);
  s.time=.1;s.damageUnit(i,15);m.update(s,.1);assert.equal(m.stats().numbers,1);assert.equal(m.numbers.find(n=>n.active).amount,25);
  s.time=.18;s.damageUnit(i,5);m.update(s,.18);assert.equal(m.stats().numbers,2);
  m.update(s,2);assert.equal(m.stats().numbers,0);
});
test('health trail catches up in 0.3 seconds and bars disappear without new hits',()=>{
  const {s,i}=enemy(),m=new DamageFeedback();s.damageUnit(i,25);m.update(s,0);const b=m.bars.find(b=>b.active);
  assert.equal(b.ratio,.75);assert.equal(trailRatio(b,0),1);assert.equal(trailRatio(b,.15),.875);assert.equal(trailRatio(b,.3),.75);
  s.time=.15;s.damageUnit(i,25);m.update(s,.15);assert.equal(b.trailFrom,.875);assert.equal(b.ratio,.5);
  m.update(s,3);assert.equal(m.stats().bars,0);
});
test('death and immediate slot reuse cannot transfer bars or merge damage to a new enemy',()=>{
  const {s,i}=enemy(),m=new DamageFeedback();const oldGeneration=s.units.generation[i];s.damageUnit(i,100);s.spawn();assert.equal(s.units.active[i],1);s.damageUnit(i,1);m.update(s,0);
  const numbers=m.numbers.filter(n=>n.active);assert.equal(numbers.length,2);assert.ok(numbers.some(n=>n.generation===oldGeneration&&n.amount===100));
  assert.ok(m.bars.filter(b=>b.active).every(b=>b.generation===s.units.generation[i]));
  s.damageUnit(i,9999);m.update(s,.1);assert.equal(m.stats().bars,0);
});
test('number toggle clears existing labels, drains muted hits and keeps health feedback',()=>{
  const {s,i}=enemy(),m=new DamageFeedback();s.damageUnit(i,10);m.update(s,0);m.setNumbersEnabled(false);assert.equal(m.stats().numbers,0);
  s.damageUnit(i,10);m.update(s,.1);assert.equal(s.damageFeed.count,0);assert.equal(m.stats().bars,1);assert.equal(m.stats().numbers,0);
  m.setNumbersEnabled(true);m.update(s,.2);assert.equal(m.stats().numbers,0);s.time=.3;s.damageUnit(i,10);m.update(s,.3);assert.equal(m.numbers.find(n=>n.active).amount,10);
});
test('mass area damage and undrained feed stay bounded without changing battle results',()=>{
  const a=new BattleFixture('splash',42),b=new BattleFixture('splash',42),m=new DamageFeedback();
  b.sim.damageFeed.record=()=>{};
  for(let i=0;i<500;i++){a.sim.damageUnit(i,1);b.sim.damageUnit(i,1);}m.update(a.sim,0);
  assert.equal(m.stats().bars,FEEDBACK.barCapacity);assert.equal(m.stats().numbers,FEEDBACK.numberCapacity);assert.equal(m.omittedNumbers,500-FEEDBACK.numberCapacity);
  for(let tick=0;tick<300;tick++){a.tick();b.tick();a.sim.events.length=0;b.sim.events.length=0;}
  assert.deepEqual(a.sim.units,b.sim.units);assert.deepEqual(a.sim.resources,b.sim.resources);assert.equal(a.sim.kills,b.sim.kills);
  const feed=new DamageFeed(2);for(let j=0;j<5;j++)feed.record(a.sim.units,0,1,10,0);assert.equal(feed.count,2);assert.equal(feed.dropped,3);
  m.clear();assert.equal(m.stats().bars,0);assert.equal(m.stats().numbers,0);
});
test('canvas overlay projects pooled bars/numbers, respects toggle and resizes for mobile',()=>{
  const calls=[],ctx={setTransform(){},clearRect(){},fillRect(...args){calls.push(args);},strokeText(){},fillText(text){calls.push(text);}};
  const canvas={getContext:()=>ctx},view=new CombatOverlay(canvas),camera=new THREE.OrthographicCamera(-25,25,25,-25,.1,250);camera.position.set(30,37,34);camera.lookAt(0,0,0);camera.updateMatrixWorld();
  view.resize(390,844,3);assert.equal(canvas.width,624);const {s,i}=enemy();s.units.x[i]=12;s.units.z[i]=12;s.damageUnit(i,25);view.render(s,camera,0);
  assert.equal(view.drawnBars,1);assert.equal(view.drawnNumbers,1);assert.ok(calls.includes('25'));assert.ok(calls.filter(Array.isArray).flat().every(Number.isFinite));
  view.model.setNumbersEnabled(false);view.render(s,camera,.1);assert.equal(view.drawnNumbers,0);assert.equal(view.drawnBars,1);view.clear();
});
