import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {towerStats,maxHealth,upgradeInvestment} from '../dist/tower-growth.js';
import {createSaveStore,SAVE_KEY,BACKUP_KEY} from '../dist/save-store.js';

function setup(type='archer'){
  const s=new Kingdom(null,{random:()=>.5,heroEnabled:false});s.buildings=s.buildings.filter(b=>b.type==='keep');
  s.resources={gold:10000,wood:10000,stone:10000};s.auto=false;
  const a=s.add(type,10,8),b=s.add(type,14,8);s.rebuildOccupancy();return {s,a,b};
}
function snapshot(s){const v=s.serialize();delete v.lastSavedAt;return JSON.stringify(v);}
function rank3(type,branch){const {s,a,b}=setup(type),c=s.add(type,8,9),d=s.add(type,16,9);s.rebuildOccupancy();assert.ok(!s.fuse(a.id,b.id).error);assert.ok(!s.fuse(c.id,d.id).error);assert.ok(!s.fuse(a.id,c.id,branch).error);return {s,a};}
function battle(type,branch,positions){
  const {s,a}=rank3(type,branch);s.running=true;s.startWave();s.spawned=s.waveConfig.count;s.spawnTimer=999;
  const ids=positions.map(([x,z])=>{s.spawn();const i=C.capacity-s.free.length-1;s.units.x[i]=x;s.units.z[i]=z;s.units.hp[i]=s.units.maxHp[i]=10000;return i;});
  s.tick(0);return {s,a,ids,damage:ids.map(i=>10000-s.units.hp[i])};
}

test('fusion preview is read-only; commit keeps source identity and frees material occupancy',()=>{
  const {s,a,b}=setup(),before=snapshot(s),count=s.buildings.length;
  const p=s.fusionPreview(a.id,b.id);assert.equal(snapshot(s),before);assert.equal(p.result.rank,2);assert.ok(p.stats.damage<2*C.buildings.archer.damage);
  assert.ok(!s.fuse(a.id,b.id).error);assert.equal(s.buildings.length,count-1);assert.equal(s.byId(a.id),a);assert.equal(a.x,10);assert.equal(a.z,8);assert.equal(s.occupancy[8*C.size+14],0);assert.equal(s.occupancy[8*C.size+10],a.id);assert.equal(s.dirty,true);
  const after=snapshot(s);assert.ok(s.fuse(a.id,b.id).error);assert.equal(snapshot(s),after);
});

test('fusion preserves higher upgrade level in either direction and refunds only duplicated investment',()=>{
  for(const reverse of [false,true]){
    const {s,a,b}=setup('cannon');s.upgrade(a.id);s.upgrade(a.id);s.upgrade(b.id);const resources={...s.resources},refund=upgradeInvestment('cannon',2);
    const r=s.fuse(reverse?b.id:a.id,reverse?a.id:b.id);assert.equal(r.building.level,3);assert.equal(r.building.rank,2);
    for(const k of Object.keys(resources))assert.equal(s.resources[k],resources[k]+refund[k]);
    const health=r.building.maxHp;s.upgrade(r.building.id);assert.equal(r.building.rank,2);assert.ok(r.building.maxHp>health);assert.equal(r.building.maxHp,maxHealth(r.building));
  }
});

test('fusion carries damage proportion and does not repair for free',()=>{
  const {s,a,b}=setup();a.hp=a.maxHp/4;b.hp=b.maxHp/2;s.fuse(a.id,b.id);assert.equal(a.hp,Math.round(a.maxHp*.375));s.repair(a.id);assert.equal(a.hp,a.maxHp);
});

test('invalid recipes, ruins, wrong ranks and combat attempts are atomic',()=>{
  for(const invalid of ['same','missing','type','ruin','rank','combat','earlyBranch']){
    const {s,a,b}=setup();let id=b.id,branch=null;
    if(invalid==='same')id=a.id;if(invalid==='missing')id=999;if(invalid==='type')b.type='frost';if(invalid==='ruin')b.hp=0;if(invalid==='rank')b.rank=2;if(invalid==='combat')s.startWave();if(invalid==='earlyBranch')branch='rapid';
    const before=snapshot(s),occupancy=[...s.occupancy];assert.ok(s.fuse(a.id,id,branch).error,invalid);assert.equal(snapshot(s),before);assert.deepEqual([...s.occupancy],occupancy);
  }
  const {s,a,b}=setup('wall');assert.ok(s.fuse(a.id,b.id).error);
});

test('final fusion requires an explicit valid specialization and max rank cannot merge',()=>{
  const {s,a,b}=setup();a.rank=b.rank=2;a.maxHp=a.hp=maxHealth(a);b.maxHp=b.hp=maxHealth(b);
  for(const branch of [null,'invalid','toString','__proto__']){const before=snapshot(s);assert.ok(s.fuse(a.id,b.id,branch).error);assert.equal(snapshot(s),before);}
  assert.ok(!s.fuse(a.id,b.id,'pierce').error);assert.equal(a.rank,3);assert.equal(a.specialization,'pierce');
  const c=s.add('archer',14,8);c.rank=3;c.specialization='rapid';const before=snapshot(s);assert.ok(s.fuse(a.id,c.id,'rapid').error);assert.equal(snapshot(s),before);
});

