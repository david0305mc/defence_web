// CPU scene/effect preparation comparison. No WebGL/GPU/FPS claim.
import {execFileSync} from 'node:child_process';
import {performance} from 'node:perf_hooks';
import {writeFileSync,readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import os from 'node:os';
import assert from 'node:assert/strict';
import * as THREE from '../dist/vendor/three.module.js';
import {CONFIG as C} from '../dist/config.js';
import {BattleFixture,Samples} from '../dist/benchmark.js';
import {CombatEffects} from '../dist/combat-effects.js';

const scenarioIndex=process.argv.indexOf('--scenario'),scenario=scenarioIndex<0?'splash':process.argv[scenarioIndex+1];
if(!['splash','archer'].includes(scenario))throw Error('Scenario must be splash or archer');
const baselineCommit='d82cdf4bc4a2b7c1cbd15aa392d146eae4f47a96';
const baseline=execFileSync('git',['show',`${baselineCommit}:kingdom/dist/game.js`],{encoding:'utf8'});
const baselineSimulation=execFileSync('git',['show',`${baselineCommit}:kingdom/dist/simulation.js`],{encoding:'utf8'}).replace("'./config.js'",JSON.stringify(new URL('../dist/config.js',import.meta.url).href));
const simulationUrl='data:text/javascript;base64,'+Buffer.from(baselineSimulation).toString('base64');
const baselineFixture=readFileSync(new URL('../dist/benchmark.js',import.meta.url),'utf8').replace("'./simulation.js'",JSON.stringify(simulationUrl)).replace("'./config.js'",JSON.stringify(new URL('../dist/config.js',import.meta.url).href));
const {BattleFixture:OldFixture}=await import('data:text/javascript;base64,'+Buffer.from(baselineFixture).toString('base64'));
const oldFixture=new OldFixture(scenario),newFixture=new BattleFixture(scenario);
for(let i=0;i<2700;i++){oldFixture.tick();newFixture.tick();oldFixture.sim.events.length=0;newFixture.sim.events.length=0;}
for(const key of Object.keys(oldFixture.sim.units))assert.deepEqual(newFixture.sim.units[key],oldFixture.sim.units[key]);
assert.deepEqual(newFixture.sim.resources,oldFixture.sim.resources);assert.deepEqual(newFixture.sim.buildings,oldFixture.sim.buildings);assert.equal(newFixture.sim.kills,oldFixture.sim.kills);
const effectCode=baseline.slice(baseline.indexOf('function spawnEffect('),baseline.indexOf('function resize('));
const makeLegacy=new Function('THREE','C',`const scene=new THREE.Scene(),effects=[],mats=new Map(),sfx=()=>{},world=v=>(v-12)*C.cellSize;
  function mesh(parent,geo,c,x=0,y=0,z=0){const m=new THREE.Mesh(geo,c);m.position.set(x,y,z);parent.add(m);return m;}
  ${effectCode}
  return {scene,emit:spawnEffect,update:updateEffects};`);
const fixture=new BattleFixture(scenario);
for(let i=0;i<900;i++){fixture.tick();fixture.sim.events.length=0;}
const trace=[];let cannonEvents=0,arrowEvents=0,deathEvents=0;
for(let i=0;i<1800;i++){
  fixture.tick();const events=fixture.sim.events.filter(e=>e.kind==='cannon'||e.kind==='archer'||e.type==='death');
  for(const e of events){if(e.kind==='cannon')cannonEvents++;else if(e.kind==='archer')arrowEvents++;else deathEvents++;}
  trace.push(events);fixture.sim.events=[];
}
function run(mode){
  const scene=mode==='legacy'?null:new THREE.Scene(),fx=mode==='legacy'?makeLegacy(THREE,C):new CombatEffects(scene);
  const actualScene=mode==='legacy'?fx.scene:scene,samples=new Samples(4096),geometries=new WeakSet(),materials=new WeakSet();
  let geometryCreates=0,materialCreates=0,peakDrawObjects=0;
  const count=object=>object.traverse(n=>{if(n.geometry&&!geometries.has(n.geometry)){geometries.add(n.geometry);geometryCreates++;}if(n.material&&!materials.has(n.material)){materials.add(n.material);materialCreates++;}});
  actualScene.children.forEach(count);actualScene.addEventListener('childadded',e=>count(e.child));
  const emit=e=>{if(mode==='legacy')fx.emit(e);else if(e.kind==='cannon')fx.cannon((e.from.x-12)*C.cellSize,1.5,(e.from.z-12)*C.cellSize,(e.x-12)*C.cellSize,(e.z-12)*C.cellSize,C.buildings.cannon.splash*C.cellSize);else if(e.kind==='archer')fx.arrow((e.from.x-12)*C.cellSize,2.3,(e.from.z-12)*C.cellSize,(e.x-12)*C.cellSize,(e.z-12)*C.cellSize);else fx.death((e.x-12)*C.cellSize,(e.z-12)*C.cellSize,e.boss);};
  for(const events of trace){
    const t=performance.now();for(const e of events)emit(e);fx.update(1/60);actualScene.updateMatrixWorld();fx.update(1/60);actualScene.updateMatrixWorld();samples.add(performance.now()-t);
    peakDrawObjects=Math.max(peakDrawObjects,actualScene.children.filter(n=>n.visible&&(n.isMesh||n.isLine)&&(n.count===undefined||n.count>0)).length);
  }
  const result={mode,cpuMillisecondsPerTwoFrames:samples.summary(),geometryCreates,materialCreates,peakDrawObjects,pool:mode==='pooled'?fx.stats():null,rawMilliseconds:samples.raw()};
  if(mode==='pooled')fx.dispose();else fx.update(10);
  return result;
}
// Warm both code paths before three alternating measured runs.
run('legacy');run('pooled');
const results=[];for(let repeat=0;repeat<3;repeat++)for(const mode of repeat%2?['pooled','legacy']:['legacy','pooled'])results.push({repeat:repeat+1,...run(mode)});
const sourceHashes=Object.fromEntries(['simulation.js','combat-effects.js','game.js'].map(file=>[file,createHash('sha256').update(readFileSync(new URL(`../dist/${file}`,import.meta.url))).digest('hex')]));
const report={kind:'effect-scene-preparation-cpu-only',baselineCommit,combatMatchesBaseline:true,measuredAt:new Date().toISOString(),environment:{node:process.version,os:os.release(),cpu:os.cpus()[0].model},profile:{scenario,seed:20261204,activeEnemies:500,warmupSimulationSeconds:30,traceSimulationSeconds:60,traceTicks:1800,renderStepsPerTick:2,cannonEvents,arrowEvents,deathEvents,scope:'Cannon, arrow and death effects only; excludes other VFX, unit rendering, audio and GPU. Scene resource-count instrumentation included.'},sourceHashes,results};
const i=process.argv.indexOf('--output');if(i<0||!process.argv[i+1])throw Error('Provide --output <path>');writeFileSync(process.argv[i+1],JSON.stringify(report)+'\n');
console.log(JSON.stringify({...report,results:results.map(({rawMilliseconds,...r})=>r)},null,2));
