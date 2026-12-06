// CPU exploration only: this does not measure rendered frames, GPU or mobile FPS.
import {BattleFixture,Samples} from '../dist/benchmark.js';
import {Hero} from '../dist/hero.js';
import {HeroView} from '../dist/hero-view.js';
import * as THREE from '../dist/vendor/three.module.js';
import os from 'node:os';
const results=[];
for(const id of ['duelist','ranger'])for(const count of [500,1000,2000]){
 const f=new BattleFixture('splash',20261206),s=f.sim,view=new HeroView(new THREE.Scene()),camera=new THREE.PerspectiveCamera(),ticks=new Samples(),render=new Samples();s.wave=20;f.target=count;s.hero=new Hero(s,{selected:id});const h=s.hero;
 const front=()=>{h.x=h.goalX=12;h.z=h.goalZ=5;h.marching=false;h.revision=-1;h.ensureField();};front();f.refill();let invalid=0,overlaps=0,heroOverlaps=0,deaths=0,wasAlive=true;const casts={q:0,w:0,e:0,r:0},cast=h.castSpecial.bind(h);h.castSpecial=(key,p)=>{const result=cast(key,p);if(!result.error)casts[key]++;return result;};
 for(let t=0;t<1200;t++){
  let start=performance.now();f.tick();if(t>=300)ticks.add(performance.now()-start);s.events.length=0;
  start=performance.now();view.update(s,camera,1/30);if(t>=300)render.add(performance.now()-start);
  if(wasAlive&&h.hp<=0)deaths++;if(!wasAlive&&h.hp>0)front();wasAlive=h.hp>0;
  if(h.hp>0&&s.occupancy[Math.round(h.z)*25+Math.round(h.x)])heroOverlaps++;if(!Number.isFinite(h.x)||!Number.isFinite(h.z))invalid++;
  if(t%30===0){const v=f.inspect();invalid+=v.invalid;overlaps+=v.overlaps;}
 }
 results.push({hero:id,count,casts,deaths,heroOverlaps,invalid,overlaps,tickMs:ticks.summary(),heroMatrixMs:render.summary()});
}
console.log(JSON.stringify({cpu:os.cpus()[0].model,node:process.version,scenario:'wave20 sustained enemies; splash towers; automatic hero initially/after revival placed on empty front tile12,5; real health/deaths; 300 warmup+900 samples; CPU only, no rendered frames',results},null,2));
