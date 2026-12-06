import test from 'node:test';
import assert from 'node:assert/strict';
import {CONFIG as C} from '../dist/config.js';
import {Kingdom} from '../dist/simulation.js';
import {planWave} from '../dist/wave-spawns.js';
import {seededRandom} from '../dist/benchmark.js';

test('all wave groups have 3–4 members, nearby lanes, ordinary leaders and exact role quotas',()=>{
  for(const w of C.waves){const plan=planWave(w,seededRandom(42));assert.equal(plan.length,w.count+Number(w.boss));
    assert.equal(plan.filter(p=>p.siege).length,w.siegeCount);assert.equal(plan.filter(p=>p.ranged).length,w.rangedCount);assert.equal(plan.filter(p=>p.boss).length,Number(w.boss));
    for(const p of plan){assert.ok(Number.isFinite(p.lane)&&p.lane>=6&&p.lane<=18);assert.ok(!(p.siege&&p.ranged));if(p.boss)continue;
      assert.ok(p.size===3||p.size===4);if(p.member===0)assert.ok(!p.siege&&!p.ranged);
      const next=plan[plan.indexOf(p)+1];assert.equal(p.delay,p.member===p.size-1?w.groupGap:w.staggerRanged&&next?.ranged?C.spawnGroup.rangedDelay:C.spawnGroup.memberInterval);
      const group=plan.filter(v=>v.group===p.group);assert.equal(group.length,p.size);assert.ok(Math.max(...group.map(v=>v.lane))-Math.min(...group.map(v=>v.lane))<=1.651);
      if(p.siege)assert.equal(p.member,1);
    }
  }
});
test('real scheduler uses tight bursts and longer gaps on all three entry directions',()=>{
  for(const wave of [1,4,5]){const s=new Kingdom(null,{random:()=>.5});s.wave=wave;s.running=true;s.startWave();const recorded=[],spawn=s.spawn.bind(s);
    s.spawn=(boss,siege,ranged,lane)=>{const i=s.free.at(-1),ok=spawn(boss,siege,ranged,lane);if(ok)recorded.push({time:s.time,x:s.units.x[i],z:s.units.z[i]});return ok;};
    for(let tick=0;tick<200&&recorded.length<5;tick++)s.tick(C.tick);
    assert.equal(recorded.length,5);for(let i=1;i<recorded.length;i++)assert.ok(Math.abs(recorded[i].time-recorded[i-1].time-s.waveSpawns[i-1].delay)<=C.tick+.00001);
    for(const p of recorded)assert.equal(s.direction==='북쪽'?p.z:p.x,s.direction==='동쪽'?23:1);
    const values=recorded.slice(0,4).map(p=>s.direction==='북쪽'?p.x:p.z);assert.ok(Math.max(...values)-Math.min(...values)<1.66);
  }
});
test('full enemy pool does not consume a spawn or accumulate a catch-up flood',()=>{
  const s=new Kingdom();s.running=true;s.startWave();s.free.length=0;
  for(let t=0;t<90;t++)s.tick(C.tick);assert.equal(s.spawned,0);assert.equal(s.spawnTimer,0);
  s.free.push(0,1,2,3);s.tick(C.tick);assert.equal(s.spawned,1);assert.equal(s.alive,1);assert.ok(s.spawnTimer>0);
});
test('retry and saved interruption restart the group plan without saving runtime spawn state',()=>{
  const s=new Kingdom(null,{random:()=>.5});s.running=true;s.startWave();for(let t=0;t<30;t++)s.tick(C.tick);assert.ok(s.spawned>1);
  const save=s.serialize();assert.equal(Object.hasOwn(save,'waveSpawns'),false);const restored=new Kingdom(save);assert.equal(restored.state,'preparation');restored.startWave();assert.equal(restored.spawned,0);assert.equal(restored.waveSpawns.length,20);
  s.finish(false);s.continue();s.startWave();assert.equal(s.spawnTimer,0);assert.equal(s.spawned,0);assert.equal(s.alive,0);
});
test('ordinary strength increases while special hp, speed, damage and rewards stay unchanged',()=>{
  const s=new Kingdom();s.wave=1;
  for(const [boss,siege,ranged,hp,speed] of [[false,false,false,120,1.55],[false,true,false,180,.81],[false,false,true,48,1.1475],[true,false,false,960,.918]]){
    const i=s.free.at(-1);s.spawn(boss,siege,ranged);assert.ok(Math.abs(s.units.maxHp[i]-hp)<.001);
    const base=boss||siege||ranged?C.specialMonsterBase.speed:C.monster.speed;assert.ok(Math.abs(base*(boss?.68:siege?.6:ranged?.85:1)-speed)<.00001);
  }
  assert.equal(C.monster.damage,15);assert.equal(C.monster.gold,4);
});
function duel(support){const s=new Kingdom(null,{random:()=>.5});s.buildings=s.buildings.filter(b=>b.type==='keep');const a=s.add('archer',12,7);a.cooldown=0;if(support)s.add('archer',11,7).cooldown=0;s.rebuildOccupancy();s.running=true;s.startWave();s.spawnTimer=Infinity;s.spawned=s.waveConfig.count;
  const i=s.free.at(-1);s.spawn();s.units.x[i]=12;s.units.z[i]=1;
  for(let t=0;t<300&&s.units.active[i];t++)s.tick(C.tick);
  return {damage:a.maxHp-a.hp,alive:s.units.active[i],time:s.time};
}
test('ordinary enemy reaches a lone archer but overlapping archers stop it',()=>{
  const solo=duel(false),supported=duel(true);assert.ok(solo.damage>=C.monster.damage);assert.equal(solo.alive,0);assert.equal(supported.damage,0);assert.equal(supported.alive,0);assert.ok(supported.time<solo.time);
});
