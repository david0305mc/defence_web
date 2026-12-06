import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {HeroView} from '../dist/hero-view.js';
import * as THREE from '../dist/vendor/three.module.js';

function arena(id){const s=new Kingdom(null,{random:()=>.5});s.auto=false;s.running=true;s.buildings=s.buildings.filter(b=>b.type==='keep');s.rebuildOccupancy();s.infantry.tick(0);s.selectHero(id);s.setHeroAutoSkills(false);s.moveHero(8,6);for(let n=0;n<210;n++)s.tick(C.tick);s.startWave();s.spawnTimer=Infinity;return s;}
function enemy(s,x=9,z=6,hp=1000,role='normal'){const i=s.free.at(-1);s.spawn(role==='boss',false,role==='ranged');const u=s.units;u.x[i]=x;u.z[i]=z;u.hp[i]=u.maxHp[i]=hp;s.indexUnits();return i;}
function advance(s,time){for(let n=0;n<Math.ceil(time/C.tick);n++){s.time+=C.tick;s.hero.tick(C.tick);}}
const close=(a,b)=>assert.ok(Math.abs(a-b)<1e-4,`${a} != ${b}`);

test('all heroes expose QWER with correct targeting and reject out-of-state casts atomically',()=>{
 for(const id of ['guardian','duelist','ranger']){const s=new Kingdom();s.selectHero(id);const h=s.hero;assert.deepEqual(h.skillKeys,['q','w','e','r']);for(const key of h.skillKeys)assert.ok(s.heroSkill(key).error);assert.deepEqual(h.cooldowns,{q:0,w:0,e:0,r:0});}
 const h=arena('ranger').hero;assert.equal(h.skillTarget('w'),'self');assert.equal(h.skillTarget('e'),'enemy');assert.equal(arena('duelist').hero.skillTarget('e'),'self');
});
test('meditation heals over time with damage reduction and stops attacks until interrupted',()=>{
 const s=arena('duelist'),h=s.hero,i=enemy(s);h.hp=200;h.acquire();assert.deepEqual(s.heroSkill('w'),{});h.hurt(100);close(h.hp,160);const pos=[h.x,h.z];advance(s,1);close(h.hp,205);assert.equal(s.units.hp[i],1000);assert.deepEqual([h.x,h.z],pos);
 assert.ok(s.moveHero(12,12).error);assert.ok(h.wTime>0);assert.deepEqual(s.moveHero(7,6),{});assert.equal(h.wTime,0);h.hurt(100);close(h.hp,105);assert.ok(h.cooldowns.w>0);
});
test('meditation ends on attack order or successful skill; invalid commands keep the channel',()=>{
 for(const command of ['attack','e','q']){const s=arena('duelist'),h=s.hero,i=enemy(s);h.acquire();s.heroSkill('w');
  assert.ok(h.attackOrder({target:i,generation:0}).error);assert.ok(h.wTime>0);
  if(command==='attack')assert.deepEqual(h.attackOrder({target:i,generation:s.units.generation[i]}),{});
  else{h.cooldowns[command]=0;assert.deepEqual(s.heroSkill(command),{});}assert.equal(h.wTime,0);
 }
});
test('blade buff adds damage only while active and maintains an independent cooldown',()=>{
 const s=arena('duelist'),h=s.hero,i=enemy(s);s.heroSkill('e');h.hit(i);assert.equal(s.units.hp[i],951);assert.equal(h.cooldowns.q,0);assert.ok(s.heroSkill('e').error);h.target=-1;h.attack=100;advance(s,6.1);h.hit(i);assert.equal(s.units.hp[i],924);assert.equal(h.eTime,0);assert.ok(h.cooldowns.e>0);
});
test('new ultimates increase actual attack cadence, movement and Q recovery without guardian health or aura damage',()=>{
 for(const id of ['duelist','ranger']){
  const s=arena(id),h=s.hero,i=enemy(s),base=arena(id),j=enemy(base);h.acquire();base.hero.acquire();s.heroSkill('r');h.cooldowns.q=7;advance(s,2);advance(base,2);
  assert.ok(s.units.hp[i]<base.units.hp[j]);close(h.cooldowns.q,3);assert.equal(h.maxHp,C.heroRoster[id].hp);assert.equal(h.hp,h.maxHp);
  const x=h.x;h.step(h.x+2,h.z,.1);close(h.x-x,h.config.speed*h.config.r.moveSpeed*.1);
  h.attack=100;h.windup=0;const before=s.units.hp[i];advance(s,6.1);assert.equal(h.rTime,0);assert.equal(s.units.hp[i],before);assert.equal(h.hp,h.maxHp);assert.ok(Number.isFinite(h.hp));
 }
});
test('focused silver bolts retain passive, proc every two hits with a cap and expire back to three',()=>{
 const s=arena('ranger'),h=s.hero,i=enemy(s,10,6,10000);s.heroSkill('w');h.hit(i);h.hit(i);assert.equal(s.units.hp[i],9800);assert.equal(h.comboHits,0);
 h.attack=100;advance(s,6.1);h.hit(i);h.hit(i);assert.equal(s.units.hp[i],9750);h.hit(i);assert.equal(s.units.hp[i],9625);assert.equal(h.wTime,0);
});
test('push shot validates handle, range and walls before spending cooldown and does not hit recycled slots',()=>{
 const s=arena('ranger'),h=s.hero,i=enemy(s,10,6);const p={target:i,generation:s.units.generation[i]};s.damageUnit(i,9999);enemy(s,10,6);assert.ok(s.heroSkill('e',p).error);assert.equal(h.cooldowns.e,0);
 const current={target:i,generation:s.units.generation[i]};s.units.x[i]=20;assert.ok(s.heroSkill('e',current).error);s.units.x[i]=10;s.add('wall',9,6);s.rebuildOccupancy();assert.ok(s.heroSkill('e',current).error);assert.equal(s.units.hp[i],1000);assert.equal(h.cooldowns.e,0);
});
test('push shot stops at walls, stuns and cancels windups; lethal collision rewards only once',()=>{
 const s=arena('ranger'),h=s.hero,i=enemy(s,9,6,1000,'ranged');s.add('wall',11,6);s.rebuildOccupancy();s.units.cast[i]=1;s.units.castTarget[i]=s.keep.id;
 assert.deepEqual(s.heroSkill('e',{target:i,generation:s.units.generation[i]}),{});assert.ok(s.units.x[i]>9&&s.units.x[i]<10.5);assert.equal(s.units.hp[i],900);close(s.units.stun[i],1.5);assert.equal(s.units.cast[i],0);assert.equal(s.occupancy[Math.round(s.units.z[i])*25+Math.round(s.units.x[i])],0);
 let found=false;s.nearby(s.units.x[i],s.units.z[i],.1,j=>{if(i===j)found=true;});assert.ok(found);
 const t=arena('ranger'),j=enemy(t,9,6,90);t.add('wall',11,6);t.rebuildOccupancy();const gold=t.resources.gold;t.heroSkill('e',{target:j,generation:t.units.generation[j]});assert.equal(t.kills,1);assert.equal(t.resources.gold-gold,4);assert.equal(t.free.filter(i=>i===j).length,1);
});
test('boss push resistance applies slow and map edges do not grant wall collision damage',()=>{
 const s=arena('ranger'),i=enemy(s,9,6,1000,'boss');s.heroSkill('e',{target:i,generation:s.units.generation[i]});assert.equal(s.units.x[i],9);assert.equal(s.units.hp[i],940);assert.equal(s.units.stun[i],0);assert.equal(s.units.slowFactor[i],.5);
 const t=arena('ranger');t.hero.x=t.hero.goalX=22;const j=enemy(t,24,6);t.heroSkill('e',{target:j,generation:t.units.generation[j]});assert.ok(t.units.x[j]<24.5);assert.equal(t.units.stun[j],0);assert.equal(t.units.hp[j],940);
});
test('stun suspends movement and attacks in the full simulation, expires and resets on slot reuse',()=>{
 const s=arena('ranger'),h=s.hero,i=enemy(s,8.7,6);h.attack=100;s.units.stun[i]=.5;const start=[s.units.x[i],s.units.z[i]],hp=h.hp;for(let n=0;n<10;n++)s.tick(C.tick);assert.deepEqual([s.units.x[i],s.units.z[i]],start);assert.equal(h.hp,hp);
 for(let n=0;n<10;n++)s.tick(C.tick);assert.equal(s.units.stun[i],0);assert.ok(h.hp<hp);s.units.stun[i]=1;s.damageUnit(i,9999);assert.equal(enemy(s),i);assert.equal(s.units.stun[i],0);
});
test('buffs clear on death, revival, preparation and restore without altering saved selection',()=>{
 for(const id of ['duelist','ranger']){const s=arena(id),h=s.hero;s.heroSkill('w');if(id==='duelist')s.heroSkill('e');s.heroSkill('r');h.hurt(99999);assert.equal(h.wTime+h.eTime+h.rTime,0);advance(s,22.1);assert.equal(h.hp,h.config.hp);
  for(const key of ['w','e','r'])h.cooldowns[key]=0;s.heroSkill('w');s.heroSkill('r');const restored=new Kingdom(s.serialize());assert.equal(restored.hero.id,id);assert.equal(restored.hero.wTime+restored.hero.eTime+restored.hero.rTime,0);s.finish(true);s.continue();assert.equal(h.wTime+h.eTime+h.rTime,0);assert.equal(h.hp,h.maxHp);
 }
});
test('automatic skills use both new kits, reserve meditation for low health and respect movement priority',()=>{
 for(const id of ['duelist','ranger']){const s=arena(id),h=s.hero;for(let n=0;n<3;n++)enemy(s,8.7,6+n*.1);s.setHeroAutoSkills(true);s.moveHero(7,6);advance(s,.1);assert.deepEqual(h.cooldowns,{q:0,w:0,e:0,r:0});h.marching=false;h.goalX=h.x;h.goalZ=h.z;h.acquire();advance(s,.1);assert.ok(h.cooldowns.q>0);assert.ok(h.cooldowns.e>0);assert.ok(h.cooldowns.r>0);if(id==='ranger')assert.ok(h.cooldowns.w>0);else{assert.equal(h.cooldowns.w,0);h.hp=100;advance(s,.3);assert.ok(h.wTime>0);}}
});
test('new buff visuals use bounded finite matrices without guardian giant scaling or simulation mutation',()=>{
 const scene=new THREE.Scene(),view=new HeroView(scene),camera=new THREE.PerspectiveCamera();
 for(const id of ['duelist','ranger']){const s=arena(id),h=s.hero;s.heroSkill('w');s.heroSkill('r');const hp=h.hp;view.update(s,camera);assert.equal(h.hp,hp);assert.ok(view.aura.visible);assert.equal(view.zone.visible,false);close(view.displayScale,1.45);assert.equal(scene.children.length,12);for(const m of [view.body,view.aura,view.zone]){m.updateMatrix();assert.ok(m.matrix.elements.every(Number.isFinite));}assert.ok(view.body.instanceMatrix.array.every(Number.isFinite));}
});
