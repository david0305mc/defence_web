import test from 'node:test';
import assert from 'node:assert/strict';
import * as THREE from '../dist/vendor/three.module.js';
import {CONFIG as C} from '../dist/config.js';
import {Kingdom} from '../dist/simulation.js';
import {planWave} from '../dist/wave-spawns.js';
import {ENEMY_TIERS,enemyTier,upgradeStyle} from '../dist/growth-style.js';
import {EnemyEquipment} from '../dist/enemy-equipment.js';

test('twenty waves have bosses at 5/10/15/20, growing health, rewards and announced fronts',()=>{
  assert.equal(C.maxWaves,20);assert.equal(C.waves.length,C.maxWaves);assert.deepEqual(C.waves.flatMap((w,i)=>w.boss?[i+1]:[]),[5,10,15,20]);
  for(let i=0;i<C.maxWaves;i++){const w=C.waves[i];assert.ok(w.fronts.length>=1&&w.fronts.length<=2);assert.ok(w.fronts.every(f=>['북쪽','서쪽','동쪽'].includes(f)));assert.equal(new Set(w.fronts).size,w.fronts.length);if(i)assert.ok(w.hpScale>C.waves[i-1].hpScale&&w.reward>C.waves[i-1].reward);}
});
test('actual two-front spawning follows the preview and every group stays together',()=>{
  const s=new Kingdom(null,{random:()=>.5});s.wave=C.waves.findIndex(w=>w.fronts.length===2)+1;s.running=true;s.startWave();const seen=[],spawn=s.spawn.bind(s);
  s.spawn=(b,g,r,lane,front)=>{const i=s.free.at(-1),ok=spawn(b,g,r,lane,front);if(ok)seen.push({front,x:s.units.x[i],z:s.units.z[i]});return ok;};
  for(let t=0;t<300&&seen.length<8;t++)s.tick(C.tick);
  assert.equal(seen.length,8);assert.equal(seen[0].front,s.waveConfig.fronts[0]);assert.equal(seen[4].front,s.waveConfig.fronts[1]);assert.equal(s.direction,s.waveConfig.fronts.join('·'));
  for(let i=0;i<seen.length;i++){const e=seen[i];assert.equal(e.front,s.waveSpawns[i].front);assert.equal(e.front==='북쪽'?e.z:e.x,e.front==='동쪽'?23:1);}
});
test('late throwers enter at group tails after a longer delay without adding enemies',()=>{
  for(let wave=16;wave<=20;wave++){const w=C.waves[wave-1],plan=planWave(w,()=>.5);for(let i=0;i<plan.length;i++)if(plan[i].ranged){assert.equal(plan[i].member,plan[i].size-1);assert.equal(plan[i-1].group,plan[i].group);assert.equal(plan[i-1].delay,C.spawnGroup.rangedDelay);assert.ok(plan[i-1].delay>C.spawnGroup.memberInterval);}assert.equal(plan.length,w.count+Number(w.boss));}
});
test('wave 10 victory transitions to manual wave 11 and survives another reload',()=>{
  const s=new Kingdom();s.wave=10;s.startWave();s.finish(true);assert.equal(s.result.complete,false);s.continue();assert.equal(s.wave,11);assert.equal(s.auto,false);
  s.running=true;s.tick(100);assert.equal(s.state,'preparation');assert.equal(s.preparation,C.preparationSeconds);const restored=new Kingdom(s.serialize());assert.equal(restored.wave,11);assert.equal(restored.auto,false);assert.ok(restored.startWave());
});
test('legacy v1/v2 wave 10 completion continues at 11 without reward duplication or building loss',()=>{
  for(const version of [1,2]){const s=new Kingdom();s.wave=10;s.startWave();s.finish(true);const save=s.serialize();save.saveVersion=version;delete save.campaignComplete;save.pendingResult.complete=true;save.lastSavedAt=Date.now()+1000;
    const restored=new Kingdom(save);assert.equal(restored.wave,11);assert.equal(restored.auto,false);assert.equal(restored.campaignComplete,false);assert.deepEqual(restored.resources,save.resources);assert.deepEqual(restored.serialize().buildings,save.buildings);assert.equal(restored.serialize().saveVersion,6);
  }
});
test('wave 20 completion persists, returns to kingdom and cannot farm final reward',()=>{
  const s=new Kingdom();s.wave=20;s.startWave();const gold=s.resources.gold;s.finish(true);assert.equal(s.result.complete,true);assert.equal(s.campaignComplete,true);assert.equal(s.resources.gold,gold+C.waves[19].reward);
  const pending=s.serialize();pending.lastSavedAt=Date.now()+1000;const restored=new Kingdom(pending);assert.equal(restored.wave,20);assert.equal(restored.campaignComplete,true);assert.equal(restored.auto,false);assert.equal(restored.startWave(),false);assert.equal(restored.resources.gold,s.resources.gold);
  s.continue();assert.equal(s.state,'preparation');assert.equal(s.wave,20);assert.equal(s.startWave(),false);s.finish(true);assert.equal(s.resources.gold,gold+C.waves[19].reward);assert.equal(new Kingdom(s.serialize()).campaignComplete,true);
});
test('late defeat and interrupted combat retry their wave; invalid progression is rejected',()=>{
  const s=new Kingdom();s.wave=19;s.startWave();s.keep.hp=0;const restored=new Kingdom(s.serialize());assert.equal(restored.wave,19);assert.equal(restored.keep.hp,restored.keep.maxHp);assert.equal(restored.campaignComplete,false);
  s.finish(false);s.continue();assert.equal(s.wave,19);assert.ok(s.startWave());const save=s.serialize();assert.throws(()=>new Kingdom({...save,wave:21}));assert.throws(()=>new Kingdom({...save,campaignComplete:true}));assert.throws(()=>new Kingdom({...save,campaignComplete:'true'}));
});
test('five-wave equipment bands and upgrade bands stay distinct from fusion rank',()=>{
  for(const [wave,tier] of [[1,0],[5,0],[6,1],[10,1],[11,2],[15,2],[16,3],[20,3]])assert.equal(enemyTier(wave),tier);
  assert.equal(new Set(ENEMY_TIERS.map(t=>t.armor)).size,4);assert.deepEqual(ENEMY_TIERS.map(t=>t.horns),[0,0,1,2]);
  assert.equal(upgradeStyle(1).name,'기본');for(const level of [2,3])assert.equal(upgradeStyle(level).name,'은장');for(const level of [4,5])assert.equal(upgradeStyle(level).name,'금장');
  const s=new Kingdom(),[a,b]=s.buildings.filter(b=>b.type==='archer');s.resources={gold:10000,wood:10000,stone:10000};for(let i=0;i<3;i++)s.upgrade(a.id);s.fuse(a.id,b.id);assert.equal(a.rank,2);assert.equal(upgradeStyle(a.level).name,'금장');assert.equal(upgradeStyle(new Kingdom(s.serialize()).byId(a.id).level).name,'금장');
});
test('equipment uses two bounded batches for 500/1000/2000 units and clears stale tiers',()=>{
  const scene=new THREE.Scene(),fx=new EnemyEquipment(scene),armor=fx.armor.instanceMatrix.array,horns=fx.horns.instanceMatrix.array;
  for(const count of [500,1000,2000]){fx.begin(20);for(let i=0;i<count;i++)fx.add(i%25,Math.floor(i/25)%25,1,i*.1,0);fx.end();assert.equal(fx.armor.count,count);assert.equal(fx.horns.count,count*2);assert.equal(fx.armor.instanceMatrix.array,armor);assert.equal(fx.horns.instanceMatrix.array,horns);assert.ok(armor.every(Number.isFinite)&&horns.every(Number.isFinite));}
  assert.equal(scene.children.length,2);fx.begin(1);fx.add(0,0,1,0,0);fx.end();assert.equal(fx.armor.count,0);assert.equal(fx.horns.count,0);
});
