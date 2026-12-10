import test from 'node:test';
import assert from 'node:assert/strict';
import {CONFIG as C} from '../dist/config.js';
import {planWave} from '../dist/wave-spawns.js';
import {campaign} from '../tools/wave-balance.mjs';

test('role lessons precede two-front pressure; boss aftermath has breathing room',()=>{
  for(const role of [1,2,3,4]){
    const i=C.waves.findIndex(w=>w.roles[role]>0),w=C.waves[i];
    assert.equal(w.fronts.length,1);assert.equal(w.boss,false);
    assert.deepEqual(w.fronts,C.waves[i-1].fronts);
    assert.ok(w.roles[role]<=2);
  }
  assert.ok(C.waves.findIndex(w=>w.fronts.length===2)>C.waves.findIndex(w=>w.roles[4]>0));
  for(const i of [5,10,15]){
    assert.ok(C.waves[i].groupGap>C.waves[i-1].groupGap);
    assert.ok(C.waves[i].siegeCount<C.waves[i-1].siegeCount);
    assert.equal(C.waves[i].fronts.length,1);
  }
});
test('all twenty plans fit the pool including splits and preserve a normal-enemy majority',()=>{
  for(const w of C.waves){
    const plan=planWave(w,()=>.5),special=plan.filter(p=>p.role||p.ranged||p.siege||p.boss).length;
    assert.ok(w.count+Number(w.boss)+2*w.roles[4]<C.capacity);
    assert.ok(special<w.count/2);
    assert.ok(plan.every(p=>Number.isFinite(p.delay)&&p.delay>0));
  }
});
test('a purchased beginner defence can reach the first boss without free resources or manual spells',()=>{
  for(const seed of [1,2,3]){
    const waves=campaign(seed,true,5);assert.equal(waves.length,5);
    assert.ok(waves.every(w=>w.win&&!w.timeout&&w.keepPercent>=50));
    assert.ok(waves.every(w=>w.gold>=0&&w.wood>=0&&w.stone>=0));
  }
});
test('ignoring construction still loses early instead of auto-clearing the campaign',()=>{
  for(const seed of [1,2,3,4,5]){
    const waves=campaign(seed,false,5);assert.equal(waves[0].win,true);
    assert.ok(waves.length<=3);assert.equal(waves.at(-1).win,false);
  }
});
