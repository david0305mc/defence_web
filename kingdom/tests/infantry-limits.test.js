import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {maxHealth} from '../dist/tower-growth.js';
import {createSaveStore,SAVE_KEY,MIGRATION_BACKUP_KEY} from '../dist/save-store.js';
import {TouchGesture} from '../dist/touch-gesture.js';
import {InfantryView} from '../dist/infantry-view.js';
import * as THREE from '../dist/vendor/three.module.js';

function arena(){const s=new Kingdom(null,{random:()=>.5});s.buildings=s.buildings.filter(b=>b.type==='keep');s.resources={gold:10000,wood:10000,stone:10000};s.auto=false;s.rebuildOccupancy();s.infantry.tick(0);s.running=true;return s;}
function troops(){const s=arena(),b=s.add('barracks',8,8);s.rebuildOccupancy();assert.deepEqual(s.setRally(8,6),{});s.infantry.tick(0);advance(s,2);return {s,b,f:s.infantry};}
function advance(s,seconds){for(let i=0;i<Math.ceil(seconds/C.tick);i++){s.tick(C.tick);s.events.length=0;}}
function battle(s){s.startWave();s.spawnTimer=Infinity;s.spawned=0;}
function enemy(s,x,z,{boss=false,siege=false,ranged=false}={}){const i=s.free.at(-1);s.spawn(boss,siege,ranged);s.units.x[i]=x;s.units.z[i]=z;s.units.hp[i]=s.units.maxHp[i]=10000;s.indexUnits();return i;}

