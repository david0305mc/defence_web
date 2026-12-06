// Bounded, transient presentation data. No DOM, renderer, storage or combat mutations.
export const FEEDBACK = Object.freeze({feedCapacity:2048,barCapacity:64,numberCapacity:32,barSeconds:2.5,trailSeconds:.3,mergeSeconds:.16,numberSeconds:.85});
export class DamageFeed {
  constructor(capacity=FEEDBACK.feedCapacity){
    this.items=Array.from({length:capacity},()=>({id:0,generation:0,x:0,z:0,boss:false,amount:0,hp:0,maxHp:0,time:0}));
    this.capacity=capacity;this.read=0;this.count=0;this.dropped=0;
  }
  record(u,id,amount,hp,time){
    if(!(amount>0)||!Number.isFinite(amount))return;
    if(this.count===this.capacity){this.dropped++;return;}
    const e=this.items[(this.read+this.count)%this.capacity];
    e.id=id;e.generation=u.generation[id];e.x=u.x[id];e.z=u.z[id];e.boss=!!u.boss[id];e.amount=amount;e.hp=Math.max(0,hp);e.maxHp=u.maxHp[id];e.time=time;this.count++;
  }
  clear(){this.read=0;this.count=0;}
}
export function trailRatio(bar,now){const t=Math.max(0,Math.min(1,(now-bar.hitAt)/FEEDBACK.trailSeconds));return bar.ratio+(bar.trailFrom-bar.ratio)*(1-t);}
export class DamageFeedback {
  constructor(){
    this.bars=Array.from({length:FEEDBACK.barCapacity},()=>({active:false,id:0,generation:0,ratio:1,trailFrom:1,hitAt:0,x:0,z:0,boss:false}));
    this.numbers=Array.from({length:FEEDBACK.numberCapacity},()=>({active:false,id:0,generation:0,born:0,eventStart:0,amount:0,x:0,z:0,boss:false}));
    this.numbersEnabled=true;this.omittedNumbers=0;this.peakBars=0;this.peakNumbers=0;
  }
  setNumbersEnabled(enabled){this.numbersEnabled=!!enabled;if(!enabled)for(const n of this.numbers)n.active=false;}
  update(sim,now){
    const u=sim.units;
    for(const b of this.bars)if(b.active&&(!u.active[b.id]||u.generation[b.id]!==b.generation||now-b.hitAt>FEEDBACK.barSeconds))b.active=false;
    for(const n of this.numbers)if(n.active&&now-n.born>=FEEDBACK.numberSeconds)n.active=false;
    const feed=sim.damageFeed;
    while(feed.count){
      const e=feed.items[feed.read];feed.read=(feed.read+1)%feed.capacity;feed.count--;
      if(e.hp>0&&u.active[e.id]&&u.generation[e.id]===e.generation){
        let bar=null,free=null,oldest=this.bars[0];
        for(const b of this.bars){if(b.active&&b.id===e.id&&b.generation===e.generation){bar=b;break;}if(!b.active)free=b;if(b.hitAt<oldest.hitAt)oldest=b;}
        if(bar)bar.trailFrom=trailRatio(bar,now);else{bar=free||oldest;bar.trailFrom=Math.min(1,(e.hp+e.amount)/e.maxHp);}
        bar.active=true;bar.id=e.id;bar.generation=e.generation;bar.ratio=Math.max(0,e.hp/e.maxHp);bar.hitAt=now;bar.boss=e.boss;
      }
      if(this.numbersEnabled){
        let number=null,free=null;
        for(const n of this.numbers){if(n.active&&n.id===e.id&&n.generation===e.generation&&e.time-n.eventStart<=FEEDBACK.mergeSeconds&&e.time>=n.eventStart){number=n;break;}if(!n.active)free=n;}
        if(number)number.amount+=e.amount;
        else if(free){number=free;number.active=true;number.id=e.id;number.generation=e.generation;number.born=now;number.eventStart=e.time;number.amount=e.amount;number.x=e.x;number.z=e.z;number.boss=e.boss;}
        else this.omittedNumbers++;
      }
    }
    let bars=0,numbers=0;
    for(const b of this.bars)if(b.active){if(!u.active[b.id]||u.generation[b.id]!==b.generation){b.active=false;continue;}b.x=u.x[b.id];b.z=u.z[b.id];b.ratio=Math.max(0,Math.min(1,u.hp[b.id]/u.maxHp[b.id]));bars++;}
    for(const n of this.numbers)if(n.active)numbers++;
    this.peakBars=Math.max(this.peakBars,bars);this.peakNumbers=Math.max(this.peakNumbers,numbers);
  }
  clear(){for(const b of this.bars)b.active=false;for(const n of this.numbers)n.active=false;}
  stats(){return {numbersEnabled:this.numbersEnabled,bars:this.bars.filter(b=>b.active).length,numbers:this.numbers.filter(n=>n.active).length,peakBars:this.peakBars,peakNumbers:this.peakNumbers,omittedNumbers:this.omittedNumbers};}
}
