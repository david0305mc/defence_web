import test from 'node:test';
import assert from 'node:assert/strict';
import {Kingdom} from '../dist/simulation.js';
import {CONFIG as C} from '../dist/config.js';
import {HeroView} from '../dist/hero-view.js';
import * as THREE from '../dist/vendor/three.module.js';

function arena(id){const s=new Kingdom(null,{random:()=>.5});s.auto=false;s.running=true;s.buildings=s.buildings.filter(b=>b.type==='keep');s.rebuildOccupancy();s.infantry.tick(0);s.selectHero(id);s.setHeroAutoSkills(false);s.moveHero(8,6);for(let n=0;n<150;n++)s.tick(C.tick);s.startWave();s.spawnTimer=Infinity;return s;}
function enemy(s,x=s.hero.x+.7,z=s.hero.z,hp=1000,role='normal'){const i=s.free.at(-1);s.spawn(role==='boss',role==='siege',role==='ranged');s.units.x[i]=x;s.units.z[i]=z;s.units.hp[i]=s.units.maxHp[i]=hp;s.indexUnits();return i;}
function tick(s,seconds){for(let n=0;n<Math.ceil(seconds/C.tick);n++){s.time+=C.tick;s.hero.tick(C.tick);}}

test('one deployment slot switches only in preparation, preserves guardian growth and is atomic on failure',()=>{
 const s=new Kingdom();s.hero.stacks=123;const resources={...s.resources};assert.deepEqual(s.selectHero('duelist'),{});assert.equal(s.hero.id,'duelist');assert.equal(s.hero.hp,420);assert.equal(s.hero.stacks,123);const h=s.hero;
 assert.ok(s.selectHero('invalid').error);assert.equal(s.hero,h);assert.deepEqual(s.selectHero('duelist'),{});assert.equal(s.hero,h);
 s.startWave();assert.ok(s.selectHero('ranger').error);h.hurt(9999);assert.ok(s.selectHero('guardian').error);assert.equal(s.hero,h);assert.deepEqual(s.resources,resources);
 s.state='result';assert.ok(s.selectHero('guardian').error);s.state='preparation';assert.deepEqual(s.selectHero('guardian'),{});assert.equal(s.hero.stacks,123);
});
test('a blocked keep exit or disabled benchmark prevents deployment without replacing the hero',()=>{
 const s=new Kingdom();for(let x=11;x<=13;x++){s.add('wall',x,10);s.add('wall',x,14);}for(let z=11;z<=13;z++){s.add('wall',10,z);s.add('wall',14,z);}s.rebuildOccupancy();const h=s.hero;assert.ok(s.selectHero('ranger').error);assert.equal(s.hero,h);
 const b=new Kingdom(null,{heroEnabled:false});assert.ok(b.selectHero('duelist').error);assert.equal(b.hero.enabled,false);
});
test('v6 saves selection and guardian growth; v1-v5 default to guardian and malformed selection is rejected',()=>{
 const s=new Kingdom();s.hero.stacks=321;s.selectHero('ranger');s.setHeroAutoSkills(false);const raw=s.serialize(),restored=new Kingdom(raw);assert.equal(raw.saveVersion,6);assert.equal(restored.hero.id,'ranger');assert.equal(restored.hero.stacks,321);assert.equal(restored.hero.autoSkills,false);
 for(const id of [null,undefined,'__proto__','unknown',42])assert.throws(()=>new Kingdom({...raw,hero:{...raw.hero,selected:id}}));
 const old={...raw,saveVersion:5,hero:{stacks:321,autoSkills:false}};assert.equal(new Kingdom(old).hero.id,'guardian');assert.equal(new Kingdom(old).hero.stacks,321);
});
test('duelist attacks faster and sweep hits at most five reachable enemies through central rewards',()=>{
 const s=arena('duelist'),h=s.hero,ids=[];for(let n=0;n<7;n++)ids.push(enemy(s,h.x+.65,h.z+n*.07,60));h.acquire();assert.deepEqual(s.heroSkill('q'),{});assert.equal(ids.filter(i=>!s.units.active[i]).length,5);assert.equal(s.kills,5);assert.equal(h.stacks,0);assert.ok(h.cooldowns.q>0);assert.ok(s.heroSkill('q').error);
 const target=ids.find(i=>s.units.active[i]);s.units.hp[target]=1000;tick(s,1.1);assert.ok(s.units.hp[target]<=1000-54);assert.equal(h.hp,h.maxHp);
});
test('sweep cannot hit through walls and invalid skills consume no cooldown',()=>{
 const s=arena('duelist'),h=s.hero;assert.ok(s.heroSkill('q').error);assert.ok(s.heroSkill('unknown').error);assert.equal(h.cooldowns.q,0);const a=enemy(s,h.x,h.z+.6),b=enemy(s,h.x+2,h.z);s.add('wall',Math.round(h.x)+1,Math.round(h.z));s.rebuildOccupancy();h.acquire();s.heroSkill('q');assert.ok(s.units.hp[a]<1000);assert.equal(s.units.hp[b],1000);
});
test('ranger attacks at range, prefers elites and never blocks enemies',()=>{
 const s=arena('ranger'),h=s.hero;enemy(s,h.x+.6,h.z);const boss=enemy(s,h.x+4,h.z,1000,'boss');h.acquire();assert.equal(h.target,boss);const start=[h.x,h.z];tick(s,.5);assert.equal(s.units.hp[boss],975);assert.deepEqual([h.x,h.z],start);assert.equal(h.blocks(boss),false);
});
test('ranger third-hit damage is capped and consecutive hits reset on target or generation change',()=>{
 const s=arena('ranger'),h=s.hero,a=enemy(s,h.x+3,h.z,10000),b=enemy(s,h.x+2,h.z,10000);h.hit(a);h.hit(a);h.hit(a);assert.equal(s.units.hp[a],10000-75-100);assert.equal(h.comboHits,0);
 h.hit(a);h.hit(a);h.hit(b);assert.equal(h.comboHits,1);assert.equal(s.units.hp[b],9975);s.damageUnit(b,99999);const recycled=enemy(s,h.x+2,h.z,10000);assert.equal(recycled,b);h.hit(recycled);assert.equal(h.comboHits,1);assert.equal(s.units.hp[recycled],9975);
});
test('ranger dodge stops before occupied cells, deals one hit and retains vulnerability',()=>{
 const s=arena('ranger'),h=s.hero,i=enemy(s,h.x+2,h.z);s.add('wall',Math.round(h.x)-1,Math.round(h.z));s.rebuildOccupancy();h.acquire();const start=h.x;assert.deepEqual(s.heroSkill('q'),{});assert.ok(h.x<start&&h.x>=Math.round(start)-.5);assert.equal(s.occupancy[Math.round(h.z)*C.size+Math.round(h.x)],0);assert.equal(s.units.hp[i],930);assert.equal(h.cooldowns.q,7);const hp=h.hp;h.hurt(10);assert.equal(h.hp,hp-10);
});
test('new heroes retain movement priority, auto skills, death and identity-specific revival',()=>{
 for(const id of ['duelist','ranger']){const s=arena(id),h=s.hero;enemy(s);s.setHeroAutoSkills(true);s.moveHero(5,6);tick(s,.2);assert.equal(h.cooldowns.q,0);assert.ok(h.marching);tick(s,2);enemy(s);tick(s,.3);assert.ok(h.cooldowns.q>0);h.hurt(99999);tick(s,21.9);assert.equal(h.hp,0);tick(s,.2);assert.equal(h.hp,C.heroRoster[id].hp);assert.equal(h.id,id);}
});
test('new hero views reuse bounded batches and do not mutate simulation; ranger bolt is visible',()=>{
 const scene=new THREE.Scene(),view=new HeroView(scene),camera=new THREE.PerspectiveCamera();
 for(const id of ['duelist','ranger']){const s=arena(id),h=s.hero,i=enemy(s);h.acquire();if(id==='ranger')h.hit(i);else h.cast('q');const before=JSON.stringify({...s.serialize(),lastSavedAt:0});view.update(s,camera);assert.equal(JSON.stringify({...s.serialize(),lastSavedAt:0}),before);assert.equal(view.body.count,id==='duelist'?42:41);assert.equal(view.horns.count,0);assert.equal(scene.children.length,18);if(id==='ranger')assert.equal(view.flames.count,1);}
});


test('all heroes enter in front of the keep on new game, selection, restore and revival',()=>{
 const s=new Kingdom();
 for(const id of ['guardian','duelist','ranger']){
  assert.deepEqual(s.selectHero(id),{});const h=s.hero;assert.deepEqual([h.x,h.z],[13,14]);
  assert.equal(s.occupancy[h.z*C.size+h.x],0);assert.deepEqual([h.goalX,h.goalZ],[h.x,h.z]);
  const restored=new Kingdom(s.serialize());assert.deepEqual([restored.hero.x,restored.hero.z],[13,14]);
  h.hurt(99999);tick(s,22.1);assert.deepEqual([h.x,h.z],[13,14]);assert.equal(h.hp,h.maxHp);
 }
});
test('occupied foreground chooses the next free keep edge without spawning inside buildings',()=>{
 const s=new Kingdom(),h=s.hero;s.add('wall',13,14);s.rebuildOccupancy();h.hurt(99999);tick(s,22.1);
 assert.deepEqual([h.x,h.z],[12,14]);assert.equal(s.occupancy[h.z*C.size+h.x],0);
 s.selectHero('ranger');assert.deepEqual([s.hero.x,s.hero.z],[12,14]);
});
