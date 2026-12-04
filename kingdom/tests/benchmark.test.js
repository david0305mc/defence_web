import test from 'node:test';
import assert from 'node:assert/strict';
import {BattleFixture,SCENARIOS,Samples,Measurements} from '../dist/benchmark.js';
import {createSaveStore,SAVE_KEY,BACKUP_KEY} from '../dist/save-store.js';
import {CONFIG as C} from '../dist/config.js';

test('benchmark storage never opens storage or serializes a test kingdom',()=>{
  const fail=()=>{throw Error('Normal storage was accessed');};
  const store=createSaveStore({enabled:false,storage:fail,validate:fail});
  assert.deepEqual(store.load(),{saved:null,warning:''});
  for(let i=0;i<10;i++)assert.equal(store.save(fail),false);
});
test('normal save and backup behavior is preserved',()=>{
  const data=new Map([[SAVE_KEY,JSON.stringify({version:1})]]);
  const storage={getItem:k=>data.get(k)??null,setItem:(k,v)=>data.set(k,v)};
  const store=createSaveStore({storage:()=>storage,validate:s=>{if(!s.version)throw Error('bad save');}});
  assert.equal(store.load().saved.version,1);assert.equal(store.save(()=>({version:2})),true);
  assert.equal(JSON.parse(data.get(BACKUP_KEY)).version,1);assert.equal(store.load().saved.version,2);
  data.set(SAVE_KEY,'broken');assert.equal(store.load().saved.version,1);assert.ok(store.load().warning);
});
test('fixed seeds reproduce combat and different seeds change spawns',()=>{
  const a=new BattleFixture('splash',42),b=new BattleFixture('splash',42),c=new BattleFixture('splash',43);
  assert.notDeepEqual(a.sim.units.x,c.sim.units.x);
  for(let i=0;i<600;i++){a.tick();b.tick();a.sim.events.length=0;b.sim.events.length=0;}
  for(const field of ['x','z','hp','active','generation','slow'])assert.deepEqual(a.sim.units[field],b.sim.units[field]);
  assert.deepEqual(a.sim.resources,b.sim.resources);assert.equal(a.sim.kills,b.sim.kills);
});
for(const scenario of Object.keys(SCENARIOS))test(`${scenario}: 500 concurrent enemies persist without invalid positions or live overlaps`,()=>{
  const f=new BattleFixture(scenario),s=f.sim;
  for(let tick=0;tick<1800;tick++){
    f.tick();s.events.length=0;assert.equal(s.alive,500);assert.equal(s.state,'battle');
    if(tick%30===0)assert.deepEqual(f.inspect(),{active:500,invalid:0,overlaps:0});
  }
  assert.equal(s.free.length,C.capacity-500);
  if(scenario==='movement')assert.ok(f.recycled>500);
  else assert.ok(s.buildings.some(b=>b.type==='wall'&&b.hp<b.maxHp),'real siege damage');
  if(scenario==='archer'||scenario==='splash')assert.ok(s.kills>0,'real tower kills');
  if(scenario==='splash')assert.ok(s.units.slow.some((v,i)=>s.units.active[i]&&v>0),'real frost slow');
});
test('all casualties are replenished using production generation handles',()=>{
  const f=new BattleFixture('splash'),s=f.sim,generation=s.units.generation[0];
  for(let i=0;i<C.capacity;i++)if(s.units.active[i])s.damageUnit(i,9999);
  assert.equal(s.alive,0);f.tick();assert.equal(s.alive,500);assert.equal(s.state,'battle');
  assert.equal(s.units.generation[0],generation+1);assert.equal(s.kills,500);
});
test('distribution reports long stalls and sample overflow without hiding them',()=>{
  const sample=new Samples(3);assert.equal(sample.summary().p95,null);[10,20,300,400].forEach(x=>sample.add(x));
  assert.equal(sample.summary().p95,300);assert.equal(sample.summary().overflow,1);
  const m=new Measurements();[10,20,300].forEach(x=>m.addFrame(x,500));const r=m.report(true);
  assert.equal(r.distributions.frame.max,300);assert.equal(r.frameOverRatio['100ms'],1/3);assert.deepEqual(r.rawMilliseconds.frame,[10,20,300]);
});
