// Bounded, shared reverse BFS. Only the target footprint is traversable occupancy.
export class RetaliationRoutes {
  constructor(size,{cacheSize,maxSteps,buildsPerTick}){
    this.size=size;this.maxSteps=maxSteps;this.buildsPerTick=buildsPerTick;this.remaining=0;this.clock=0;this.buildCount=0;
    this.queue=new Uint16Array(size*size);
    this.entries=Array.from({length:cacheSize},()=>({id:0,revision:-1,used:0,directions:new Int16Array(size*size),distance:new Int16Array(size*size)}));
  }
  beginTick(){this.remaining=this.buildsPerTick;}
  get(target,footprint,occupancy,revision){
    let entry=this.entries.find(e=>e.id===target.id&&e.revision===revision);
    if(entry){entry.used=++this.clock;return entry;}
    if(!this.remaining)return null;
    this.remaining--;this.buildCount++;
    entry=this.entries.reduce((a,b)=>a.used<=b.used?a:b);entry.id=target.id;entry.revision=revision;entry.used=++this.clock;
    const {directions,distance}=entry,n=this.size,q=this.queue;directions.fill(-1);distance.fill(-1);let head=0,tail=0;
    for(let z=target.z;z<target.z+footprint;z++)for(let x=target.x;x<target.x+footprint;x++){const cell=z*n+x;distance[cell]=0;q[tail++]=cell;}
    const visit=(cell,from)=>{if(distance[cell]>=0||occupancy[cell])return;distance[cell]=distance[from]+1;directions[cell]=from;q[tail++]=cell;};
    while(head<tail){const cell=q[head++];if(distance[cell]>=this.maxSteps)continue;const x=cell%n,z=(cell/n)|0;if(x>0)visit(cell-1,cell);if(x<n-1)visit(cell+1,cell);if(z>0)visit(cell-n,cell);if(z<n-1)visit(cell+n,cell);}
    return entry;
  }
}