test('keep level caps count ruins, reject atomically, increase after boss-gated keep upgrade',()=>{
  const s=arena();for(let x=5;x<8;x++)assert.ok(s.build('archer',x,5).building);const before=structuredClone(s.resources),count=s.buildings.length;assert.match(s.build('archer',8,5).error,/3\/3/);assert.deepEqual(s.resources,before);assert.equal(s.buildings.length,count);
  s.buildings.find(b=>b.type==='archer').hp=0;s.rebuildOccupancy();assert.match(s.build('archer',8,5).error,/3\/3/);s.wave=6;assert.deepEqual(s.upgrade(s.keep.id),{});assert.ok(s.build('archer',8,5).building);assert.match(s.build('archer',9,5).error,/4\/4/);
  assert.equal(s.towerLimit('cannon'),3);assert.equal(s.towerLimit('frost'),3);assert.equal(s.towerLimit('wall'),Infinity);
});
test('fusion frees exactly one slot; move and upgrade remain possible at cap',()=>{
  const s=arena(),a=s.build('archer',5,5).building,b=s.build('archer',6,5).building;s.build('archer',7,5);assert.deepEqual(s.upgrade(a.id),{});assert.ok(s.move(a.id,5,6,0).building);assert.ok(s.fuse(a.id,b.id).building);assert.ok(s.build('archer',8,5).building);assert.equal(s.towerCount('archer'),3);assert.ok(s.build('archer',9,5).error);
});
test('legacy overcap removal retains strongest deterministically, refunds once and preserves raw backup',()=>{
  const s=arena();for(let x=5;x<10;x++){const b=s.add('archer',x,5);b.level=x===9?4:1;b.rank=x===8?2:1;b.maxHp=maxHealth(b);b.hp=b.maxHp;}
  s.buildings.find(b=>b.x===5).hp=0;const raw=s.serialize();raw.saveVersion=3;const restored=new Kingdom(raw);assert.deepEqual(restored.buildings.filter(b=>b.type==='archer').map(b=>b.x),[6,8,9]);assert.equal(restored.towerMigration.removed.length,2);assert.deepEqual(restored.towerMigration.refund,{gold:74,wood:44,stone:0});
  const again=new Kingdom(restored.serialize());assert.equal(again.towerMigration,undefined);assert.equal(again.resources.gold,restored.resources.gold);
  const map=new Map([[SAVE_KEY,JSON.stringify(raw)]]),store=createSaveStore({storage:()=>({getItem:k=>map.get(k),setItem:(k,v)=>map.set(k,v)})});store.preserveMigration(raw);store.save(()=>restored.serialize());store.preserveMigration(restored.serialize());store.save(()=>again.serialize());assert.deepEqual(JSON.parse(map.get(MIGRATION_BACKUP_KEY)),raw);
});
test('disabled migration storage never opens storage and backup failure leaves original untouched',()=>{
  const disabled=createSaveStore({enabled:false,storage:()=>{throw Error('opened');}});assert.equal(disabled.preserveMigration({}),false);assert.equal(disabled.migrationBackup(),null);
  const raw='original';const map=new Map([[SAVE_KEY,raw]]),store=createSaveStore({storage:()=>({getItem:k=>map.get(k),setItem:()=>{throw Error('quota');}})});assert.throws(()=>store.preserveMigration({}));assert.equal(map.get(SAVE_KEY),raw);
});
test('infantry walks to rally, cancels attacks on orders, and cannot teleport or cross walls',()=>{
  const {s,f}=troops();for(let z=3;z<10;z++)s.add('wall',10,z);s.rebuildOccupancy();assert.deepEqual(s.setRally(13,7),{});const a=f.soldiers.find(a=>a.hp>0),start={x:a.x,z:a.z};assert.deepEqual({x:a.x,z:a.z},start);
  let moved=0;for(let j=0;j<600;j++){const x=a.x,z=a.z;s.tick(C.tick);assert.ok(Math.hypot(a.x-x,a.z-z)<=C.infantry.speed*C.tick+1e-6);assert.equal(s.occupancy[Math.round(a.z)*C.size+Math.round(a.x)],0);if(a.moving)moved++;}assert.ok(moved>50);assert.ok(Math.hypot(a.x-13,a.z-7)<.5);assert.ok(f.fieldBuilds<10);
  battle(s);const i=enemy(s,a.x+.5,a.z);f.tick(C.tick);assert.equal(a.target,i);assert.deepEqual(s.setRally(14,8),{});assert.equal(a.target,-1);assert.equal(a.windup,0);
});
test('unreachable rally is atomic; fully enclosed walls remain legal and reinforcements wait',()=>{
  const {s,b,f}=troops();for(const [x,z] of [[7,5],[8,5],[9,5],[7,6],[9,6],[7,7],[8,7],[9,7]])s.add('wall',x,z);s.rebuildOccupancy();const rally={...s.rally},version=s.version;assert.ok(s.setRally(15,8).error);assert.deepEqual(s.rally,rally);assert.equal(s.version,version);
  for(const a of f.soldiers)if(a.barracksId===b.id)f.hurt(a,10000);advance(s,25);assert.equal(f.status().alive,0);assert.ok(f.status().total===3);
});
test('individual windup divides barracks damage, one enemy per soldier, ordinary enemy stops',()=>{
  const {s,b,f}=troops();battle(s);const a=f.soldiers[0],i=enemy(s,a.x+.7,a.z);f.tick(C.tick);assert.equal(a.target,i);assert.equal(f.soldiers.filter(a=>a.target===i).length,1);const hp=s.units.hp[i];assert.equal(f.blocks(i),true);for(let j=0;j<6;j++)f.tick(C.tick);assert.equal(s.units.hp[i],hp);f.tick(C.tick);f.tick(C.tick);assert.ok(Math.abs(hp-s.units.hp[i]-s.combatStats(b).damage/3)<.002);
  const x=s.units.x[i],z=s.units.z[i];s.units.attack[i]=10;advance(s,.15);assert.equal(s.units.x[i],x);assert.equal(s.units.z[i],z);
});
test('soldiers take hits while marching, die, and replenish one per 18 seconds at the barracks',()=>{
  const {s,b,f}=troops();battle(s);const a=f.soldiers[0],i=enemy(s,a.x+.5,a.z);s.setRally(8,5);const hp=a.hp;f.receiveAttacks();assert.equal(a.hp,hp-C.monster.damage);assert.ok(Math.abs(s.units.lastAttack[i]-s.time)<1e-5);
  s.units.active.fill(0);s.alive=0;for(const a of f.soldiers)if(a.barracksId===b.id)f.hurt(a,10000);assert.equal(f.status().alive,0);advance(s,17.9);assert.equal(f.status().alive,0);advance(s,.2);assert.equal(f.status().alive,1);const born=f.soldiers.find(a=>a.hp>0);assert.ok(Math.hypot(born.x-b.x,born.z-b.z)<3);advance(s,18);assert.equal(f.status().alive,2);
  b.hp=0;s.rebuildOccupancy();advance(s,30);assert.equal(f.status().alive,2);assert.match(s.repair(b.id).error,/준비/);s.finish(false);s.continue();assert.deepEqual(s.repair(b.id),{});advance(s,18);assert.equal(f.status().alive,3);
});
test('stale enemy handles cannot deliver a pending hit to a reused slot; special enemies are not blocked',()=>{
  const {s,f}=troops();battle(s);const a=f.soldiers[0],i=enemy(s,a.x+.5,a.z);f.tick(C.tick);const old=a.targetGeneration;s.damageUnit(i,100000);assert.equal(enemy(s,20,20),i);assert.notEqual(s.units.generation[i],old);const hp=s.units.hp[i];for(let j=0;j<10;j++)f.tick(C.tick);assert.equal(s.units.hp[i],hp);assert.equal(a.target,-1);
  s.units.x[i]=a.x+.5;s.units.z[i]=a.z;s.units.siege[i]=1;s.indexUnits();f.tick(C.tick);assert.equal(f.blocks(i),false);s.units.siege[i]=0;s.units.boss[i]=1;assert.equal(f.blocks(i),false);s.units.boss[i]=0;s.units.ranged[i]=1;assert.equal(f.blocks(i),false);
});
test('boss slam damages infantry; missing barracks clears soldiers and preparation heals survivors',()=>{
  const {s,b,f}=troops();f.blast(s.rally.x,s.rally.z,2,50);assert.equal(f.soldiers[0].hp,50);f.preparation();assert.equal(f.soldiers[0].hp,100);f.blast(s.rally.x,s.rally.z,2,180);assert.equal(f.status().alive,0);s.demolish(b.id);f.tick(0);assert.equal(f.status().total,0);
});
test('legacy rally inside barracks relocates to an empty tile and new save round-trips',()=>{
  const raw=new Kingdom().serialize();raw.rally={x:12,z:7};const s=new Kingdom(raw);assert.equal(s.occupancy[s.rally.z*C.size+s.rally.x],0);assert.equal(s.infantry.status().alive,3);assert.deepEqual(new Kingdom(s.serialize()).rally,s.rally);
});
test('reused building IDs do not retain a former barracks squad',()=>{
  const {s,b,f}=troops();b.type='wall';s.rebuildOccupancy();f.tick(0);assert.equal(f.status().total,0);assert.equal(f.squads.size,0);
});
test('repair cannot create live occupancy under a passing soldier and failure is atomic',()=>{
  const {s,f}=troops(),a=f.soldiers[0],b=s.add('wall',Math.round(a.x),Math.round(a.z));b.hp=0;s.rebuildOccupancy();const before={...s.resources};assert.match(s.repair(b.id).error,/보병/);assert.deepEqual(s.resources,before);assert.equal(b.hp,0);s.setRally(15,6);advance(s,8);assert.deepEqual(s.repair(b.id),{});assert.equal(b.hp,b.maxHp);
});
test('touch pan, pinch, lift, cancel and lost capture never produce accidental taps',()=>{
  const g=new TouchGesture();g.down(1,0,0);assert.equal(g.move(1,3,3),null);assert.equal(g.up(1,3,3),true);g.down(1,0,0);assert.equal(g.move(1,20,0).type,'pan');assert.equal(g.up(1,20,0),false);
  g.down(1,0,0);g.down(2,10,0);assert.equal(g.move(2,20,0).ratio,2);assert.equal(g.up(2,20,0),false);g.move(1,5,0);assert.equal(g.up(1,5,0),false);g.down(1,0,0);assert.equal(g.up(1,0,0,true),false);assert.equal(g.up(1,0,0),false);g.down(1,0,0,true);assert.equal(g.up(1,0,0),false);
});
test('infantry presentation is bounded, shows damage/death, and never changes simulation',()=>{
  const {s,f}=troops(),scene=new THREE.Scene(),camera=new THREE.PerspectiveCamera(),view=new InfantryView(scene);const snapshot=()=>JSON.stringify({...s.serialize(),lastSavedAt:0});const before=snapshot();view.update(s,camera);assert.equal(view.batches.body.count,3);assert.equal(view.batches.legs.count,6);assert.equal(snapshot(),before);f.hurt(f.soldiers[0],20);view.update(s,camera);assert.equal(view.batches.health.count,1);f.hurt(f.soldiers[0],100);view.update(s,camera);assert.equal(view.batches.body.count,3);s.time+=1;view.update(s,camera);assert.equal(view.batches.body.count,2);assert.equal(scene.children.length,9);
});
