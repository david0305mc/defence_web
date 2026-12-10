import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {planWave} from '../dist/wave-spawns.js';

function arena(){const s=new Kingdom(null,{random:()=>.5,heroEnabled:false});s.buildings=s.buildings.filter(b=>b.type==='keep');s.rebuildOccupancy();s.running=true;s.startWave();s.spawned=s.waveSpawns.length;s.spawnTimer=Infinity;return s;}
function spawn(s,role,x=3,z=3){const i=s.free.at(-1);assert.ok(s.spawn(false,false,false,12,'북쪽',role));s.units.x[i]=x;s.units.z[i]=z;return i;}
const tick=(s,n)=>{for(let t=0;t<n;t++)s.tick(C.tick);};

test('new wave roles replace ordinary units with exact disjoint quotas and gradual introductions',()=>{
  for(let n=0;n<C.waves.length;n++){const w=C.waves[n],plan=planWave(w,()=>.5);assert.equal(plan.length,w.count+Number(w.boss));for(let role=1;role<=4;role++)assert.equal(plan.filter(p=>p.role===role).length,w.roles[role]);assert.ok(plan.filter(p=>p.role).every(p=>!p.siege&&!p.ranged&&!p.boss));}
  for(const [role,wave] of [[1,6],[2,2],[3,7],[4,9]]){assert.equal(C.waves[wave-2].roles[role],0);assert.ok(C.waves[wave-1].roles[role]>0);}
});
test('shaman heals only after windup, at most four targets, and never heals another shaman',()=>{
  const s=arena(),u=s.units,h=spawn(s,1);u.specialCooldown[h]=0;
  const allies=Array.from({length:6},(_,i)=>spawn(s,0,3+i*.1,3.5));for(const i of allies)u.hp[i]=20;
  const other=spawn(s,1,3,4);u.hp[other]=10;u.specialCooldown[other]=100;s.indexUnits();
  s.tactics.tick(h,C.tick);assert.ok(u.cast[h]>0);assert.ok(allies.every(i=>u.hp[i]===20));
  for(let t=0;t<28;t++)s.tactics.tick(h,C.tick);
  assert.equal(allies.filter(i=>u.hp[i]>20).length,4);assert.equal(u.hp[other],10);assert.ok(allies.every(i=>u.hp[i]<=38));
  const hp=allies.map(i=>u.hp[i]);s.tactics.heal(other);assert.equal(allies.filter((i,n)=>hp[n]>20&&u.hp[i]>hp[n]).length,0);
});
test('killing a casting shaman cancels healing and healed health cannot exceed maximum',()=>{
  const s=arena(),h=spawn(s,1),i=spawn(s,0,3,3.5),u=s.units;u.hp[i]=119;s.indexUnits();s.tactics.heal(h);assert.equal(u.hp[i],120);
  u.hp[i]=40;u.healedAt[i]=-100;u.cast[h]=.5;s.damageUnit(h,999);tick(s,25);assert.equal(u.hp[i],40);
});
test('ranged priority includes shamans',()=>{const s=arena(),h=spawn(s,1,5,4);spawn(s,0,4,4);const b=s.add('archer',4,5);b.targetPriority='ranged';s.indexUnits();assert.equal(s.selectTarget(b,s.center(b),6),h);});
test('wolf telegraphs a fixed direction, waits before moving, and slow reduces charge distance',()=>{
  function run(slow){const s=arena(),i=spawn(s,2,3,3),u=s.units;s.updateField();u.specialCooldown[i]=0;s.tactics.tick(i,C.tick);assert.ok(u.cast[i]>0);const x=u.x[i],z=u.z[i];for(let t=0;t<24;t++)s.tactics.tick(i,C.tick);assert.equal(u.x[i],x);assert.equal(u.z[i],z);u.slow[i]=slow?10:0;u.slowFactor[i]=.45;for(let t=0;t<24;t++)s.tactics.tick(i,C.tick);return Math.hypot(u.x[i]-x,u.z[i]-z);}
  const fast=run(false),slow=run(true);assert.ok(fast>2.9);assert.ok(slow>1.2&&slow<fast*.5);
});
test('wolf charge checks the whole segment against live buildings and cancels on stun',()=>{
  const s=arena(),i=spawn(s,2,3,3),u=s.units;s.add('wall',4,3);s.rebuildOccupancy();u.charge[i]=.75;u.chargeX[i]=1;u.chargeZ[i]=0;s.tactics.tick(i,.7);assert.equal(u.x[i],3);assert.equal(u.charge[i],0);
  u.cast[i]=.5;u.stun[i]=1;s.tick(C.tick);assert.equal(u.cast[i],0);assert.equal(u.charge[i],0);
});
test('infantry stops a wolf charge',()=>{const s=arena();const b=s.add('barracks',3,5);s.rebuildOccupancy();s.infantry.preparation();const i=spawn(s,2,3,4),u=s.units;u.charge[i]=.75;u.chargeZ[i]=1;s.indexUnits();tick(s,15);assert.equal(u.charge[i],0);assert.ok(u.z[i]<5);});
test('shield reduces front physical damage, admits flank/rear and non-directional area damage',()=>{
  const s=arena(),i=spawn(s,3),u=s.units;u.facing[i]=0;
  for(const [x,z,expected] of [[3,5,3.5],[5,3,10],[3,1,10]]){u.hp[i]=100;s.damageUnit(i,10,0,x,z);assert.equal(u.hp[i],100-expected);}
  u.hp[i]=100;s.damageUnit(i,10);assert.equal(u.hp[i],90);
  const b=s.add('archer',3,5);s.rebuildOccupancy();s.damageUnit(i,10,b.id);assert.equal(u.hp[i],86.5);
});
test('slime split is deferred, rewards once, waits for children before victory, and never recursively splits',()=>{
  const s=arena(),i=spawn(s,4),u=s.units,gen=u.generation[i],gold=s.resources.gold;
  s.damageUnit(i,999);s.damageUnit(i,999);assert.equal(s.tactics.pending,2);assert.equal(s.alive,0);assert.equal(s.resources.gold,gold+8);
  s.tick(C.tick);assert.equal(s.state,'battle');assert.equal(s.alive,2);assert.ok(u.generation[i]>gen);assert.equal(u.role[i],5);assert.equal(u.maxHp[i],33.75);
  const before=s.resources.gold;for(let j=0;j<C.capacity;j++)if(u.active[j])s.damageUnit(j,999);assert.equal(s.resources.gold,before);assert.equal(s.tactics.pending,0);s.tick(C.tick);assert.equal(s.state,'result');assert.equal(s.result.win,true);
});
test('full pool defers excess offspring without overwriting active slots',()=>{
  const s=arena(),i=spawn(s,4);while(s.free.length)spawn(s,0);s.damageUnit(i,999);s.tactics.flush();assert.equal(s.alive,C.capacity);assert.equal(s.tactics.pending,1);assert.equal(s.units.role[i],5);s.damageUnit(1,999);s.tactics.flush();assert.equal(s.tactics.pending,0);assert.equal(s.alive,C.capacity);
});
test('area damage does not hit newly split children in the same attack; retry resets pending births',()=>{
  const s=arena();spawn(s,4);s.indexUnits();s.skill('meteor',3,3);assert.equal(s.alive,0);assert.equal(s.tactics.pending,2);s.tactics.flush();assert.equal(s.alive,2);for(let i=0;i<C.capacity;i++)if(s.units.active[i])assert.equal(s.units.hp[i],s.units.maxHp[i]);
  spawn(s,4,4,4);s.damageUnit(s.units.role.findIndex((r,i)=>r===4&&s.units.active[i]),999);s.finish(false);s.continue();assert.equal(s.tactics.pending,0);assert.equal(s.tactics.reserved,0);
});
test('reused slots clear role, charge, heal and cast state',()=>{const s=arena(),i=spawn(s,2),u=s.units;u.charge[i]=1;u.cast[i]=1;u.healedAt[i]=0;s.damageUnit(i,999);const j=spawn(s,0);assert.equal(i,j);assert.equal(u.role[j],0);assert.equal(u.cast[j],0);assert.equal(u.charge[j],0);assert.equal(u.healedAt[j],-100);});
