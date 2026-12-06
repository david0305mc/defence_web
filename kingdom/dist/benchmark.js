import {CONFIG as C} from './config.js';
import {Kingdom} from './simulation.js';

export const BENCHMARK_VERSION = 1;
export const SCENARIOS = Object.freeze({movement:'이동',siege:'밀폐 공성',archer:'궁수 타워',splash:'대포 · 빙결'});
export const DEFAULT_SEED = 20261204;
export function seededRandom(seed) {
  let state=seed>>>0;
  return ()=>{state=(state+0x6D2B79F5)>>>0;let t=state;t=Math.imul(t^(t>>>15),t|1);t^=t+Math.imul(t^(t>>>7),t|61);return ((t^(t>>>14))>>>0)/4294967296;};
}

// Test fixtures use the production simulation. No save, DOM, or network APIs.
export class BattleFixture {
  constructor(scenario='splash',seed=DEFAULT_SEED) {
    if(!Object.hasOwn(SCENARIOS,scenario))throw Error('Unknown benchmark scenario');
    this.scenario=scenario;this.seed=seed>>>0;this.target=500;this.recycled=0;this.replenished=0;
    const s=this.sim=new Kingdom(null,{random:seededRandom(this.seed),heroEnabled:false});
    s.buildings=[];s.nextId=1;s.add('keep',11,11);
    if(scenario!=='movement'){
      for(let x=8;x<=16;x++){s.add('wall',x,8);s.add('wall',x,16);}
      for(let z=9;z<16;z++){s.add('wall',8,z);s.add('wall',16,z);}
    }
    if(scenario==='archer'||scenario==='splash'){
      const positions=[[9,9],[12,9],[15,9],[9,12],[15,12],[9,15],[12,15],[15,15]];
      positions.forEach(([x,z],i)=>s.add(scenario==='archer'?'archer':i%2?'frost':'cannon',x,z));
    }
    // Explicit sustained-load fixture: attacks remain real, buildings survive the run.
    for(const b of s.buildings)b.hp=b.maxHp=1e9;
    s.auto=false;s.running=true;s.startWave();s.spawnTimer=Infinity;s.spawned=0;
    s.rebuildOccupancy();s.updateField();this.refill();s.events.length=0;s.version++;
  }
  refill(){const s=this.sim;while(s.alive<this.target){const i=s.free[s.free.length-1];if(!s.spawn())throw Error('Enemy pool exhausted');s.units.z[i]=1+s.random()*4;this.replenished++;}}
  tick(dt=C.tick){
    const s=this.sim;s.tick(dt);
    if(this.scenario==='movement')for(let i=0;i<C.capacity;i++)if(s.units.active[i]&&s.units.z[i]>9.5){s.units.active[i]=0;s.free.push(i);s.alive--;this.recycled++;}
    this.refill();
  }
  inspect(){
    const s=this.sim,u=s.units;let active=0,invalid=0,overlaps=0;
    for(let i=0;i<C.capacity;i++)if(u.active[i]){active++;const x=u.x[i],z=u.z[i];if(!Number.isFinite(x)||!Number.isFinite(z)||x<0||z<0||x>=C.size||z>=C.size)invalid++;else if(s.occupancy[Math.round(z)*C.size+Math.round(x)])overlaps++;}
    return {active,invalid,overlaps};
  }
}

export class Samples {
  constructor(capacity=65536){this.values=new Float64Array(capacity);this.length=0;this.overflow=0;}
  add(value){if(this.length<this.values.length)this.values[this.length++]=value;else this.overflow++;}
  summary(){
    if(!this.length)return {count:0,p50:null,p95:null,p99:null,mean:null,max:null,overflow:this.overflow};
    const a=this.values.slice(0,this.length).sort();let sum=0;for(const v of a)sum+=v;
    const percentile=p=>a[Math.max(0,Math.ceil(a.length*p)-1)];
    return {count:a.length,p50:percentile(.5),p95:percentile(.95),p99:percentile(.99),mean:sum/a.length,max:a[a.length-1],overflow:this.overflow};
  }
  raw(){return Array.from(this.values.subarray(0,this.length));}
}

export class Measurements {
  constructor(){
    this.frame=new Samples();this.tick=new Samples(16384);this.render=new Samples();this.path=new Samples(16384);this.harness=new Samples(16384);
    this.activeMin=Infinity;this.activeMax=0;this.invalid=0;this.overlaps=0;this.droppedSeconds=0;this.ticks=0;this.frameOver=[0,0,0];
  }
  addFrame(ms,active){this.frame.add(ms);this.activeMin=Math.min(this.activeMin,active);this.activeMax=Math.max(this.activeMax,active);[1000/30,50,100].forEach((threshold,i)=>{if(ms>threshold)this.frameOver[i]++;});}
  report(raw=false){
    const distributions={};for(const key of ['frame','tick','render','path','harness'])distributions[key]=this[key].summary();
    const report={distributions,averageFps:this.frame.length?1000/distributions.frame.mean:null,activeMin:Number.isFinite(this.activeMin)?this.activeMin:null,activeMax:this.activeMax,invalidPositions:this.invalid,liveBuildingOverlaps:this.overlaps,droppedSeconds:this.droppedSeconds,ticks:this.ticks,frameOverRatio:Object.fromEntries(['33.333ms','50ms','100ms'].map((k,i)=>[k,this.frame.length?this.frameOver[i]/this.frame.length:null]))};
    if(raw)report.rawMilliseconds=Object.fromEntries(['frame','tick','render','path','harness'].map(k=>[k,this[k].raw()]));
    return report;
  }
}
