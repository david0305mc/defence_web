// Deterministic balance probes, not a player win-rate estimate. No rendering.
import {CONFIG as C} from '../dist/config.js';
import {Kingdom} from '../dist/simulation.js';
import {seededRandom} from '../dist/benchmark.js';
import {pathToFileURL} from 'node:url';

const additions=[['cannon',10,8],['frost',14,8],['archer',12,5],['cannon',7,13],['frost',17,10],['archer',12,16]];
const towers=s=>s.buildings.filter(b=>['archer','cannon','frost'].includes(b.type));
export function prepare(s,develop=true){
  s.auto=false;
  // Exactly one normal preparation period. Income, repairs, construction and
  // upgrades all go through the real simulation; no injected gold or free HP.
  for(let t=0;t<1800;t++){s.tick(C.tick);s.events.length=0;}
  if(!develop)return;
  s.recoverAll();
  if(s.wave>=6&&s.keep.level===1)s.upgrade(s.keep.id);
  for(const [type,x,z] of additions)if(!s.buildings.some(b=>b.x===x&&b.z===z))s.build(type,x,z);
  const level=Math.min(5,1+Math.floor((s.wave+1)/3));
  for(let n=2;n<=level;n++)for(const b of towers(s))if(b.level<n)s.upgrade(b.id);
  for(const b of towers(s))s.setTargetPriority(b.id,b.type==='archer'?'ranged':'keep');
}
export function battle(s,pursue=false){
  const start=s.time;let peak=0;s.startWave();
  for(let t=0;t<18000&&s.state==='battle';t++){
    // Optional player-style cleanup: after the last spawn, send the hero toward
    // a remaining enemy every two seconds. Only movement commands, no free damage.
    if(pursue&&t%60===0&&s.spawned>=s.waveSpawns.length&&s.hero.hp>0){
      let nearest=-1,distance=Infinity;
      for(let i=0;i<C.capacity;i++)if(s.units.active[i]){
        const d=Math.hypot(s.units.x[i]-s.hero.x,s.units.z[i]-s.hero.z);
        if(d<distance){nearest=i;distance=d;}
      }
      if(nearest>=0&&distance>s.hero.config.leash)s.moveHero(Math.round(s.units.x[nearest]),Math.round(s.units.z[nearest]));
    }
    s.tick(C.tick);s.events.length=0;peak=Math.max(peak,s.alive);
  }
  return {wave:s.wave,win:s.result?.win??false,timeout:s.state==='battle',seconds:+(s.time-start).toFixed(1),keepPercent:+(100*s.keep.hp/s.keep.maxHp).toFixed(1),ruins:s.buildings.filter(b=>b.hp<=0).length,peak,kills:s.waveKills,gold:Math.floor(s.resources.gold),wood:Math.floor(s.resources.wood),stone:Math.floor(s.resources.stone),towerLevels:towers(s).map(b=>b.level)};
}
export function campaign(seed=1,develop=true,maxWave=20,pursue=false){
  const s=new Kingdom(null,{random:seededRandom(seed)});s.running=true;
  const results=[];
  for(let wave=1;wave<=maxWave;wave++){
    prepare(s,develop);const result=battle(s,pursue);results.push(result);
    if(!result.win)break;s.continue();
  }
  return results;
}
export function probes(seed=1){
  // Isolated equipment checkpoints expose every wave even when a campaign dies.
  // These have supplied equipment/resources and are NOT an economy validation.
  return C.waves.map((_,i)=>{
    const s=new Kingdom(null,{random:seededRandom(seed)});s.running=true;s.wave=i+1;
    s.resources={gold:1e6,wood:1e6,stone:1e6};prepare(s);
    return battle(s);
  });
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
  const results={method:'60s preparation, purchased upgrades, guardian auto skills; no meteor, emergency repair or fusion. Commanded campaigns only move the hero to clean up remaining enemies after spawning.',seeds:[1,2,3,4,5],campaigns:[],commanded:[],unbuilt:[],probes:[]};
  for(const seed of results.seeds){results.campaigns.push({seed,waves:campaign(seed)});results.commanded.push({seed,waves:campaign(seed,true,20,true)});results.unbuilt.push({seed,waves:campaign(seed,false)});results.probes.push({seed,waves:probes(seed)});}
  process.stdout.write(JSON.stringify(results,null,2)+'\n');
}
