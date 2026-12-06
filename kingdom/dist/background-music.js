// Original eight-bar pastoral theme. Render once, then loop one mono buffer.
// No downloads, timers, or per-frame audio work; independent of game simulation.
const RATE=22050, BEAT=60/96, BARS=8, LENGTH=BEAT*4*BARS;
const CHORDS=[[48,52,55],[43,50,55],[45,48,52],[41,48,53],[48,52,55],[43,47,50],[41,45,48],[43,50,55]];
const MELODY=[[72,76,79,76],[74,71,67,71],[72,76,81,79],[77,76,72,69],[76,79,84,79],[79,74,71,67],[69,72,77,76],[74,71,67,71]];

export function createMusicBuffer(context){
  const buffer=context.createBuffer(1,Math.round(LENGTH*RATE),RATE),samples=buffer.getChannelData(0);
  function note(midi,start,duration,volume,plucked=false){
    const hz=440*2**((midi-69)/12),first=Math.round(start*RATE),count=Math.floor(duration*RATE);
    for(let i=0;i<count;i++){
      const t=i/RATE,phase=2*Math.PI*hz*t;
      const envelope=plucked?Math.min(1,t/.012)*Math.exp(-4*t/duration)*(1-t/duration):Math.sin(Math.PI*t/duration)**2;
      const value=(Math.sin(phase)+.22*Math.sin(phase*2)+.06*Math.sin(phase*3))*envelope*volume;
      const index=(first+i)%samples.length;
      samples[index]+=value;
      samples[(index+Math.round(.23*RATE))%samples.length]+=value*.18;
    }
  }
  for(let bar=0;bar<BARS;bar++){
    const start=bar*4*BEAT,chord=CHORDS[bar];
    for(const pitch of chord)note(pitch,start,4.4*BEAT,.045);
    note(chord[0]-12,start,3.8*BEAT,.055);
    for(let step=0;step<8;step++)note(chord[[0,1,2,1,0,2,1,2][step]]+12,start+step*.5*BEAT,BEAT*.95,.07,true);
    for(let beat=0;beat<4;beat++)note(MELODY[bar][beat],start+beat*BEAT,BEAT*.9,.1);
  }
  return buffer;
}

export class BackgroundMusic {
  constructor(context){this.context=context;this.buffer=null;this.source=null;this.gain=null;this.volume=.35;this.offset=0;this.startedAt=0;}
  start(){
    if(this.source||this.context.state!=='running')return;
    this.buffer??=createMusicBuffer(this.context);
    const source=this.context.createBufferSource(),gain=this.context.createGain(),now=this.context.currentTime;
    source.buffer=this.buffer;source.loop=true;source.connect(gain);gain.connect(this.context.destination);
    gain.gain.setValueAtTime(0,now);gain.gain.linearRampToValueAtTime(this.volume,now+.4);
    source.onended=()=>{source.disconnect();gain.disconnect();};
    source.start(now,this.offset);this.source=source;this.gain=gain;this.startedAt=now;
  }
  stop(){
    if(!this.source)return;
    const now=this.context.currentTime;
    this.offset=(this.offset+Math.max(0,now-this.startedAt))%this.buffer.duration;
    // The shared context is suspended immediately by the caller on mute/hide.
    this.gain.gain.cancelScheduledValues(now);this.gain.gain.setValueAtTime(0,now);
    this.source.stop();this.source.disconnect();this.gain.disconnect();this.source=null;this.gain=null;
  }
  setVolume(value){
    if(!Number.isFinite(value))return;
    this.volume=Math.max(0,Math.min(1,value));
    if(this.gain){const now=this.context.currentTime;this.gain.gain.cancelScheduledValues(now);this.gain.gain.setTargetAtTime(this.volume,now,.08);}
  }
}