test('all six specializations survive save/load, move, defeat and combat repair',()=>{
  for(const [type,branches]of Object.entries(C.fusion.branches))for(const branch of Object.keys(branches)){
    const {s,a}=rank3(type,branch);s.upgrade(a.id);s.move(a.id,9,9,1);a.hp=10;
    const loaded=new Kingdom(JSON.parse(JSON.stringify(s.serialize()))),b=loaded.byId(a.id);assert.equal(b.rank,3);assert.equal(b.specialization,branch);assert.equal(b.level,2);assert.equal(b.x,9);assert.equal(b.rotation,1);assert.equal(b.hp,10);
    loaded.startWave();loaded.repair(b.id);assert.equal(b.hp,b.maxHp);loaded.finish(false);loaded.continue();assert.equal(b.specialization,branch);assert.equal(b.rank,3);
  }
});

test('legacy v1 saves migrate to rank1 and malformed v2 saves fall back to valid backup',()=>{
  const {s,a}=setup();s.upgrade(a.id);const old=s.serialize();old.saveVersion=1;for(const b of old.buildings){delete b.rank;delete b.specialization;}
  const loaded=new Kingdom(old);assert.equal(loaded.byId(a.id).rank,1);assert.equal(loaded.byId(a.id).level,2);assert.equal(loaded.serialize().saveVersion,6);
  const valid=loaded.serialize();for(const patch of [{rank:4},{rank:2,specialization:'rapid'},{rank:3,specialization:null},{rank:3,specialization:'toString'},{maxHp:999999}]){
    const invalid=structuredClone(valid);Object.assign(invalid.buildings[1],patch);assert.throws(()=>new Kingdom(invalid));
    const data=new Map([[SAVE_KEY,JSON.stringify(invalid)],[BACKUP_KEY,JSON.stringify(valid)]]),store=createSaveStore({storage:()=>({getItem:k=>data.get(k)}),validate:v=>new Kingdom(v)});
    const r=store.load();assert.ok(r.warning);assert.deepEqual(r.saved,valid);
  }
});

test('fusion refund cannot overflow resources and consumed materials cannot refund twice after reload',()=>{
  const {s,a,b}=setup();s.upgrade(a.id);s.upgrade(b.id);s.resources.gold=Number.MAX_SAFE_INTEGER;let before=snapshot(s);assert.ok(s.fuse(a.id,b.id).error);assert.equal(snapshot(s),before);
  s.resources.gold=1000;s.fuse(a.id,b.id);const loaded=new Kingdom(s.serialize());before=snapshot(loaded);assert.ok(loaded.fuse(a.id,b.id).error);assert.equal(snapshot(loaded),before);
});

test('demolition refunds the base construction investment of all fused materials once',()=>{
  const {s,a}=rank3('cannon','blast'),gold=s.resources.gold;s.demolish(a.id);assert.equal(s.resources.gold-gold,C.buildings.cannon.cost.gold*4*.5);const after=snapshot(s);assert.ok(s.demolish(a.id).error);assert.equal(snapshot(s),after);
});

test('rapid archer fires sooner while piercing hits at most three aligned targets',()=>{
  const pos=[[10,7],[10,6],[10,5],[10,4],[12,6]],p=battle('archer','pierce',pos),r=battle('archer','rapid',pos);
  assert.equal(p.damage.filter(v=>v>0).length,3);assert.equal(p.damage[4],0);assert.equal(r.damage.filter(v=>v>0).length,1);assert.ok(r.a.cooldown<p.a.cooldown);
  r.s.events.length=0;p.s.events.length=0;const elapsed=r.a.cooldown+.001;r.s.tick(elapsed);p.s.tick(elapsed);
  assert.equal(r.s.events.filter(e=>e.type==='shot'&&e.buildingId===r.a.id).length,1);
  assert.equal(p.s.events.filter(e=>e.type==='shot'&&e.buildingId===p.a.id).length,0);
});

test('blast cannon reaches a wider group; focused cannon trades splash for single target damage',()=>{
  const pos=[[10,7],[8,7]],blast=battle('cannon','blast',pos),focus=battle('cannon','focus',pos);
  assert.ok(blast.damage.every(v=>v>0));assert.ok(focus.damage[0]>blast.damage[0]);assert.equal(focus.damage[1],0);
});

test('blizzard slows a group while deep frost strongly slows one target and resets reused slots',()=>{
  const pos=[[10,7],[8,7]],wide=battle('frost','blizzard',pos),deep=battle('frost','deep',pos);
  assert.ok(wide.ids.every(i=>wide.s.units.slow[i]>0));assert.equal(deep.s.units.slow[deep.ids[1]],0);assert.ok(deep.s.units.slowFactor[deep.ids[0]]<wide.s.units.slowFactor[wide.ids[0]]);
  const i=deep.ids[0];deep.s.damageUnit(i,999999);deep.s.spawn();assert.equal(deep.s.units.slow[i],0);assert.equal(deep.s.units.slowFactor[i],1);
});

test('weaker frost cannot extend a stronger slow and cached stats refresh after upgrades',()=>{
  const {s,a,ids}=battle('frost','deep',[[10,7]]),i=ids[0];s.units.slow[i]=.1;const basic=s.add('frost',9,8);basic.cooldown=0;a.cooldown=100;s.tick(0);assert.ok(s.units.slow[i]<.11);assert.ok(s.units.slowFactor[i]<.2);
  const {s:t,a:b}=rank3('archer','rapid'),before=t.combatStats(b).damage;t.upgrade(b.id);assert.ok(t.combatStats(b).damage>before);
});

test('equal frost strength refreshes duration despite Float32 rounding',()=>{
  const {s,a,ids}=battle('frost','blizzard',[[10,7]]),i=ids[0];s.units.slow[i]=.1;a.cooldown=0;s.tick(0);assert.equal(s.units.slow[i],C.buildings.frost.slowDuration);
});
