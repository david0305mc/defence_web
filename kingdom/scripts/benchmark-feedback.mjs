// CPU-only: real simulation + overlay projection/model, no Canvas raster or WebGL.
import {execFileSync} from 'node:child_process';
import {readFileSync,writeFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {performance} from 'node:perf_hooks';
import os from 'node:os';
import assert from 'node:assert/strict';
import * as THREE from '../dist/vendor/three.module.js';
import {BattleFixture,Samples} from '../dist/benchmark.js';
import {CombatOverlay} from '../dist/combat-overlay.js';
const baselineCommit='910cbeb1f0df3d7d59872be559a06ece8bd58b95';
const baseline=execFileSync('git',['show',`${baselineCommit}:kingdom/dist/simulation.js`],{encoding:'utf8'}).replace("'./config.js'",JSON.stringify(new URL('../dist/config.js',import.meta.url).href));
const oldUrl='data:text/javascript;base64,'+Buffer.from(baseline).toString('base64');
const fixtureSource=readFileSync(new URL('../dist/benchmark.js',import.meta.url),'utf8').replace("'./simulation.js'",JSON.stringify(oldUrl)).replace("'./config.js'",JSON.stringify(new URL('../dist/config.js',import.meta.url).href));
const {BattleFixture:OldFixture}=await import('data:text/javascript;base64,'+Buffer.from(fixtureSource).toString('base64'));
const camera=new THREE.OrthographicCamera(-41,41,23,-23,.1,250);camera.position.set(30,37,34);camera.lookAt(0,0,0);camera.updateMatrixWorld();
const ctx={setTransform(){},clearRect(){},fillRect(){},strokeText(){},fillText(){}};
function run(scenario,repeat){
  const before=new OldFixture(scenario),after=new BattleFixture(scenario),view=new CombatOverlay({getContext:()=>ctx});view.resize(1280,720,1);
  const oldTicks=new Samples(1800),newTicks=new Samples(1800),overlay=new Samples(1800);let peakDrawnBars=0,peakDrawnNumbers=0;
  for(let i=0;i<2700;i++){
    let oldMs,newMs;
    const oldStep=()=>{const t=performance.now();before.tick();oldMs=performance.now()-t;};
    const newStep=()=>{const t=performance.now();after.tick();newMs=performance.now()-t;};
    if(repeat%2){newStep();oldStep();}else{oldStep();newStep();}
    const t=performance.now();view.render(after.sim,camera,after.sim.time);view.render(after.sim,camera,after.sim.time+1/60);const overlayMs=performance.now()-t;
    if(i>=900){oldTicks.add(oldMs);newTicks.add(newMs);overlay.add(overlayMs);peakDrawnBars=Math.max(peakDrawnBars,view.drawnBars);peakDrawnNumbers=Math.max(peakDrawnNumbers,view.drawnNumbers);}
    before.sim.events.length=0;after.sim.events.length=0;
  }
  assert.deepEqual(after.sim.units,before.sim.units);assert.deepEqual(after.sim.buildings,before.sim.buildings);assert.deepEqual(after.sim.resources,before.sim.resources);assert.equal(after.sim.kills,before.sim.kills);
  return {scenario,repeat,combatMatchesBaseline:true,activeEnemies:after.sim.alive,beforeTick:oldTicks.summary(),afterTick:newTicks.summary(),overlayPreparationPerTwoFrames:overlay.summary(),pool:view.model.stats(),peakDrawnBars,peakDrawnNumbers,feedDropped:after.sim.damageFeed.dropped,raw:{beforeTick:oldTicks.raw(),afterTick:newTicks.raw(),overlay:overlay.raw()}};
}
for(const s of ['archer','splash'])run(s,0);
const results=[];for(let repeat=1;repeat<=3;repeat++)for(const s of ['archer','splash'])results.push(run(s,repeat));
const sourceHashes=Object.fromEntries(['simulation.js','damage-feedback.js','combat-overlay.js','game.js'].map(file=>[file,createHash('sha256').update(readFileSync(new URL(`../dist/${file}`,import.meta.url))).digest('hex')]));
const report={kind:'health-damage-feedback-cpu-only',measuredAt:new Date().toISOString(),baselineCommit,sourceHashes,environment:{node:process.version,os:os.release(),cpu:os.cpus()[0].model},profile:{seed:20261204,activeEnemies:500,warmupSeconds:30,recordSeconds:60,tickHz:30,renderStepsPerTick:2,projectionViewport:{width:1280,height:720},scope:'Simulation and overlay model/projection/preparation only. Canvas drawing is stubbed; excludes text rasterization, compositing, WebGL, GPU, real FPS.'},results};
const i=process.argv.indexOf('--output');if(i<0||!process.argv[i+1])throw Error('Provide --output <path>');writeFileSync(process.argv[i+1],JSON.stringify(report)+'\n');
console.log(JSON.stringify({...report,results:results.map(({raw,...r})=>r)},null,2));
