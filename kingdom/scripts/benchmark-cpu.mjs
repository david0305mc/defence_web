// Headless CPU exploration only. This does not measure rendering or browser FPS.
import {performance} from 'node:perf_hooks';
import os from 'node:os';
import {readFileSync,writeFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {BattleFixture,SCENARIOS,DEFAULT_SEED,Measurements,BENCHMARK_VERSION} from '../dist/benchmark.js';
import {CONFIG as C} from '../dist/config.js';

const outputIndex=process.argv.indexOf('--output');
if(outputIndex!==-1&&!process.argv[outputIndex+1])throw Error('--output requires a file path');
const sourceHashes=Object.fromEntries(['config.js','simulation.js','benchmark.js'].map(file=>[file,createHash('sha256').update(readFileSync(new URL(`../dist/${file}`,import.meta.url))).digest('hex')]));
const report={benchmarkVersion:BENCHMARK_VERSION,kind:'headless-cpu-only',measuredAt:new Date().toISOString(),environment:{node:process.version,platform:os.platform(),release:os.release(),arch:os.arch(),cpu:os.cpus()[0]?.model,logicalProcessors:os.cpus().length},sourceHashes,results:[]};
for(const scenario of Object.keys(SCENARIOS)){
  const fixture=new BattleFixture(scenario,DEFAULT_SEED),s=fixture.sim,metrics=new Measurements();
  for(let i=0;i<900;i++){fixture.tick();s.events.length=0;}
  const originalTick=s.tick.bind(s);s.tick=dt=>{const t=performance.now();originalTick(dt);metrics.tick.add(performance.now()-t);};
  const pathStart=performance.now();s.updateField();const initialPathMs=performance.now()-pathStart;
  let activeMin=Infinity,activeMax=0,invalid=0,overlaps=0;
  const beforeKills=s.kills,beforeRecycled=fixture.recycled,beforeReplenished=fixture.replenished,started=performance.now();
  for(let i=0;i<5400;i++){
    const t=performance.now();fixture.tick();metrics.harness.add(Math.max(0,performance.now()-t-metrics.tick.values[metrics.tick.length-1]));
    s.events.length=0;activeMin=Math.min(activeMin,s.alive);activeMax=Math.max(activeMax,s.alive);
    if(i%30===0){const check=fixture.inspect();invalid+=check.invalid;overlaps+=check.overlaps;}
  }
  const wallMilliseconds=performance.now()-started;
  if(activeMin!==500||activeMax!==500||invalid||overlaps||s.state!=='battle')throw Error(`Invalid fixture: ${scenario}`);
  report.results.push({scenario,seed:DEFAULT_SEED,targetActive:500,warmupSimulatedSeconds:30,recordSimulatedSeconds:180,recordTicks:5400,wallMilliseconds,activeMin,activeMax,invalidPositions:invalid,liveBuildingOverlaps:overlaps,kills:s.kills-beforeKills,replenished:fixture.replenished-beforeReplenished,recycled:fixture.recycled-beforeRecycled,initialPathMs,tickMilliseconds:metrics.tick.summary(),harnessMilliseconds:metrics.harness.summary(),rawMilliseconds:{tick:metrics.tick.raw(),harness:metrics.harness.raw()},browserFps:null,gpuTimeMs:null});
}
if(outputIndex!==-1)writeFileSync(process.argv[outputIndex+1],JSON.stringify(report,null,2)+'\n');
console.log(JSON.stringify({kind:report.kind,environment:report.environment,results:report.results.map(({rawMilliseconds,...r})=>r)},null,2));
